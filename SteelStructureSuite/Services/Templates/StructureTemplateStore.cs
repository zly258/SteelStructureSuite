using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Templates
{
    /// <summary>
    /// 参数模板库：以单个 JSON 文件保存在
    /// %LocalAppData%\SteelStructureSuite\Templates.json。
    ///
    /// 为什么不用 SQLite：
    ///   · 本插件同时要跑 net48 与 net8，SQLite 需要随每个 CAD 版本目录分发对应位数的
    ///     原生 e_sqlite3.dll，缺一个就是插件加载即崩；
    ///   · 模板量级只有几十到几百条，单文件 JSON 足够；
    ///   · 零第三方依赖，与现有 UserSettings / 截面库 CSV 的存储习惯一致。
    ///
    /// 写入策略：先写临时文件 → 校验可反序列化 → 备份旧文件 → 原子替换，
    /// 任何一步失败都不会破坏已有模板库。
    /// </summary>
    public static class StructureTemplateStore
    {
        private static List<StructureTemplate> _cache;
        private static readonly object Sync = new object();
        private static string _storagePathOverride;

        /// <summary>供单元测试注入隔离的模板库 JSON 文件路径（传 null 恢复默认 %LocalAppData% 路径）。</summary>
        public static void SetStoragePathOverride(string customFilePath)
        {
            lock (Sync)
            {
                _storagePathOverride = string.IsNullOrWhiteSpace(customFilePath) ? null : customFilePath;
                _cache = null;
            }
        }

        /// <summary>模板库文件完整路径。</summary>
        public static string StoreFilePath
        {
            get
            {
                if (!string.IsNullOrEmpty(_storagePathOverride))
                {
                    string dir = Path.GetDirectoryName(_storagePathOverride);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    return _storagePathOverride;
                }
                return Path.Combine(FolderPath, "Templates.json");
            }
        }

        /// <summary>备份文件路径。</summary>
        public static string BackupFilePath => StoreFilePath + ".bak";

        private static string FolderPath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SteelStructureSuite");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        // ------------------------------------------------------------------
        // 查询
        // ------------------------------------------------------------------

        /// <summary>取全部模板（按构件类型、名称排序）。</summary>
        public static List<StructureTemplate> GetAll()
        {
            lock (Sync)
            {
                EnsureLoaded();
                return _cache
                    .OrderBy(t => t.IsGeneric ? 1 : 0)
                    .ThenBy(t => t.StructureType?.ToString() ?? string.Empty, StringComparer.Ordinal)
                    .ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
        }

        /// <summary>取指定构件类型自带的 3 种内置预设模板。</summary>
        public static List<StructureTemplate> GetBuiltInForType(ParametricStructureType type)
        {
            var presets = SteelStructureParams.GetPresetsForType(type);
            var list = new List<StructureTemplate>();
            if (presets == null) return list;

            for (int i = 0; i < presets.Count; i++)
            {
                StructurePresetItem item = presets[i];
                var p = new SteelStructureParams
                {
                    Tag = string.Empty,
                    StructureType = type,
                    Span = item.Span,
                    Length = item.Length,
                    Height = item.Height,
                    SubHeight = item.SubHeight,
                    BayCount = item.BayCount <= 0 ? 2 : item.BayCount,
                    ColumnSection = string.IsNullOrWhiteSpace(item.ColSec) ? "HW200x200x8x12" : item.ColSec,
                    BeamSection = string.IsNullOrWhiteSpace(item.BeamSec) ? "HW200x200x8x12" : item.BeamSec,
                    BraceSection = string.IsNullOrWhiteSpace(item.BraceSec) ? "L100x100x8" : item.BraceSec,
                    Material = "Q355B",
                    SupportRoot = item.SupportRoot ?? SupportRootType.WallExpansionPlate,
                    SupportInverted = item.SupportInverted ?? false,
                    PipeClamp = item.PipeClamp ?? PipeClampType.UBolt,
                    PipeNominalDia = item.PipeNominalDia ?? 100.0,
                    PipeCount = item.PipeCount ?? 1,
                    PlateThickness = item.PlateThickness ?? 12.0
                };
                list.Add(new StructureTemplate
                {
                    Id = $"BUILTIN_{(int)type}_{i}",
                    Name = item.Name,
                    Note = "内置预设",
                    StructureType = type,
                    IsBuiltIn = true,
                    ColumnSectionType = SectionCatalogService.TryFindByName(p.ColumnSection)?.Shape,
                    BeamSectionType = SectionCatalogService.TryFindByName(p.BeamSection)?.Shape,
                    BraceSectionType = SectionCatalogService.TryFindByName(p.BraceSection)?.Shape,
                    Parameters = p
                });
            }
            return list;
        }

        /// <summary>取指定构件类型可用的全部模板：自带 3 种内置预设 + 真实用户模板（该类型专属 + 通用模板）。</summary>
        public static List<StructureTemplate> GetForTypeWithBuiltIn(ParametricStructureType type)
        {
            var result = GetBuiltInForType(type);
            var userTemplates = GetForType(type);
            result.AddRange(userTemplates);
            return result;
        }

        /// <summary>取指定构件类型可用的真实用户模板：该类型专属 + 通用模板。</summary>
        public static List<StructureTemplate> GetForType(ParametricStructureType type)
        {
            lock (Sync)
            {
                EnsureLoaded();
                return _cache
                    .Where(t => t.IsGeneric || (t.StructureType.HasValue && t.StructureType.Value == type))
                    .OrderBy(t => t.IsGeneric ? 1 : 0)
                    .ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
        }

        public static StructureTemplate GetById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (Sync)
            {
                EnsureLoaded();
                return _cache.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));
            }
        }

        // ------------------------------------------------------------------
        // 增删改
        // ------------------------------------------------------------------

        /// <summary>
        /// 保存模板。若同名（同类型）模板已存在则覆盖其内容并保留 Id。
        /// </summary>
        /// <returns>实际保存后的模板。</returns>
        public static StructureTemplate Save(StructureTemplate template)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            if (string.IsNullOrWhiteSpace(template.Name))
                throw new ArgumentException("模板名称不能为空。");

            lock (Sync)
            {
                EnsureLoaded();

                StructureTemplate existing = _cache.FirstOrDefault(t =>
                    string.Equals(t.Name?.Trim(), template.Name.Trim(), StringComparison.CurrentCultureIgnoreCase) &&
                    t.StructureType == template.StructureType);

                if (existing != null && !string.Equals(existing.Id, template.Id, StringComparison.Ordinal))
                {
                    // 同名覆盖：保留原 Id 与创建时间
                    existing.Parameters = template.Parameters?.Clone() ?? new SteelStructureParams();
                    existing.Note = template.Note ?? string.Empty;
                    existing.UpdatedAt = DateTime.Now;
                    Persist();
                    return existing;
                }

                StructureTemplate sameId = _cache.FirstOrDefault(t =>
                    string.Equals(t.Id, template.Id, StringComparison.Ordinal));

                if (sameId != null)
                {
                    sameId.Name = template.Name.Trim();
                    sameId.Note = template.Note ?? string.Empty;
                    sameId.StructureType = template.StructureType;
                    sameId.Parameters = template.Parameters?.Clone() ?? new SteelStructureParams();
                    sameId.UpdatedAt = DateTime.Now;
                }
                else
                {
                    template.Name = template.Name.Trim();
                    template.UpdatedAt = DateTime.Now;
                    if (string.IsNullOrEmpty(template.Id)) template.Id = Guid.NewGuid().ToString("N");
                    _cache.Add(template);
                }

                Persist();
                return template;
            }
        }

        public static bool Delete(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            lock (Sync)
            {
                EnsureLoaded();
                int removed = _cache.RemoveAll(t => string.Equals(t.Id, id, StringComparison.Ordinal));
                if (removed > 0)
                {
                    Persist();
                    return true;
                }
                return false;
            }
        }

        public static bool Rename(string id, string newName)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrWhiteSpace(newName)) return false;
            lock (Sync)
            {
                EnsureLoaded();
                StructureTemplate t = _cache.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.Ordinal));
                if (t == null) return false;

                bool duplicate = _cache.Any(x =>
                    !string.Equals(x.Id, id, StringComparison.Ordinal) &&
                    x.StructureType == t.StructureType &&
                    string.Equals(x.Name?.Trim(), newName.Trim(), StringComparison.CurrentCultureIgnoreCase));
                if (duplicate) return false;

                t.Name = newName.Trim();
                t.UpdatedAt = DateTime.Now;
                Persist();
                return true;
            }
        }

        // ------------------------------------------------------------------
        // 导入导出
        // ------------------------------------------------------------------

        /// <summary>
        /// 统一导出单构件模板与自由组合体模板到单个向后兼容 JSON 包（旧版仅含 templates 字段的导入器仍可读单构件模板）。
        /// </summary>
        public static void ExportBundleTo(string filePath, out int singleCount, out int assemblyCount)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("导出路径不能为空。");

            List<AssemblyTemplate> assemblies = AssemblyTemplateStore.GetAll();
            lock (Sync)
            {
                EnsureLoaded();
                singleCount = _cache.Count;
                assemblyCount = assemblies.Count;
                var dto = new TemplateFileDto
                {
                    Version = 2,
                    SavedAt = DateTime.Now,
                    Templates = _cache.Select(ToDto).ToList(),
                    AssemblyTemplates = assemblies
                };
                WriteJson(filePath, dto);
            }
        }

        /// <summary>
        /// 统一导入单构件模板与自由组合体模板（兼容新版合包、旧版 Templates.json 与独立 AssemblyTemplates.json）。
        /// 按 Id / 名称去重，不覆盖已有模板。
        /// </summary>
        public static void ImportBundleFrom(
            string filePath,
            out int addedSingle,
            out int addedAssembly,
            out int skippedSingle,
            out int skippedAssembly)
        {
            addedSingle = 0;
            addedAssembly = 0;
            skippedSingle = 0;
            skippedAssembly = 0;

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("模板文件不存在。", filePath);

            string rawJson = File.ReadAllText(filePath, Encoding.UTF8);
            bool looksLikeStandaloneAssembly =
                rawJson.IndexOf("\"members\"", StringComparison.OrdinalIgnoreCase) >= 0 &&
                rawJson.IndexOf("\"assemblyTemplates\"", StringComparison.OrdinalIgnoreCase) < 0 &&
                rawJson.IndexOf("\"structureType\"", StringComparison.OrdinalIgnoreCase) < 0;
            if (looksLikeStandaloneAssembly)
            {
                addedAssembly = AssemblyTemplateStore.ImportFrom(filePath, out skippedAssembly);
                return;
            }

            TemplateFileDto dto = ReadJson<TemplateFileDto>(filePath);
            if (dto != null)
            {
                if (dto.Templates != null && dto.Templates.Count > 0)
                {
                    lock (Sync)
                    {
                        EnsureLoaded();
                        foreach (TemplateDto d in dto.Templates)
                        {
                            StructureTemplate t = FromDto(d);
                            if (t == null || string.IsNullOrWhiteSpace(t.Name)) continue;

                            bool exists = _cache.Any(x =>
                                (!string.IsNullOrWhiteSpace(t.Id) && string.Equals(x.Id, t.Id, StringComparison.OrdinalIgnoreCase)) ||
                                (x.StructureType == t.StructureType &&
                                 string.Equals(x.Name?.Trim(), t.Name.Trim(), StringComparison.CurrentCultureIgnoreCase)));
                            if (exists)
                            {
                                skippedSingle++;
                                continue;
                            }

                            t.Id = Guid.NewGuid().ToString("N");
                            t.IsBuiltIn = false;
                            _cache.Add(t);
                            addedSingle++;
                        }
                        if (addedSingle > 0) Persist();
                    }
                }

                if (dto.AssemblyTemplates != null && dto.AssemblyTemplates.Count > 0)
                {
                    addedAssembly = AssemblyTemplateStore.ImportRange(dto.AssemblyTemplates, out skippedAssembly);
                }
            }

            // 兼容直接导入旧版独立 AssemblyTemplates.json（根键为 Templates 且包含 Members）
            if (addedSingle == 0 && addedAssembly == 0 && skippedSingle == 0 && skippedAssembly == 0)
            {
                try
                {
                    addedAssembly = AssemblyTemplateStore.ImportFrom(filePath, out skippedAssembly);
                }
                catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[StructureTemplateStore] " + exSilent1.Message); }
            }
        }

        /// <summary>把全部模板导出到指定 JSON 文件（用于备份或同事间共享）。</summary>
        public static void ExportTo(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("导出路径不能为空。");

            lock (Sync)
            {
                EnsureLoaded();
                var dto = new TemplateFileDto
                {
                    Version = 1,
                    SavedAt = DateTime.Now,
                    Templates = _cache.Select(ToDto).ToList()
                };
                WriteJson(filePath, dto);
            }
        }

        /// <summary>
        /// 从 JSON 文件导入模板。同名同类型时跳过，返回新增数量。
        /// </summary>
        public static int ImportFrom(string filePath)
        {
            return ImportFrom(filePath, out _);
        }

        /// <summary>
        /// 从 JSON 文件导入模板。同名同类型时跳过，返回新增数量并输出跳过数量。
        /// </summary>
        public static int ImportFrom(string filePath, out int skippedCount)
        {
            skippedCount = 0;
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("模板文件不存在。", filePath);

            TemplateFileDto dto = ReadJson<TemplateFileDto>(filePath);
            if (dto?.Templates == null || dto.Templates.Count == 0) return 0;

            int added = 0;
            lock (Sync)
            {
                EnsureLoaded();
                foreach (TemplateDto d in dto.Templates)
                {
                    StructureTemplate t = FromDto(d);
                    if (t == null || string.IsNullOrWhiteSpace(t.Name)) continue;

                    bool exists = _cache.Any(x =>
                        x.StructureType == t.StructureType &&
                        string.Equals(x.Name?.Trim(), t.Name.Trim(), StringComparison.CurrentCultureIgnoreCase));
                    if (exists)
                    {
                        skippedCount++;
                        continue;
                    }

                    t.Id = Guid.NewGuid().ToString("N");
                    t.IsBuiltIn = false;
                    _cache.Add(t);
                    added++;
                }

                if (added > 0) Persist();
            }
            return added;
        }

        // ------------------------------------------------------------------
        // 持久化
        // ------------------------------------------------------------------

        private static void EnsureLoaded()
        {
            if (_cache != null) return;

            _cache = new List<StructureTemplate>();
            string path = StoreFilePath;
            if (!File.Exists(path))
            {
                // 首次运行：自带 3 种预设已由 GetBuiltInForType 独立提供，真实用户模板库初始为空并落盘
                try { Persist(); } catch (System.Exception exSilent2) { System.Diagnostics.Trace.TraceWarning("[StructureTemplateStore] " + exSilent2.Message); }
                return;
            }

            try
            {
                TemplateFileDto dto = ReadJson<TemplateFileDto>(path);
                if (dto?.Templates != null)
                {
                    foreach (TemplateDto d in dto.Templates)
                    {
                        StructureTemplate t = FromDto(d);
                        if (t != null) _cache.Add(t);
                    }
                }
            }
            catch
            {
                // 主文件损坏时尝试备份
                try
                {
                    if (File.Exists(BackupFilePath))
                    {
                        TemplateFileDto dto = ReadJson<TemplateFileDto>(BackupFilePath);
                        if (dto?.Templates != null)
                        {
                            foreach (TemplateDto d in dto.Templates)
                            {
                                StructureTemplate t = FromDto(d);
                                if (t != null) _cache.Add(t);
                            }
                        }
                    }
                }
                catch
                {
                    _cache.Clear();
                }
            }
        }

        private static void Persist()
        {
            string path = StoreFilePath;
            string temp = path + ".tmp";

            var dto = new TemplateFileDto
            {
                Version = 1,
                SavedAt = DateTime.Now,
                Templates = _cache.Select(ToDto).ToList()
            };

            WriteJson(temp, dto);

            // 校验临时文件确实能读回来，再替换正式文件
            TemplateFileDto verify = ReadJson<TemplateFileDto>(temp);
            if (verify == null) throw new IOException("模板库写入校验失败。");

            try
            {
                if (File.Exists(path))
                {
                    if (File.Exists(BackupFilePath)) File.Delete(BackupFilePath);
                    File.Copy(path, BackupFilePath, true);
                }
            }
            catch
            {
                // 备份失败不影响主流程
            }

            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        /// <summary>强制重新从磁盘加载（测试与外部修改后使用）。</summary>
        public static void Reload()
        {
            lock (Sync)
            {
                _cache = null;
                EnsureLoaded();
            }
        }

        // ------------------------------------------------------------------
        // JSON 序列化（DataContractJsonSerializer，net48 与 net8 都自带，零依赖）
        // ------------------------------------------------------------------

        [DataContract]
        private sealed class TemplateFileDto
        {
            [DataMember(Name = "version", Order = 0)]
            public int Version { get; set; }

            [DataMember(Name = "savedAt", Order = 1)]
            public DateTime SavedAt { get; set; }

            [DataMember(Name = "templates", Order = 2)]
            public List<TemplateDto> Templates { get; set; }

            [DataMember(Name = "assemblyTemplates", Order = 3, EmitDefaultValue = false)]
            public List<AssemblyTemplate> AssemblyTemplates { get; set; }
        }

        [DataContract]
        private sealed class TemplateDto
        {
            [DataMember(Name = "id", Order = 0)] public string Id { get; set; }
            [DataMember(Name = "name", Order = 1)] public string Name { get; set; }
            [DataMember(Name = "note", Order = 2)] public string Note { get; set; }
            [DataMember(Name = "structureType", Order = 3)] public int StructureType { get; set; }
            [DataMember(Name = "isGeneric", Order = 4)] public bool IsGeneric { get; set; }
            [DataMember(Name = "createdAt", Order = 5)] public DateTime CreatedAt { get; set; }
            [DataMember(Name = "updatedAt", Order = 6)] public DateTime UpdatedAt { get; set; }

            [DataMember(Name = "span", Order = 10)] public double Span { get; set; }
            [DataMember(Name = "length", Order = 11)] public double Length { get; set; }
            [DataMember(Name = "height", Order = 12)] public double Height { get; set; }
            [DataMember(Name = "subHeight", Order = 13)] public double SubHeight { get; set; }
            [DataMember(Name = "bayCount", Order = 14)] public int BayCount { get; set; }
            [DataMember(Name = "columnSection", Order = 15)] public string ColumnSection { get; set; }
            [DataMember(Name = "beamSection", Order = 16)] public string BeamSection { get; set; }
            [DataMember(Name = "braceSection", Order = 17)] public string BraceSection { get; set; }
            [DataMember(Name = "material", Order = 18)] public string Material { get; set; }
            [DataMember(Name = "endPointOffsetZ", Order = 19)] public double EndPointOffsetZ { get; set; }
            [DataMember(Name = "topRadius", Order = 20)] public double TopRadius { get; set; }
            [DataMember(Name = "helixCounterClockwise", Order = 21)] public bool HelixCounterClockwise { get; set; }
            [DataMember(Name = "columnSectionType", Order = 22, EmitDefaultValue = false)] public string ColumnSectionType { get; set; }
            [DataMember(Name = "beamSectionType", Order = 23, EmitDefaultValue = false)] public string BeamSectionType { get; set; }
            [DataMember(Name = "braceSectionType", Order = 24, EmitDefaultValue = false)] public string BraceSectionType { get; set; }

            // 对齐与通用标志
            [DataMember(Name = "lockBaseElevation", Order = 25, EmitDefaultValue = false)] public bool? LockBaseElevation { get; set; }
            [DataMember(Name = "sectionAlign", Order = 26, EmitDefaultValue = false)] public string SectionAlign { get; set; }
            [DataMember(Name = "sectionOrientation", Order = 27, EmitDefaultValue = false)] public string SectionOrientation { get; set; }
            [DataMember(Name = "planAlign", Order = 28, EmitDefaultValue = false)] public string PlanAlign { get; set; }
            [DataMember(Name = "skipStartPost", Order = 29, EmitDefaultValue = false)] public bool? SkipStartPost { get; set; }

            // 楼梯布置
            [DataMember(Name = "stairLayout", Order = 30, EmitDefaultValue = false)] public string StairLayout { get; set; }
            [DataMember(Name = "stairTurnLeft", Order = 31, EmitDefaultValue = false)] public bool? StairTurnLeft { get; set; }
            [DataMember(Name = "stairWellGap", Order = 32, EmitDefaultValue = false)] public double? StairWellGap { get; set; }
            [DataMember(Name = "spiralStepCount", Order = 83, EmitDefaultValue = false)] public int? SpiralStepCount { get; set; }
            [DataMember(Name = "spiralTreadMode", Order = 84, EmitDefaultValue = false)] public string SpiralTreadMode { get; set; }
            [DataMember(Name = "spiralTreadDepth", Order = 85, EmitDefaultValue = false)] public double? SpiralTreadDepth { get; set; }
            [DataMember(Name = "spiralTreadThickness", Order = 86, EmitDefaultValue = false)] public double? SpiralTreadThickness { get; set; }
            [DataMember(Name = "spiralTreadLipHeight", Order = 87, EmitDefaultValue = false)] public double? SpiralTreadLipHeight { get; set; }
            [DataMember(Name = "spiralAngleLeg", Order = 88, EmitDefaultValue = false)] public double? SpiralAngleLeg { get; set; }
            [DataMember(Name = "spiralAngleThickness", Order = 89, EmitDefaultValue = false)] public double? SpiralAngleThickness { get; set; }

            // 柱脚/基础
            [DataMember(Name = "baseType", Order = 33, EmitDefaultValue = false)] public string BaseType { get; set; }
            [DataMember(Name = "basePlateThickness", Order = 34, EmitDefaultValue = false)] public double? BasePlateThickness { get; set; }
            [DataMember(Name = "basePlateMargin", Order = 35, EmitDefaultValue = false)] public double? BasePlateMargin { get; set; }
            [DataMember(Name = "baseStiffenerHeight", Order = 36, EmitDefaultValue = false)] public double? BaseStiffenerHeight { get; set; }
            [DataMember(Name = "anchorBoltDia", Order = 37, EmitDefaultValue = false)] public double? AnchorBoltDia { get; set; }
            [DataMember(Name = "anchorBoltCount", Order = 38, EmitDefaultValue = false)] public int? AnchorBoltCount { get; set; }
            [DataMember(Name = "pedestalWidth", Order = 39, EmitDefaultValue = false)] public double? PedestalWidth { get; set; }
            [DataMember(Name = "pedestalLength", Order = 40, EmitDefaultValue = false)] public double? PedestalLength { get; set; }
            [DataMember(Name = "pedestalDepth", Order = 41, EmitDefaultValue = false)] public double? PedestalDepth { get; set; }

            // 管道支吊架
            [DataMember(Name = "supportRoot", Order = 42, EmitDefaultValue = false)] public string SupportRoot { get; set; }
            [DataMember(Name = "supportInverted", Order = 43, EmitDefaultValue = false)] public bool? SupportInverted { get; set; }
            [DataMember(Name = "pipeClamp", Order = 44, EmitDefaultValue = false)] public string PipeClamp { get; set; }
            [DataMember(Name = "pipeNominalDia", Order = 45, EmitDefaultValue = false)] public double? PipeNominalDia { get; set; }
            [DataMember(Name = "pipeCount", Order = 46, EmitDefaultValue = false)] public int? PipeCount { get; set; }
            [DataMember(Name = "pipeSpacing", Order = 47, EmitDefaultValue = false)] public double? PipeSpacing { get; set; }
            [DataMember(Name = "pipeSpecsText", Order = 48, EmitDefaultValue = false)] public string PipeSpecsText { get; set; }
            [DataMember(Name = "pipeSpacingsText", Order = 49, EmitDefaultValue = false)] public string PipeSpacingsText { get; set; }
            [DataMember(Name = "pipeClampPositionsSerialized", Order = 50, EmitDefaultValue = false)] public string PipeClampPositionsSerialized { get; set; }

            // 管廊与区域成套（v2.5.0）
            [DataMember(Name = "rackTierCount", Order = 51, EmitDefaultValue = false)] public int? RackTierCount { get; set; }
            [DataMember(Name = "rackBaySpacingsText", Order = 52, EmitDefaultValue = false)] public string RackBaySpacingsText { get; set; }
            [DataMember(Name = "rackBraceMode", Order = 53, EmitDefaultValue = false)] public string RackBraceMode { get; set; }
            [DataMember(Name = "zoneBaysXText", Order = 54, EmitDefaultValue = false)] public string ZoneBaysXText { get; set; }
            [DataMember(Name = "zoneBaysYText", Order = 55, EmitDefaultValue = false)] public string ZoneBaysYText { get; set; }

            // 参数化钢板与附属螺栓
            [DataMember(Name = "plateShapeMode", Order = 56, EmitDefaultValue = false)] public string PlateShapeMode { get; set; }
            [DataMember(Name = "plateOrientation", Order = 57, EmitDefaultValue = false)] public string PlateOrientation { get; set; }
            [DataMember(Name = "plateSurfaceType", Order = 58, EmitDefaultValue = false)] public string PlateSurfaceType { get; set; }
            [DataMember(Name = "plateThickness", Order = 59, EmitDefaultValue = false)] public double? PlateThickness { get; set; }
            [DataMember(Name = "plateWaveHeight", Order = 60, EmitDefaultValue = false)] public double? PlateWaveHeight { get; set; }
            [DataMember(Name = "plateWaveLength", Order = 61, EmitDefaultValue = false)] public double? PlateWaveLength { get; set; }
            [DataMember(Name = "plateWeirNotchWidth", Order = 62, EmitDefaultValue = false)] public double? PlateWeirNotchWidth { get; set; }
            [DataMember(Name = "plateWeirNotchDepth", Order = 63, EmitDefaultValue = false)] public double? PlateWeirNotchDepth { get; set; }
            [DataMember(Name = "plateWeirNotchCount", Order = 64, EmitDefaultValue = false)] public int? PlateWeirNotchCount { get; set; }
            [DataMember(Name = "plateBottomWidth", Order = 65, EmitDefaultValue = false)] public double? PlateBottomWidth { get; set; }
            [DataMember(Name = "plateBottomLength", Order = 66, EmitDefaultValue = false)] public double? PlateBottomLength { get; set; }
            [DataMember(Name = "plateContourSerialized", Order = 67, EmitDefaultValue = false)] public string PlateContourSerialized { get; set; }
            [DataMember(Name = "plateBoltEnabled", Order = 68, EmitDefaultValue = false)] public bool? PlateBoltEnabled { get; set; }
            [DataMember(Name = "plateBoltDiameter", Order = 69, EmitDefaultValue = false)] public double? PlateBoltDiameter { get; set; }
            [DataMember(Name = "plateBoltDesignation", Order = 70, EmitDefaultValue = false)] public string PlateBoltDesignation { get; set; }
            [DataMember(Name = "plateBoltGrade", Order = 71, EmitDefaultValue = false)] public string PlateBoltGrade { get; set; }
            [DataMember(Name = "plateBoltRows", Order = 72, EmitDefaultValue = false)] public int? PlateBoltRows { get; set; }
            [DataMember(Name = "plateBoltColumns", Order = 73, EmitDefaultValue = false)] public int? PlateBoltColumns { get; set; }
            [DataMember(Name = "plateBoltEdgeMargin", Order = 74, EmitDefaultValue = false)] public double? PlateBoltEdgeMargin { get; set; }
            [DataMember(Name = "plateBoltLength", Order = 75, EmitDefaultValue = false)] public double? PlateBoltLength { get; set; }
            [DataMember(Name = "startCutYawDeg", Order = 76, EmitDefaultValue = false)] public double StartCutYawDeg { get; set; }
            [DataMember(Name = "startCutPitchDeg", Order = 77, EmitDefaultValue = false)] public double StartCutPitchDeg { get; set; }
            [DataMember(Name = "endCutYawDeg", Order = 78, EmitDefaultValue = false)] public double EndCutYawDeg { get; set; }
            [DataMember(Name = "endCutPitchDeg", Order = 79, EmitDefaultValue = false)] public double EndCutPitchDeg { get; set; }
            [DataMember(Name = "geometryOnlyUnreviewed", Order = 80, EmitDefaultValue = false)] public bool GeometryOnlyUnreviewed { get; set; }
            [DataMember(Name = "sectionRollDeg", Order = 81, EmitDefaultValue = false)] public double? SectionRollDeg { get; set; }
            [DataMember(Name = "memberMachining", Order = 82, EmitDefaultValue = false)] public string MemberMachining { get; set; }
            [DataMember(Name = "memberTaperEndDiameterMm", Order = 90, EmitDefaultValue = false)] public double? MemberTaperEndDiameterMm { get; set; }
        }

        private static string NullIfEmpty(string value)
        {
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private static TemplateDto ToDto(StructureTemplate t)
        {
            SteelStructureParams p = t.Parameters ?? new SteelStructureParams();
            SectionShapeType? colType = t.ColumnSectionType ?? SectionCatalogService.TryFindByName(p.ColumnSection)?.Shape;
            SectionShapeType? beamType = t.BeamSectionType ?? SectionCatalogService.TryFindByName(p.BeamSection)?.Shape;
            SectionShapeType? braceType = t.BraceSectionType ?? SectionCatalogService.TryFindByName(p.BraceSection)?.Shape;
            return new TemplateDto
            {
                Id = t.Id,
                Name = t.Name,
                Note = t.Note,
                StructureType = t.StructureType.HasValue ? (int)t.StructureType.Value : -1,
                IsGeneric = t.IsGeneric,
                CreatedAt = t.CreatedAt,
                UpdatedAt = t.UpdatedAt,
                Span = p.Span,
                Length = p.Length,
                Height = p.Height,
                SubHeight = p.SubHeight,
                BayCount = p.BayCount,
                ColumnSection = p.ColumnSection,
                BeamSection = p.BeamSection,
                BraceSection = p.BraceSection,
                Material = p.Material,
                EndPointOffsetZ = p.EndPointOffsetZ,
                StartCutYawDeg = p.StartCutYawDeg,
                StartCutPitchDeg = p.StartCutPitchDeg,
                EndCutYawDeg = p.EndCutYawDeg,
                EndCutPitchDeg = p.EndCutPitchDeg,
                GeometryOnlyUnreviewed = p.GeometryOnlyUnreviewed,
                TopRadius = p.TopRadius,
                HelixCounterClockwise = p.HelixCounterClockwise,
                ColumnSectionType = colType?.ToString(),
                BeamSectionType = beamType?.ToString(),
                BraceSectionType = braceType?.ToString(),
                LockBaseElevation = p.LockBaseElevation,
                SectionAlign = p.SectionAlign.ToString(),
                SectionOrientation = p.SectionOrientation.ToString(),
                SectionRollDeg = p.SectionRollDeg,
                MemberMachining = p.MemberMachining,
                MemberTaperEndDiameterMm=p.MemberTaperEndDiameterMm,
                PlanAlign = p.PlanAlign.ToString(),
                SkipStartPost = p.SkipStartPost,
                StairLayout = p.StairLayout.ToString(),
                StairTurnLeft = p.StairTurnLeft,
                StairWellGap = p.StairWellGap,
                SpiralStepCount = p.SpiralStepCount,
                SpiralTreadMode = p.SpiralTreadMode,
                SpiralTreadDepth = p.SpiralTreadDepth,
                SpiralTreadThickness = p.SpiralTreadThickness,
                SpiralTreadLipHeight = p.SpiralTreadLipHeight,
                SpiralAngleLeg = p.SpiralAngleLeg,
                SpiralAngleThickness = p.SpiralAngleThickness,

                BaseType = p.BaseType.ToString(),
                BasePlateThickness = p.BasePlateThickness,
                BasePlateMargin = p.BasePlateMargin,
                BaseStiffenerHeight = p.BaseStiffenerHeight,
                AnchorBoltDia = p.AnchorBoltDia,
                AnchorBoltCount = p.AnchorBoltCount,
                PedestalWidth = p.PedestalWidth,
                PedestalLength = p.PedestalLength,
                PedestalDepth = p.PedestalDepth,
                SupportRoot = p.SupportRoot.ToString(),
                SupportInverted = p.SupportInverted,
                PipeClamp = p.PipeClamp.ToString(),
                PipeNominalDia = p.PipeNominalDia,
                PipeCount = p.PipeCount,
                PipeSpacing = p.PipeSpacing,
                PipeSpecsText = NullIfEmpty(p.PipeSpecsText),
                PipeSpacingsText = NullIfEmpty(p.PipeSpacingsText),
                PipeClampPositionsSerialized = NullIfEmpty(p.PipeClampPositionsSerialized),
                RackTierCount = p.RackTierCount,
                RackBaySpacingsText = NullIfEmpty(p.RackBaySpacingsText),
                RackBraceMode = p.RackBraceMode.ToString(),
                ZoneBaysXText = NullIfEmpty(p.ZoneBaysXText),
                ZoneBaysYText = NullIfEmpty(p.ZoneBaysYText),
                PlateShapeMode = p.PlateShapeMode.ToString(),
                PlateOrientation = p.PlateOrientation.ToString(),
                PlateSurfaceType = p.PlateSurfaceType.ToString(),
                PlateThickness = p.PlateThickness,
                PlateWaveHeight = p.PlateWaveHeight,
                PlateWaveLength = p.PlateWaveLength,
                PlateWeirNotchWidth = p.PlateWeirNotchWidth,
                PlateWeirNotchDepth = p.PlateWeirNotchDepth,
                PlateWeirNotchCount = p.PlateWeirNotchCount,
                PlateBottomWidth = p.PlateBottomWidth,
                PlateBottomLength = p.PlateBottomLength,
                PlateContourSerialized = NullIfEmpty(p.PlateContourSerialized),
                PlateBoltEnabled = p.PlateBoltEnabled,
                PlateBoltDiameter = p.PlateBoltDiameter,
                PlateBoltDesignation = NullIfEmpty(p.PlateBoltDesignation),
                PlateBoltGrade = NullIfEmpty(p.PlateBoltGrade),
                PlateBoltRows = p.PlateBoltRows,
                PlateBoltColumns = p.PlateBoltColumns,
                PlateBoltEdgeMargin = p.PlateBoltEdgeMargin,
                PlateBoltLength = p.PlateBoltLength
            };
        }

        private static SectionShapeType? ParseShapeType(string text, string fallbackSectionName)
        {
            if (!string.IsNullOrWhiteSpace(text) &&
                Enum.TryParse(text.Trim(), true, out SectionShapeType parsed) &&
                Enum.IsDefined(typeof(SectionShapeType), parsed))
                return parsed;
            return SectionCatalogService.TryFindByName(fallbackSectionName)?.Shape;
        }

        private static TEnum ParseEnum<TEnum>(string text, TEnum defaultValue) where TEnum : struct
        {
            if (string.IsNullOrWhiteSpace(text)) return defaultValue;
            if (Enum.TryParse(text.Trim(), true, out TEnum parsed) && Enum.IsDefined(typeof(TEnum), parsed))
                return parsed;
            return defaultValue;
        }

        private static StructureTemplate FromDto(TemplateDto d)
        {
            if (d == null || string.IsNullOrWhiteSpace(d.Name)) return null;

            ParametricStructureType? type = null;
            if (!d.IsGeneric && d.StructureType >= 0 && Enum.IsDefined(typeof(ParametricStructureType), d.StructureType))
                type = (ParametricStructureType)d.StructureType;

            ParametricStructureType resolvedType = type ?? ParametricStructureType.PortalFrame;
            PipeClampType defaultClamp = SteelStructureSuite.Domain.Engineering.PipeSupportPanelRules.SupportsBeamClamp(resolvedType)
                ? PipeClampType.UBolt
                : PipeClampType.None;
            var p = new SteelStructureParams
            {
                Tag = string.Empty,
                StructureType = resolvedType,
                Span = d.Span,
                Length = d.Length,
                Height = d.Height,
                SubHeight = d.SubHeight,
                BayCount = d.BayCount <= 0 ? 2 : d.BayCount,
                ColumnSection = d.ColumnSection ?? "HW200x200x8x12",
                BeamSection = d.BeamSection ?? "HW200x200x8x12",
                BraceSection = d.BraceSection ?? "L100x100x8",
                Material = d.Material ?? "Q355B",
                EndPointOffsetZ = d.EndPointOffsetZ,
                StartCutYawDeg = d.StartCutYawDeg,
                StartCutPitchDeg = d.StartCutPitchDeg,
                EndCutYawDeg = d.EndCutYawDeg,
                EndCutPitchDeg = d.EndCutPitchDeg,
                GeometryOnlyUnreviewed = d.GeometryOnlyUnreviewed,
                TopRadius = d.TopRadius,
                HelixCounterClockwise = d.HelixCounterClockwise,
                LockBaseElevation = d.LockBaseElevation ?? false,
                SectionAlign = ParseEnum(d.SectionAlign, SectionAlignment.Center),
                SectionOrientation = ParseEnum(d.SectionOrientation, SectionPlacementOrientation.Vertical),
                SectionRollDeg = d.SectionRollDeg,
                MemberMachining = d.MemberMachining??string.Empty,
                MemberTaperEndDiameterMm=d.MemberTaperEndDiameterMm,
                PlanAlign = ParseEnum(d.PlanAlign, PlanBaselineAlignment.Center),
                SkipStartPost = d.SkipStartPost ?? false,
                StairLayout = ParseEnum(d.StairLayout, StairLayoutMode.SingleFlight),
                StairTurnLeft = d.StairTurnLeft ?? false,
                StairWellGap = d.StairWellGap ?? 0.0,
                SpiralStepCount = d.SpiralStepCount ?? 0,
                SpiralTreadMode = d.SpiralTreadMode ?? "FoldedPlate",
                SpiralTreadDepth = d.SpiralTreadDepth ?? 280.0,
                SpiralTreadThickness = d.SpiralTreadThickness ?? 4.0,
                SpiralTreadLipHeight = d.SpiralTreadLipHeight ?? 40.0,
                SpiralAngleLeg = d.SpiralAngleLeg ?? 50.0,
                SpiralAngleThickness = d.SpiralAngleThickness ?? 5.0,

                BaseType = ParseEnum(d.BaseType, ColumnBaseType.None),
                BasePlateThickness = d.BasePlateThickness ?? 20.0,
                BasePlateMargin = d.BasePlateMargin ?? 120.0,
                BaseStiffenerHeight = d.BaseStiffenerHeight ?? 180.0,
                AnchorBoltDia = d.AnchorBoltDia ?? 24.0,
                AnchorBoltCount = d.AnchorBoltCount ?? 4,
                PedestalWidth = d.PedestalWidth ?? 600.0,
                PedestalLength = d.PedestalLength ?? 600.0,
                PedestalDepth = d.PedestalDepth ?? 600.0,
                SupportRoot = ParseEnum(d.SupportRoot, SupportRootType.WallExpansionPlate),
                SupportInverted = d.SupportInverted ?? false,
                PipeClamp = ParseEnum(d.PipeClamp, defaultClamp),
                PipeNominalDia = d.PipeNominalDia ?? 100.0,
                PipeCount = d.PipeCount ?? 1,
                PipeSpacing = d.PipeSpacing ?? 0.0,
                PipeSpecsText = d.PipeSpecsText ?? string.Empty,
                PipeSpacingsText = d.PipeSpacingsText ?? string.Empty,
                PipeClampPositionsSerialized = d.PipeClampPositionsSerialized ?? string.Empty,
                RackTierCount = d.RackTierCount ?? 0,
                RackBaySpacingsText = d.RackBaySpacingsText ?? string.Empty,
                RackBraceMode = ParseEnum(d.RackBraceMode, RackBraceMode.Both),
                ZoneBaysXText = d.ZoneBaysXText ?? string.Empty,
                ZoneBaysYText = d.ZoneBaysYText ?? string.Empty,
                PlateShapeMode = ParseEnum(d.PlateShapeMode, SteelPlateShapeMode.Rectangle),
                PlateOrientation = ParseEnum(d.PlateOrientation, SteelPlateOrientation.Horizontal),
                PlateSurfaceType = ParseEnum(d.PlateSurfaceType, SteelPlateSurfaceType.Plain),
                PlateThickness = d.PlateThickness ?? 12.0,
                PlateWaveHeight = d.PlateWaveHeight ?? 0.0,
                PlateWaveLength = d.PlateWaveLength ?? 0.0,
                PlateWeirNotchWidth = d.PlateWeirNotchWidth ?? 120.0,
                PlateWeirNotchDepth = d.PlateWeirNotchDepth ?? 60.0,
                PlateWeirNotchCount = d.PlateWeirNotchCount ?? 4,
                PlateBottomWidth = d.PlateBottomWidth ?? 300.0,
                PlateBottomLength = d.PlateBottomLength ?? 300.0,
                PlateContourSerialized = d.PlateContourSerialized ?? string.Empty,
                PlateBoltEnabled = d.PlateBoltEnabled ?? false,
                PlateBoltDiameter = d.PlateBoltDiameter ?? 20.0,
                PlateBoltGrade = string.IsNullOrWhiteSpace(d.PlateBoltGrade) ? "10.9S" : d.PlateBoltGrade,
                PlateBoltRows = d.PlateBoltRows ?? 2,
                PlateBoltColumns = d.PlateBoltColumns ?? 2,
                PlateBoltEdgeMargin = d.PlateBoltEdgeMargin ?? 50.0,
                PlateBoltLength = d.PlateBoltLength ?? 0.0
            };

            if (!string.IsNullOrWhiteSpace(d.PlateBoltDesignation))
            {
                p.PlateBoltDesignation = d.PlateBoltDesignation;
            }

            return new StructureTemplate
            {
                Id = string.IsNullOrEmpty(d.Id) ? Guid.NewGuid().ToString("N") : d.Id,
                Name = d.Name.Trim(),
                Note = d.Note ?? string.Empty,
                StructureType = type,
                CreatedAt = d.CreatedAt == default(DateTime) ? DateTime.Now : d.CreatedAt,
                UpdatedAt = d.UpdatedAt == default(DateTime) ? DateTime.Now : d.UpdatedAt,
                ColumnSectionType = ParseShapeType(d.ColumnSectionType, p.ColumnSection),
                BeamSectionType = ParseShapeType(d.BeamSectionType, p.BeamSection),
                BraceSectionType = ParseShapeType(d.BraceSectionType, p.BraceSection),
                Parameters = p
            };
        }

        private static void WriteJson<T>(string path, T value)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, value);
                string json = Encoding.UTF8.GetString(ms.ToArray());
                // 缩进一下便于人工查看与 diff
                File.WriteAllText(path, PrettyPrint(json), new UTF8Encoding(true));
            }
        }

        private static T ReadJson<T>(string path) where T : class
        {
            if (!File.Exists(path)) return null;
            string json = File.ReadAllText(path, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json)) return null;

            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                return serializer.ReadObject(ms) as T;
            }
        }

        /// <summary>简单缩进，便于人工查看（不影响反序列化）。</summary>
        private static string PrettyPrint(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;

            var sb = new StringBuilder(json.Length + 256);
            int indent = 0;
            bool inString = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"' && (i == 0 || json[i - 1] != '\\')) inString = !inString;

                if (!inString && (c == '{' || c == '['))
                {
                    sb.Append(c).Append('\n');
                    indent++;
                    sb.Append(' ', indent * 2);
                }
                else if (!inString && (c == '}' || c == ']'))
                {
                    sb.Append('\n');
                    indent = Math.Max(0, indent - 1);
                    sb.Append(' ', indent * 2).Append(c);
                }
                else if (!inString && c == ',')
                {
                    sb.Append(c).Append('\n').Append(' ', indent * 2);
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // 首次运行的内置模板（替代原先写死的轻/中/重）
        // ------------------------------------------------------------------

        private static IEnumerable<StructureTemplate> BuildSeedTemplates()
        {
            var list = new List<StructureTemplate>();

            void Seed(string name, string note, ParametricStructureType type, double span, double height, double subH, string col, string beam, string brace)
            {
                var p = new SteelStructureParams
                {
                    Tag = string.Empty,
                    StructureType = type,
                    Span = span,
                    Height = height,
                    SubHeight = subH,
                    Length = 1500,
                    BayCount = 2,
                    ColumnSection = col,
                    BeamSection = beam,
                    BraceSection = brace,
                    Material = "Q355B"
                };
                list.Add(new StructureTemplate
                {
                    Name = name,
                    Note = note,
                    StructureType = type,
                    Parameters = p
                });
            }

            Seed("门架-轻型 3m", "小跨度轻型门式刚架，HW200 系列", ParametricStructureType.PortalFrame, 3000, 3600, 1800, "HW200x200x8x12", "HW200x200x8x12", "L100x100x8");
            Seed("门架-中型 6m", "常规厂房跨度，HN 系列主梁", ParametricStructureType.PortalFrame, 6000, 6000, 3000, "HW300x300x10x15", "HN400x200x8x13", "L125x125x10");
            Seed("门架-重型 12m", "大跨度重载门架，焊接 H 型钢", ParametricStructureType.PortalFrame, 12000, 9000, 4500, "HW400x400x13x21", "BH800x300x14x26", "L160x160x12");

            Seed("桁架-轻型 12m", "双坡屋面桁架", ParametricStructureType.RoofTruss, 12000, 5000, 1500, "HW300x300x10x15", "HW250x250x9x14", "L90x90x8");
            Seed("桁架-重型 24m", "大跨屋面桁架", ParametricStructureType.RoofTruss, 24000, 8000, 3000, "HW400x400x13x21", "HW350x350x12x19", "L125x125x10");

            Seed("平台-标准 6x4", "四柱检修平台含护栏", ParametricStructureType.SpacePlatform, 6000, 3000, 1050, "HW200x200x8x12", "HW250x125x6x9", "L75x75x6");
            Seed("栏杆-标准 1.2m", "GB 4053.3 平台栏杆", ParametricStructureType.HandrailGuardrail, 6000, 1200, 1500, "P42x3.5", "P42x3.5", "P42x3.5");

            Seed("斜梯-标准 3m", "直跑钢斜梯含双侧扶手", ParametricStructureType.StraightStair, 3000, 3000, 900, "C160x60x20x2.5", "P42x3.5", "PL4x250");

            return list;
        }
    }
}
