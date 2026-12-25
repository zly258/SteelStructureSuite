using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace SteelStructureSuite.Services.Templates
{
    /// <summary>
    /// 自由组合体模板库：保存于 %LocalAppData%\SteelStructureSuite\AssemblyTemplates.json。
    /// </summary>
    public static class AssemblyTemplateStore
    {
        private static List<AssemblyTemplate> _cache;
        private static readonly object Sync = new object();
        private static string _storagePathOverride;

        /// <summary>供单元测试注入隔离的组合体模板库 JSON 文件路径（传 null 恢复默认 %LocalAppData% 路径）。</summary>
        public static void SetStoragePathOverride(string customFilePath)
        {
            lock (Sync)
            {
                _storagePathOverride = string.IsNullOrWhiteSpace(customFilePath) ? null : customFilePath;
                _cache = null;
            }
        }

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
                return Path.Combine(FolderPath, "AssemblyTemplates.json");
            }
        }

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

        public static List<AssemblyTemplate> GetAll()
        {
            lock (Sync)
            {
                EnsureLoaded();
                return _cache.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToList();
            }
        }

        public static void SaveOrUpdate(AssemblyTemplate tpl)
        {
            if (tpl == null || string.IsNullOrWhiteSpace(tpl.Name)) return;
            lock (Sync)
            {
                EnsureLoaded();
                int idx = _cache.FindIndex(t =>
                    string.Equals(t.Id, tpl.Id, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t.Name, tpl.Name, StringComparison.OrdinalIgnoreCase));
                tpl.UpdatedAt = DateTime.Now;
                if (idx >= 0)
                {
                    tpl.Id = _cache[idx].Id;
                    tpl.CreatedAt = _cache[idx].CreatedAt;
                    _cache[idx] = tpl;
                }
                else
                {
                    _cache.Add(tpl);
                }
                Persist();
            }
        }

        public static bool Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            lock (Sync)
            {
                EnsureLoaded();
                int removed = _cache.RemoveAll(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
                if (removed > 0) Persist();
                return removed > 0;
            }
        }

        public static bool Rename(string id, string newName)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(newName)) return false;
            lock (Sync)
            {
                EnsureLoaded();
                var target = _cache.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
                if (target == null) return false;
                target.Name = newName.Trim();
                target.UpdatedAt = DateTime.Now;
                Persist();
                return true;
            }
        }

        public static void Reload()
        {
            lock (Sync)
            {
                _cache = null;
                EnsureLoaded();
            }
        }

        public static int ImportRange(IEnumerable<AssemblyTemplate> items, out int skippedCount)
        {
            skippedCount = 0;
            if (items == null) return 0;

            int added = 0;
            lock (Sync)
            {
                EnsureLoaded();
                foreach (AssemblyTemplate src in items)
                {
                    if (src == null || string.IsNullOrWhiteSpace(src.Name) || src.Members == null || src.Members.Count == 0)
                        continue;

                    bool exists = _cache.Any(t =>
                        (!string.IsNullOrWhiteSpace(src.Id) && string.Equals(t.Id, src.Id, StringComparison.OrdinalIgnoreCase)) ||
                        string.Equals((t.Name ?? string.Empty).Trim(), src.Name.Trim(), StringComparison.CurrentCultureIgnoreCase));
                    if (exists)
                    {
                        skippedCount++;
                        continue;
                    }

                    src.Id = string.IsNullOrWhiteSpace(src.Id) ? Guid.NewGuid().ToString("N") : src.Id;
                    src.Name = src.Name.Trim();
                    src.UpdatedAt = DateTime.Now;
                    _cache.Add(src);
                    added++;
                }
                if (added > 0) Persist();
            }
            return added;
        }

        public static void ExportTo(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("导出路径不能为空。");
            lock (Sync)
            {
                EnsureLoaded();
                var dto = new AssemblyFileDto { Version = 1, Templates = _cache };
                var ser = new DataContractJsonSerializer(typeof(AssemblyFileDto));
                using (var ms = new MemoryStream())
                {
                    ser.WriteObject(ms, dto);
                    File.WriteAllText(filePath, Encoding.UTF8.GetString(ms.ToArray()), Encoding.UTF8);
                }
            }
        }

        public static int ImportFrom(string filePath, out int skippedCount)
        {
            skippedCount = 0;
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("组合体模板文件不存在。", filePath);

            string json = File.ReadAllText(filePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json)) return 0;

            var ser = new DataContractJsonSerializer(typeof(AssemblyFileDto));
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                if (ser.ReadObject(ms) is AssemblyFileDto dto && dto.Templates != null)
                    return ImportRange(dto.Templates, out skippedCount);
            }
            return 0;
        }

        public static int CountImportConflicts(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return 0;
            string json = File.ReadAllText(filePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json)) return 0;

            var ser = new DataContractJsonSerializer(typeof(AssemblyFileDto));
            AssemblyFileDto dto;
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                dto = ser.ReadObject(ms) as AssemblyFileDto;
            }
            if (dto?.Templates == null) return 0;

            lock (Sync)
            {
                EnsureLoaded();
                int count = 0;
                foreach (AssemblyTemplate src in dto.Templates)
                {
                    if (src == null || string.IsNullOrWhiteSpace(src.Name) || src.Members == null || src.Members.Count == 0)
                        continue;
                    bool exists = _cache.Any(t =>
                        (!string.IsNullOrWhiteSpace(src.Id) && string.Equals(t.Id, src.Id, StringComparison.OrdinalIgnoreCase)) ||
                        string.Equals((t.Name ?? string.Empty).Trim(), src.Name.Trim(), StringComparison.CurrentCultureIgnoreCase));
                    if (exists) count++;
                }
                return count;
            }
        }

        public static int ImportFrom(
            string filePath,
            bool overwriteExisting,
            out int overwrittenCount,
            out int skippedCount)
        {
            overwrittenCount = 0;
            skippedCount = 0;
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("组合体模板文件不存在。", filePath);

            string json = File.ReadAllText(filePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json)) return 0;

            var ser = new DataContractJsonSerializer(typeof(AssemblyFileDto));
            AssemblyFileDto dto;
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                dto = ser.ReadObject(ms) as AssemblyFileDto;
            }
            if (dto?.Templates == null) return 0;

            int added = 0;
            lock (Sync)
            {
                EnsureLoaded();
                foreach (AssemblyTemplate src in dto.Templates)
                {
                    if (src == null || string.IsNullOrWhiteSpace(src.Name) || src.Members == null || src.Members.Count == 0)
                        continue;

                    int idx = _cache.FindIndex(t =>
                        (!string.IsNullOrWhiteSpace(src.Id) && string.Equals(t.Id, src.Id, StringComparison.OrdinalIgnoreCase)) ||
                        string.Equals((t.Name ?? string.Empty).Trim(), src.Name.Trim(), StringComparison.CurrentCultureIgnoreCase));

                    if (idx >= 0)
                    {
                        if (!overwriteExisting)
                        {
                            skippedCount++;
                            continue;
                        }
                        src.Id = _cache[idx].Id;
                        src.CreatedAt = _cache[idx].CreatedAt;
                        src.Name = src.Name.Trim();
                        src.UpdatedAt = DateTime.Now;
                        _cache[idx] = src;
                        overwrittenCount++;
                    }
                    else
                    {
                        src.Id = string.IsNullOrWhiteSpace(src.Id) ? Guid.NewGuid().ToString("N") : src.Id;
                        src.Name = src.Name.Trim();
                        src.UpdatedAt = DateTime.Now;
                        _cache.Add(src);
                        added++;
                    }
                }
                if (added > 0 || overwrittenCount > 0) Persist();
            }
            return added;
        }

        private static void EnsureLoaded()
        {
            if (_cache != null) return;
            _cache = new List<AssemblyTemplate>();
            try
            {
                if (!File.Exists(StoreFilePath)) return;
                string json = File.ReadAllText(StoreFilePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return;
                var ser = new DataContractJsonSerializer(typeof(AssemblyFileDto));
                using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    if (ser.ReadObject(ms) is AssemblyFileDto dto && dto.Templates != null)
                        _cache = dto.Templates;
                }
            }
            catch
            {
                _cache = new List<AssemblyTemplate>();
            }
        }

        private static void Persist()
        {
            var dto = new AssemblyFileDto { Version = 1, Templates = _cache };
            var ser = new DataContractJsonSerializer(typeof(AssemblyFileDto));
            string tmp = StoreFilePath + ".tmp";
            using (var ms = new MemoryStream())
            {
                ser.WriteObject(ms, dto);
                File.WriteAllText(tmp, Encoding.UTF8.GetString(ms.ToArray()), Encoding.UTF8);
            }
            if (File.Exists(StoreFilePath)) File.Delete(StoreFilePath);
            File.Move(tmp, StoreFilePath);
        }

        [DataContract]
        private sealed class AssemblyFileDto
        {
            [DataMember(Order = 1)] public int Version { get; set; } = 1;
            [DataMember(Order = 2)] public List<AssemblyTemplate> Templates { get; set; } = new List<AssemblyTemplate>();
        }
    }
}
