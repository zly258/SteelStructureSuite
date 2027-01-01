using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>语义校验与默认值展开结果。</summary>
    public sealed class DslSemanticResult
    {
        public DslDocument HydratedDocument { get; set; }
        public Dictionary<string, AxisGridParams> ResolvedAxisGrids { get; } = new Dictionary<string, AxisGridParams>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, DslWorldPoint> ResolvedPlacements { get; } = new Dictionary<string, DslWorldPoint>(StringComparer.OrdinalIgnoreCase);
        public List<DslDiagnostic> Diagnostics { get; } = new List<DslDiagnostic>();

        public bool IsValid
        {
            get
            {
                for (int i = 0; i < Diagnostics.Count; i++)
                {
                    if (Diagnostics[i].Severity == CheckSeverity.Fail) return false;
                }
                return HydratedDocument != null;
            }
        }
    }

    /// <summary>
    /// DSL 语义校验器：完全复用 ComponentStandardRegistry、SectionCatalogService.TryFindByName、
    /// BoltCatalogService.GetByDesignation、AxisGridParams.Validate 与 AxisGridPlanner.Build。
    /// </summary>
    public static class DslSemanticValidator
    {
        public static DslSemanticResult ValidateAndHydrate(DslDocument rawDocument)
        {
            var result = new DslSemanticResult();
            if (rawDocument == null)
            {
                result.Diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-SEM-000",
                    Severity = CheckSeverity.Fail,
                    Path = "$",
                    Message = "输入 DslDocument 不能为空。"
                });
                return result;
            }

            DslDocument doc = DslDefaultHydrator.Hydrate(rawDocument);
            result.HydratedDocument = doc;

            bool allowSectionFallback = doc.ValidationPolicy != null &&
                                        doc.ValidationPolicy.AllowSectionFallback.GetValueOrDefault(false);

            // 1. 校验并构建全部轴网（复用 AxisGridParams.Validate + AxisGridPlanner.Build）
            for (int i = 0; i < doc.AxisGrids.Count; i++)
            {
                var g = doc.AxisGrids[i];
                string path = $"$.axisGrids[{i}]";
                AxisGridParams gridParams = BuildAxisGridParams(g, path, result.Diagnostics);
                if (gridParams == null) continue;

                string err = gridParams.Validate();
                if (!string.IsNullOrEmpty(err))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-GRID-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = g.Id ?? string.Empty,
                        Path = path,
                        Message = $"轴网 {g.Id} 参数校验失败：{err}"
                    });
                    continue;
                }

                // 验证规划器可无异常生成几何
                AxisGridPlanner.Build(gridParams);
                result.ResolvedAxisGrids[g.Id.Trim()] = gridParams;
            }

            // 2. 校验轴网联动建模配置
            for (int i = 0; i < doc.GridModelings.Count; i++)
            {
                var gm = doc.GridModelings[i];
                string path = $"$.gridModelings[{i}]";
                if (gm == null) continue;

                if (string.IsNullOrWhiteSpace(gm.GridId) || !result.ResolvedAxisGrids.ContainsKey(gm.GridId.Trim()))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-GM-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = gm.Id ?? string.Empty,
                        Path = path + ".gridId",
                        Message = $"轴网联动建模 {gm.Id} 引用的轴网 {gm.GridId} 未通过校验或不存在。"
                    });
                }

                string kind = (gm.Kind ?? string.Empty).Trim();
                if (!string.Equals(kind, "Columns", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(kind, "Beams", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(kind, "Platform", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(kind, "Braces", StringComparison.OrdinalIgnoreCase))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-GM-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = gm.Id ?? string.Empty,
                        Path = path + ".kind",
                        Message = $"不支持的轴网联动类型：{gm.Kind}（仅支持 Columns / Beams / Platform / Braces）。"
                    });
                }

                if (gm.Options != null)
                {
                    ValidateSectionIfPresent(gm.Options.SectionName, gm.Id, path + ".options.sectionName", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(gm.Options.CornerSectionName, gm.Id, path + ".options.cornerSectionName", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(gm.Options.EdgeSectionName, gm.Id, path + ".options.edgeSectionName", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(gm.Options.PrimarySectionName, gm.Id, path + ".options.primarySectionName", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(gm.Options.SecondarySectionName, gm.Id, path + ".options.secondarySectionName", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(gm.Options.HandrailSectionName, gm.Id, path + ".options.handrailSectionName", allowSectionFallback, result.Diagnostics);
                }
            }

            // 3. 校验全部参数化构件
            for (int i = 0; i < doc.Structures.Count; i++)
            {
                var st = doc.Structures[i];
                string path = $"$.structures[{i}]";
                if (st == null) continue;

                if(st.ProfileExtrusion!=null||st.ProfileRevolution!=null||st.SphericalCap!=null||st.EllipsoidalHead!=null||st.SphericalJoint!=null||st.WeldedGratingPanel!=null||st.CircularTubePath!=null||st.ClippedSteelStock!=null||st.TankShell!=null||st.TankSpiralStair!=null||st.TankRoofPlatform!=null||st.SaddleSupport!=null)
                {
                    result.Diagnostics.Add(new DslDiagnostic{Code="DSL-PROFILE-GEOM-ONLY",Severity=CheckSeverity.Fail,
                        NodeId=st.Id,Path=path+".profileExtrusion",Message="Explicit profile geometry is supported only by the geometry-only gate, not engineering approval."});
                    continue;
                }

                if (!TryParseEnumStrict(st.StructureType, out ParametricStructureType stType))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-STRUCT-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = st.Id ?? string.Empty,
                        Path = path + ".structureType",
                        Message = $"未知的参数化构件类型：\"{st.StructureType}\"。",
                        Suggestion = "请从 capability-index.json 中选择有效的 ParametricStructureType 枚举名。"
                    });
                    continue;
                }

                StandardCatalogEntry entry = ComponentStandardRegistry.GetByStructureType(stType);
                if (entry == null)
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-STRUCT-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = st.Id ?? string.Empty,
                        Path = path + ".structureType",
                        Message = $"构件类型 {stType} 未在 ComponentStandardRegistry 中登记。"
                    });
                }

                if (stType == ParametricStructureType.LinearSteelMember &&
                    st.Geometry?.Span is double memberSpan &&
                    (double.IsNaN(memberSpan) || double.IsInfinity(memberSpan) || memberSpan < 50 || memberSpan > 1000000))
                    result.Diagnostics.Add(new DslDiagnostic { Code = "DSL-MEMBER-001", Severity = CheckSeverity.Fail,
                        NodeId = st.Id, Path = path + ".geometry.span",
                        Message = "独立杆件水平投影长度必须为 50~1000000 mm；禁止静默放大。" });

                if (stType == ParametricStructureType.SteelColumn &&
                    st.Geometry?.Height is double verticalHeight &&
                    (double.IsNaN(verticalHeight) || double.IsInfinity(verticalHeight) ||
                    verticalHeight < (string.IsNullOrWhiteSpace(st.Options?.BaseType) || string.Equals(st.Options.BaseType, "None", StringComparison.OrdinalIgnoreCase) ? 1 : 250) || verticalHeight > 1000000))
                    result.Diagnostics.Add(new DslDiagnostic { Code = "DSL-COLUMN-001", Severity = CheckSeverity.Fail,
                        NodeId = st.Id, Path = path + ".geometry.height",
                        Message = "无柱脚竖向型钢实际高度须为1~1000000 mm；带柱脚仍须至少250 mm，禁止静默放大。" });

                if (st.Sections != null)
                {
                    ValidateSectionIfPresent(st.Sections.ColumnSection, st.Id, path + ".sections.columnSection", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(st.Sections.BeamSection, st.Id, path + ".sections.beamSection", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(st.Sections.BraceSection, st.Id, path + ".sections.braceSection", allowSectionFallback, result.Diagnostics);
                }
                if ((stType == ParametricStructureType.LinearSteelMember || stType == ParametricStructureType.SteelColumn) &&
                    string.IsNullOrWhiteSpace(st.Sections?.ColumnSection))
                {
                    bool hasOther = !string.IsNullOrWhiteSpace(st.Sections?.BeamSection) || !string.IsNullOrWhiteSpace(st.Sections?.BraceSection);
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-SEC-002",
                        Severity = allowSectionFallback ? CheckSeverity.Warning : CheckSeverity.Fail,
                        NodeId = st.Id ?? string.Empty,
                        Path = path + ".sections.columnSection",
                        Message = hasOther
                            ? $"{stType} 实际截面键为 sections.columnSection；当前仅填写 beamSection/braceSection 不会生效，请迁移到 columnSection。"
                            : $"{stType} 必须在 sections.columnSection 提供标准型钢库中的真实截面代号，禁止默认替代。",
                        Suggestion = "从 skill resources/catalog-sections.compact.json 选择真实截面代号，并同步更新 .parameters.json 绑定与 sourceSha256。"
                    });
                }

                if (st.Options != null)
                {
                    ValidateStructureOptions(st.Options, st.Id, path + ".options", allowSectionFallback, result.Diagnostics);
                    var opt = st.Options;
                    bool hasSpiral = opt.SpiralStepCount.HasValue || !string.IsNullOrWhiteSpace(opt.SpiralTreadMode) ||
                        opt.SpiralTreadDepth.HasValue || opt.SpiralTreadThickness.HasValue || opt.SpiralTreadLipHeight.HasValue ||
                        opt.SpiralAngleLeg.HasValue || opt.SpiralAngleThickness.HasValue;
                    if (hasSpiral && stType != ParametricStructureType.SpiralStair)
                        result.Diagnostics.Add(new DslDiagnostic { Code="DSL-SPIRAL-002", Severity=CheckSeverity.Fail,
                            NodeId=st.Id, Path=path+".options", Message="盘梯踏步参数仅适用于 SpiralStair。" });
                    if (stType == ParametricStructureType.SpiralStair && st.Geometry?.Span is double dia &&
                        st.Geometry.Length is double width && st.Geometry.Height is double height && st.Geometry.SubHeight is double sweep)
                    {
                        try
                        {
                            var geometry = new SteelStructureSuite.Domain.Engineering.SpiralStairGeometry(new SteelStructureSuite.Domain.Models.SteelStructureParams
                            {
                                Span=dia, Length=width, Height=height, SubHeight=sweep, SpiralStepCount=opt.SpiralStepCount??0,
                                SpiralTreadMode=opt.SpiralTreadMode??"FoldedPlate", SpiralTreadDepth=opt.SpiralTreadDepth??280,
                                SpiralTreadThickness=opt.SpiralTreadThickness??4, SpiralTreadLipHeight=opt.SpiralTreadLipHeight??40,
                                SpiralAngleLeg=opt.SpiralAngleLeg??50, SpiralAngleThickness=opt.SpiralAngleThickness??5
                            });
                            if(geometry.NeedsReview)
                                result.Diagnostics.Add(new DslDiagnostic { Code="DSL-SPIRAL-DIM-REVIEW", Severity=CheckSeverity.Warning,
                                    NodeId=st.Id,Path=path+".geometry",Message="盘梯实际步高/步距或圈间净空需复核；几何建模不等于工程承载验收。" });
                        }
                        catch (ArgumentException ex)
                        {
                            result.Diagnostics.Add(new DslDiagnostic { Code="DSL-SPIRAL-003", Severity=CheckSeverity.Fail,
                                NodeId=st.Id, Path=path+".geometry", Message=ex.Message });
                        }
                    }
                    if(st.Options.SectionRollDeg.HasValue)
                    {
                        var r=st.Options.SectionRollDeg.Value;
                        bool IsDefault(string value,string expected)=>string.IsNullOrWhiteSpace(value)||string.Equals(value,expected,StringComparison.OrdinalIgnoreCase);
                        bool valid=(stType==ParametricStructureType.LinearSteelMember||stType==ParametricStructureType.SteelColumn) &&
                            !double.IsNaN(r)&&!double.IsInfinity(r)&&Math.Abs(r)<=360 &&
                            IsDefault(st.Options.SectionOrientation,"Vertical")&&IsDefault(st.Options.SectionAlign,"Center")&&
                            IsDefault(st.Options.PlanAlign,"Center")&&IsDefault(st.Options.BaseType,"None");
                        if(!valid)result.Diagnostics.Add(new DslDiagnostic { Code="DSL-ROLL-001", Severity=CheckSeverity.Fail,
                            NodeId=st.Id,Path=path+".options.sectionRollDeg",Message="任意截面旋转须为 ±360° 内有限角度，仅支持居中无柱脚独立直杆/立柱，不得与旧方向枚举混用。" });
                    }
                    var angles = new double?[] { st.Options.StartCutYawDeg, st.Options.StartCutPitchDeg, st.Options.EndCutYawDeg, st.Options.EndCutPitchDeg };
                    if(!string.IsNullOrWhiteSpace(st.Options.MemberMachining))
                    {
                        bool columnMach=stType==ParametricStructureType.SteelColumn,linearMach=stType==ParametricStructureType.LinearSteelMember;
                        double stockLength=columnMach?st.Geometry?.Height??0:Math.Sqrt(Math.Pow(st.Geometry?.Span??0,2)+Math.Pow(st.Options.EndPointOffsetZ??0,2));
                        bool DefaultOption(string value,string expected)=>string.IsNullOrWhiteSpace(value)||string.Equals(value,expected,StringComparison.OrdinalIgnoreCase);
                        string machiningError="仅支持无柱脚居中独立直杆/立柱。";
                        bool fishmouth=st.Options.MemberMachining.Split(';').Any(t=>t.StartsWith("F,",StringComparison.Ordinal));
                        bool machiningValid=(columnMach||linearMach)&&(!fishmouth||st.DecomposeToMembers!=true&&(!linearMach||(st.Geometry?.Span??0)>=50))&&DefaultOption(st.Options.BaseType,"None")&&
                            DefaultOption(st.Options.SectionAlign,"Center")&&DefaultOption(st.Options.PlanAlign,"Center")&&
                            MemberMachiningGeometry.TryPlan(st.Options.MemberMachining,SectionCatalogService.TryFindByName(st.Sections?.ColumnSection),
                                 stockLength,angles[0]??0,angles[1]??0,angles[2]??0,angles[3]??0,out _,out machiningError);
                        if(!machiningValid)result.Diagnostics.Add(new DslDiagnostic{Code="DSL-MACHINING-001",Severity=CheckSeverity.Fail,
                            NodeId=st.Id,Path=path+".options.memberMachining",Message=machiningError});
                    }
                    if(st.Options.MemberTaperEndDiameterMm.HasValue)
                    {
                        bool col=stType==ParametricStructureType.SteelColumn,lin=stType==ParametricStructureType.LinearSteelMember;
                        double len=col?st.Geometry?.Height??0:Math.Sqrt(Math.Pow(st.Geometry?.Span??0,2)+Math.Pow(st.Options.EndPointOffsetZ??0,2));
                        bool Def(string v,string d)=>string.IsNullOrWhiteSpace(v)||string.Equals(v,d,StringComparison.OrdinalIgnoreCase);
                        if(!(col||lin)||(!col&&(st.Geometry?.Span??0)<50)||st.DecomposeToMembers==true||
                            !Def(st.Options.BaseType,"None")||!Def(st.Options.SectionAlign,"Center")||!Def(st.Options.PlanAlign,"Center")||(col&&!Def(st.Options.SectionOrientation,"Vertical"))||
                            !string.IsNullOrWhiteSpace(st.Options.MemberMachining)||
                            !MemberEndCutGeometry.TryPlanTaperedPipe(SectionCatalogService.TryFindByName(st.Sections?.ColumnSection),len,
                                st.Options.MemberTaperEndDiameterMm.Value,angles[0]??0,angles[1]??0,angles[2]??0,angles[3]??0,out _,out _,out _))
                            result.Diagnostics.Add(new DslDiagnostic{Code="DSL-TAPER-001",Severity=CheckSeverity.Fail,NodeId=st.Id,
                                Path=path+".options.memberTaperEndDiameterMm",Message="仅居中、无柱脚、无附加孔槽的独立圆锥空心管可使用有效端径。"});
                    }
                    else if (angles.Any(x => x.HasValue))
                    {
                        bool column = stType == ParametricStructureType.SteelColumn;
                        bool linear = stType == ParametricStructureType.LinearSteelMember;
                        double length = column ? st.Geometry?.Height ?? 0 : Math.Sqrt(Math.Pow(st.Geometry?.Span ?? 0, 2) + Math.Pow(st.Options.EndPointOffsetZ ?? 0,2));
                        var section = SectionCatalogService.TryFindByName(st.Sections?.ColumnSection);
                        bool baseFree = string.IsNullOrWhiteSpace(st.Options.BaseType) || string.Equals(st.Options.BaseType, "None", StringComparison.OrdinalIgnoreCase);
                        bool stockDimensions = column ? (st.Geometry?.Height ?? 0) >= 1 : (st.Geometry?.Span ?? 0) >= 50;
                        bool supported = (column || linear) && baseFree && stockDimensions &&
                            MemberEndCutGeometry.TryPlan(section, length, angles[0] ?? 0, angles[1] ?? 0, angles[2] ?? 0, angles[3] ?? 0, out _, out _);
                        if (!supported)
                            result.Diagnostics.Add(new DslDiagnostic { Code="DSL-MITER-001", Severity=CheckSeverity.Fail, NodeId=st.Id,
                                Path=path+".options", Message="端部斜切仅适用于无柱脚独立受支持等截面杆件，角度须有限且在 ±60°，保留原始毛坯长度；必须有足够剩余材料。" });
                    }
                }

                if (FoldedPlate90Geometry.IsFold(st.Options?.PlateContourSerialized) && stType != ParametricStructureType.SteelPlate)
                    result.Diagnostics.Add(new DslDiagnostic {Code="DSL-FOLD90-001",Severity=CheckSeverity.Fail,NodeId=st.Id,Path=path+".options",Message="B90 只能用于独立钢板。"});
                if (stType == ParametricStructureType.SteelPlate)
                {
                    bool polygon = string.Equals(st.Options?.PlateShapeMode, "Polygon", StringComparison.OrdinalIgnoreCase);
                    bool rectangle = string.IsNullOrWhiteSpace(st.Options?.PlateShapeMode) ||
                        string.Equals(st.Options.PlateShapeMode, "Rectangle", StringComparison.OrdinalIgnoreCase);
                    bool vertical = string.Equals(st.Options?.PlateOrientation, "Vertical", StringComparison.OrdinalIgnoreCase);
                    double? planarWidth = vertical ? st.Geometry?.Height : st.Geometry?.Length;
                    if (st.Geometry?.PlateThicknessMm is double thickness &&
                        (double.IsNaN(thickness) || double.IsInfinity(thickness) || thickness < 2))
                        result.Diagnostics.Add(new DslDiagnostic { Code = "DSL-PLATE-001", Severity = CheckSeverity.Fail,
                            NodeId = st.Id, Path = path + ".geometry.plateThicknessMm",
                            Message = "板厚必须至少为 2 mm；不允许原生建模静默放大。" });
                    if (rectangle && ((st.Geometry?.Span is double span &&
                            (double.IsNaN(span) || double.IsInfinity(span) || span < 10)) ||
                        (planarWidth is double width && (double.IsNaN(width) || double.IsInfinity(width) || width < 10))))
                        result.Diagnostics.Add(new DslDiagnostic { Code = "DSL-PLATE-002", Severity = CheckSeverity.Fail,
                            NodeId = st.Id, Path = path + ".geometry",
                            Message = "矩形钢板平面尺寸必须至少为 10 mm；不允许原生建模静默放大。" });
                    bool pathPlate = string.Equals(st.Options?.PlateShapeMode,"PathExtruded",StringComparison.OrdinalIgnoreCase);
                    bool fold90=FoldedPlate90Geometry.IsFold(st.Options?.PlateContourSerialized);
                    if(fold90&&(!pathPlate||!vertical||!string.Equals(st.Options?.PlanAlign,"Center",StringComparison.OrdinalIgnoreCase)||
                        !string.Equals(st.Options?.PlateSurfaceType,"Plain",StringComparison.OrdinalIgnoreCase)||st.Options?.PlateBoltEnabled==true||
                        st.DecomposeToMembers==true||!FoldedPlate90Geometry.TryParse(st.Options.PlateContourSerialized,st.Geometry?.PlateThicknessMm??0,st.Geometry?.Height??0,out _)))
                        result.Diagnostics.Add(new DslDiagnostic {Code="DSL-FOLD90-001",Severity=CheckSeverity.Fail,NodeId=st.Id,Path=path+".options.plateContourSerialized",Message="B90 需要真实厚度、弯轴长度、90°内半径/两翼完整切边/合法贯孔与空间姿态，禁止退回普通折板。"});
                    if(pathPlate && !fold90 && ((st.Options?.PlateContourSerialized ?? "").Contains("A:") || (st.Options?.PlateContourSerialized ?? "").Contains("|F:") || PlateContourHoles.IsXzPath(st.Options?.PlateContourSerialized)))
                    {
                        if (!vertical || !string.Equals(st.Options?.PlanAlign,"Center",StringComparison.OrdinalIgnoreCase) ||
                            !st.Geometry.PlateThicknessMm.HasValue || !st.Geometry.Height.HasValue || st.Geometry.Height.Value<10 ||
                            !PlateContourHoles.TryPathFootprint(st.Options.PlateContourSerialized,st.Geometry.PlateThicknessMm.Value,out _) ||
                            !PlateContourHoles.TryReadFaceHoles(st.Options.PlateContourSerialized,st.Geometry.PlateThicknessMm.Value,st.Geometry.Height.Value,out _))
                            result.Diagnostics.Add(new DslDiagnostic { Code="DSL-PATH-001",Severity=CheckSeverity.Fail,NodeId=st.Id,Path=path+".options.plateContourSerialized",Message="紧凑弯板必须为明确竖向、居中、有效开口路径和合法直段面孔；禁止放大或回退。" });
                    }
                    if (polygon && !TryGetSimplePlateOutline(st.Options.PlateContourSerialized, out _, out _))
                        result.Diagnostics.Add(new DslDiagnostic { Code = "DSL-PLATE-003", Severity = CheckSeverity.Fail,
                            NodeId = st.Id, Path = path + ".options.plateContourSerialized",
                            Message = "多边形钢板必须给出有限、非退化、无自交的轮廓；不能退回矩形建模。" });
                }

                if (!DslPlacementResolver.TryResolve(st.Placement, result.ResolvedAxisGrids, out DslWorldPoint wp, out string placeErr))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-PLACE-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = st.Id ?? string.Empty,
                        Path = path + ".placement",
                        Message = placeErr
                    });
                }
                else if (!string.IsNullOrWhiteSpace(st.Id))
                {
                    result.ResolvedPlacements[st.Id.Trim()] = wp;
                }
            }

            // 4. 校验全部深化节点
            for (int i = 0; i < doc.Connections.Count; i++)
            {
                var cn = doc.Connections[i];
                string path = $"$.connections[{i}]";
                if (cn == null) continue;

                if (!TryParseEnumStrict(cn.ConnectionType, out ConnectionType connType))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-CONN-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = cn.Id ?? string.Empty,
                        Path = path + ".connectionType",
                        Message = $"未知的深化节点类型：\"{cn.ConnectionType}\"。",
                        Suggestion = "请从 capability-index.json 中选择有效的 ConnectionType 枚举名。"
                    });
                    continue;
                }

                if(cn.Detailing?.BoltLengthMm!=null||cn.Detailing?.WasherBoreMm!=null||cn.Detailing?.NutAcrossFlatsMm!=null)
                    result.Diagnostics.Add(new DslDiagnostic{Code="DSL-THROUGHBOLT-FIELDS",Severity=CheckSeverity.Fail,NodeId=cn.Id,Path=path+".detailing",Message="实际 boltLengthMm/washerBoreMm/nutAcrossFlatsMm 仅用于几何 ThroughBolt，不能混入普通节点。"});
                StandardCatalogEntry entry = ComponentStandardRegistry.GetByConnectionType(connType);
                if (entry == null)
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-CONN-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = cn.Id ?? string.Empty,
                        Path = path + ".connectionType",
                        Message = $"节点类型 {connType} 未在 ComponentStandardRegistry 中登记。"
                    });
                }

                if (cn.Members != null)
                {
                    ValidateSectionIfPresent(cn.Members.MainSection, cn.Id, path + ".members.mainSection", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(cn.Members.SecondarySection, cn.Id, path + ".members.secondarySection", allowSectionFallback, result.Diagnostics);
                }

                if (cn.Detailing != null && !string.IsNullOrWhiteSpace(cn.Detailing.BoltDesignation))
                {
                    var bolt = BoltCatalogService.GetByDesignation(cn.Detailing.BoltDesignation.Trim());
                    if (bolt == null)
                    {
                        var allBolts = BoltCatalogService.GetAll().Select(b => b.Designation).Take(8);
                        result.Diagnostics.Add(new DslDiagnostic
                        {
                            Code = "DSL-BOLT-001",
                            Severity = CheckSeverity.Fail,
                            NodeId = cn.Id ?? string.Empty,
                            Path = path + ".detailing.boltDesignation",
                            Message = $"螺栓规格 \"{cn.Detailing.BoltDesignation}\" 不在标准螺栓库中（共 {BoltCatalogService.GetAll().Count} 条）。",
                            Suggestion = "可选规格示例：" + string.Join(", ", allBolts)
                        });
                    }
                }

                if (cn.Frame != null)
                {
                    ValidateAxisVector(cn.Frame.MainAxis, cn.Id, path + ".frame.mainAxis", result.Diagnostics);
                    ValidateAxisVector(cn.Frame.SecondaryAxis, cn.Id, path + ".frame.secondaryAxis", result.Diagnostics);
                }

                if (!DslPlacementResolver.TryResolve(cn.Placement, result.ResolvedAxisGrids, out DslWorldPoint wp, out string placeErr))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-PLACE-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = cn.Id ?? string.Empty,
                        Path = path + ".placement",
                        Message = placeErr
                    });
                }
                else if (!string.IsNullOrWhiteSpace(cn.Id))
                {
                    result.ResolvedPlacements[cn.Id.Trim()] = wp;
                }
            }

            return result;
        }

        private static AxisGridParams BuildAxisGridParams(DslAxisGridSpec spec, string path, List<DslDiagnostic> diagnostics)
        {
            if (spec == null) return null;

            if (!TryParseEnumStrict(spec.Mode ?? "TwoDimensional", out AxisGridMode mode))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-GRID-002",
                    Severity = CheckSeverity.Fail,
                    NodeId = spec.Id ?? string.Empty,
                    Path = path + ".mode",
                    Message = $"无效的轴网模式：{spec.Mode}（仅支持 TwoDimensional / ThreeDimensional）。"
                });
                return null;
            }

            if (!TryParseEnumStrict(spec.YAxis?.LabelMode ?? "Numeric", out AxisGridLabelMode yLabelMode))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-GRID-003",
                    Severity = CheckSeverity.Fail,
                    NodeId = spec.Id ?? string.Empty,
                    Path = path + ".yAxis.labelMode",
                    Message = $"无效的 Y 轴编号方式：{spec.YAxis?.LabelMode}（仅支持 Numeric / Alphabetic）。"
                });
                return null;
            }

            if (!TryParseEnumStrict(spec.SlopeDirection ?? "AlongX", out AxisGridSlopeDirection slopeDir))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-GRID-004",
                    Severity = CheckSeverity.Fail,
                    NodeId = spec.Id ?? string.Empty,
                    Path = path + ".slopeDirection",
                    Message = $"无效的坡度方向：{spec.SlopeDirection}（仅支持 AlongX / AlongY）。"
                });
                return null;
            }

            var p = new AxisGridParams
            {
                Mode = mode,
                OriginX = spec.Origin != null && spec.Origin.Count > 0 ? spec.Origin[0] : 0.0,
                OriginY = spec.Origin != null && spec.Origin.Count > 1 ? spec.Origin[1] : 0.0,
                OriginZ = spec.Origin != null && spec.Origin.Count > 2 ? spec.Origin[2] : 0.0,
                XStartNumber = spec.XAxis?.StartNumber ?? 1,
                XNumberStep = spec.XAxis?.Step ?? 1,
                XNumberDigits = spec.XAxis?.Digits ?? 1,
                XSpacings = spec.XAxis?.Spacings != null ? new List<double>(spec.XAxis.Spacings) : new List<double>(),
                YLabelMode = yLabelMode,
                YStartNumber = spec.YAxis?.StartNumber ?? 1,
                YNumberDigits = spec.YAxis?.Digits ?? 1,
                YStartLetter = spec.YAxis?.StartLetter ?? "A",
                YNumberStep = spec.YAxis?.Step ?? 1,
                YSkipIoZ = spec.YAxis?.SkipIoZ ?? true,
                YSpacings = spec.YAxis?.Spacings != null ? new List<double>(spec.YAxis.Spacings) : new List<double>(),
                Levels = spec.Levels != null ? new List<double>(spec.Levels) : new List<double>(),
                LevelLabels = spec.LevelLabels != null ? new List<string>(spec.LevelLabels) : new List<string>(),
                SlopePercent = spec.SlopePercent ?? 0.0,
                SlopeDirection = slopeDir,
                DrawBubbles = spec.DrawBubbles ?? true,
                BubbleRadius = spec.BubbleRadius ?? 400.0,
                LabelTextHeight = spec.LabelTextHeight ?? 250.0,
                Extension = spec.Extension ?? 1000.0
            };

            return p;
        }

        /// <summary>Validates an inline/document-level custom section spec (metric mm) without polluting SectionCatalogService.</summary>
        public static bool TryValidateCustomSection(DslCustomSectionSpec spec, string nodeId, string path, List<DslDiagnostic> diagnostics, out SectionProfile profile)
        {
            profile = null;
            if (spec == null) return false;
            if (!TryParseEnumStrict(spec.ShapeType, out SectionShapeType shape))
            {
                diagnostics?.Add(new DslDiagnostic { Code="DSL-CSEC-001", Severity=CheckSeverity.Fail, NodeId=nodeId??"", Path=path+".shapeType", Message=$"无效自定义截面类型: {spec.ShapeType}" });
                return false;
            }
            bool finitePos(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && v > 0 && v <= 10000;
            if (!finitePos(spec.H) || !finitePos(spec.B) || !finitePos(spec.Tw) || !finitePos(spec.Tf) || spec.Tf * 2 >= spec.H || spec.Tw >= spec.B)
            {
                diagnostics?.Add(new DslDiagnostic { Code="DSL-CSEC-002", Severity=CheckSeverity.Fail, NodeId=nodeId??"", Path=path, Message="自定义截面尺寸无效（需 H/B/Tw/Tf > 0，且 2*Tf < H、Tw < B）。" });
                return false;
            }
            profile = new SectionProfile(string.IsNullOrWhiteSpace(spec.Name) ? $"CUSTOM_{spec.ShapeType}_{spec.H}x{spec.B}x{spec.Tw}x{spec.Tf}" : spec.Name.Trim(), shape, spec.H, spec.B, spec.Tw, spec.Tf)
            {
                RootRadiusMm = spec.RootRadiusMm ?? 0,
                OuterCornerRadiusMm = spec.OuterCornerRadiusMm ?? 0,
                InnerCornerRadiusMm = spec.InnerCornerRadiusMm ?? 0
            };
            return true;
        }

        private static void ValidateSectionIfPresent(
            string sectionName,
            string nodeId,
            string path,
            bool allowFallback,
            List<DslDiagnostic> diagnostics)
        {
            if (string.IsNullOrWhiteSpace(sectionName)) return;

            string trimmed = sectionName.Trim();
            SectionProfile found = SectionCatalogService.TryFindByName(trimmed);
            if (found != null) return;

            var suggestions = SuggestSimilarSections(trimmed, 5);
            diagnostics.Add(new DslDiagnostic
            {
                Code = "DSL-SEC-001",
                Severity = allowFallback ? CheckSeverity.Warning : CheckSeverity.Fail,
                NodeId = nodeId ?? string.Empty,
                Path = path,
                Message = $"型钢截面 \"{trimmed}\" 不存在于标准型钢库中（共 {SectionCatalogService.GetAllSections().Count} 条）。",
                Suggestion = suggestions.Count > 0
                    ? "候选相近规格：" + string.Join(", ", suggestions)
                    : "请从 catalog-sections.compact.json 中选择标准型钢代号。"
            });
        }

        private static List<string> SuggestSimilarSections(string query, int limit)
        {
            var allNames = SectionCatalogService.GetAllNames();
            string prefix = new string(query.TakeWhile(char.IsLetter).ToArray());
            var matches = new List<string>();
            if (!string.IsNullOrEmpty(prefix))
            {
                for (int i = 0; i < allNames.Count && matches.Count < limit; i++)
                {
                    if (allNames[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        matches.Add(allNames[i]);
                }
            }
            return matches;
        }

        private static void ValidateAxisVector(List<double> vec, string nodeId, string path, List<DslDiagnostic> diagnostics)
        {
            if (vec == null || vec.Count != 3)
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-VEC-001",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = path,
                    Message = "方向向量必须为包含 3 个数值的数组 [x, y, z]。"
                });
                return;
            }

            double normSq = vec[0] * vec[0] + vec[1] * vec[1] + vec[2] * vec[2];
            if (normSq < 1e-12)
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-VEC-002",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = path,
                    Message = "方向向量不能为零向量 [0, 0, 0]。"
                });
            }
        }

        internal static bool TryGetSimplePlateOutline(string contour, out double width, out double height)
        {
            width = height = 0;
            if (string.IsNullOrWhiteSpace(contour)) return false;
            if(PlateContourHoles.Outer(contour).Contains("A:"))
                return PlateContourHoles.TryExactPolygonOutline(contour,out _,out width,out height)&&PlateContourHoles.TryRead(contour,out _);
            if (!PlateContourHoles.TryReadOutline(contour, out var points)) return false;
            if (points.Count < 3 || points.Select(p => Tuple.Create(p[0], p[1])).Distinct().Count() != points.Count)
                return false;
            double Cross(double[] a, double[] b, double[] c) =>
                (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]);
            bool On(double[] a, double[] b, double[] c) =>
                Math.Abs(Cross(a, b, c)) <= 1e-9 &&
                c[0] >= Math.Min(a[0], b[0]) - 1e-9 && c[0] <= Math.Max(a[0], b[0]) + 1e-9 &&
                c[1] >= Math.Min(a[1], b[1]) - 1e-9 && c[1] <= Math.Max(a[1], b[1]) + 1e-9;
            double area = 0;
            int count = points.Count;
            for (int i = 0; i < count; i++)
            {
                double[] a = points[i], b = points[(i + 1) % count];
                area += a[0] * b[1] - b[0] * a[1];
                for (int j = i + 2; j < count; j++)
                {
                    if (i == 0 && j == count - 1) continue;
                    double[] c = points[j], d = points[(j + 1) % count];
                    if ((Cross(a, b, c) * Cross(a, b, d) < 0 && Cross(c, d, a) * Cross(c, d, b) < 0) ||
                        On(a, b, c) || On(a, b, d) || On(c, d, a) || On(c, d, b))
                        return false;
                }
            }
            width = points.Max(p => p[0]) - points.Min(p => p[0]);
            height = points.Max(p => p[1]) - points.Min(p => p[1]);
            return !double.IsNaN(area) && !double.IsInfinity(area) && Math.Abs(area) > 1e-9 &&
                !double.IsInfinity(width) && !double.IsInfinity(height) && width > 0 && height > 0 && PlateContourHoles.TryRead(contour, out _);
        }

        private static void ValidateStructureOptions(
            DslStructureOptionsSpec options,
            string nodeId,
            string optionsPath,
            bool allowSectionFallback,
            List<DslDiagnostic> diagnostics)
        {
            if (options == null) return;
            if (options.SpiralStepCount.HasValue && (options.SpiralStepCount.Value < 0 || options.SpiralStepCount.Value > 2000)) diagnostics.Add(new DslDiagnostic { Code="DSL-SPIRAL-001", Severity=CheckSeverity.Fail, NodeId=nodeId, Path=optionsPath+".spiralStepCount", Message="盘梯踏步参数非法" });
            if (options.SpiralTreadMode != null && options.SpiralTreadMode != "FoldedPlate" && options.SpiralTreadMode != "WeldedAngle") diagnostics.Add(new DslDiagnostic { Code="DSL-SPIRAL-001", Severity=CheckSeverity.Fail, NodeId=nodeId, Path=optionsPath+".spiralTreadMode", Message="盘梯踏步参数非法" });
            if (options.SpiralTreadDepth.HasValue && (options.SpiralTreadDepth.Value <= 0 || double.IsNaN(options.SpiralTreadDepth.Value) || double.IsInfinity(options.SpiralTreadDepth.Value))) diagnostics.Add(new DslDiagnostic { Code="DSL-SPIRAL-001", Severity=CheckSeverity.Fail, NodeId=nodeId, Path=optionsPath+".spiralTreadDepth", Message="盘梯踏步参数非法" });
            if (options.SpiralTreadThickness.HasValue && (options.SpiralTreadThickness.Value <= 0 || double.IsNaN(options.SpiralTreadThickness.Value) || double.IsInfinity(options.SpiralTreadThickness.Value))) diagnostics.Add(new DslDiagnostic { Code="DSL-SPIRAL-001", Severity=CheckSeverity.Fail, NodeId=nodeId, Path=optionsPath+".spiralTreadThickness", Message="盘梯踏步参数非法" });
            if (options.SpiralTreadLipHeight.HasValue && (options.SpiralTreadLipHeight.Value <= 0 || double.IsNaN(options.SpiralTreadLipHeight.Value) || double.IsInfinity(options.SpiralTreadLipHeight.Value))) diagnostics.Add(new DslDiagnostic { Code="DSL-SPIRAL-001", Severity=CheckSeverity.Fail, NodeId=nodeId, Path=optionsPath+".spiralTreadLipHeight", Message="盘梯踏步参数非法" });
            if (options.SpiralAngleLeg.HasValue && (options.SpiralAngleLeg.Value <= 0 || double.IsNaN(options.SpiralAngleLeg.Value) || double.IsInfinity(options.SpiralAngleLeg.Value))) diagnostics.Add(new DslDiagnostic { Code="DSL-SPIRAL-001", Severity=CheckSeverity.Fail, NodeId=nodeId, Path=optionsPath+".spiralAngleLeg", Message="盘梯踏步参数非法" });
            if (options.SpiralAngleThickness.HasValue && (options.SpiralAngleThickness.Value <= 0 || double.IsNaN(options.SpiralAngleThickness.Value) || double.IsInfinity(options.SpiralAngleThickness.Value))) diagnostics.Add(new DslDiagnostic { Code="DSL-SPIRAL-001", Severity=CheckSeverity.Fail, NodeId=nodeId, Path=optionsPath+".spiralAngleThickness", Message="盘梯踏步参数非法" });


            if (options.RackTierCount.HasValue)
            {
                int tierCount = options.RackTierCount.Value;
                if (tierCount < 0 || tierCount > 6)
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-OPT-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = nodeId ?? string.Empty,
                        Path = optionsPath + ".rackTierCount",
                        Message = $"管廊层数 rackTierCount={tierCount} 超出合法范围（0 表示自动推算，2~6 表示手动指定层数）。",
                        Suggestion = "请设置为 0（自动）或 2~6 之间的整数。"
                    });
                }
                else if (tierCount == 1)
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-OPT-001",
                        Severity = CheckSeverity.Warning,
                        NodeId = nodeId ?? string.Empty,
                        Path = optionsPath + ".rackTierCount",
                        Message = "管廊层数 rackTierCount=1 将按最小手动层数 2 处理，建议使用 0（自动）或 2~6。"
                    });
                }
            }

            if (!string.IsNullOrWhiteSpace(options.RackBraceMode) &&
                !TryParseEnumStrict(options.RackBraceMode, out RackBraceMode _))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-OPT-002",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = optionsPath + ".rackBraceMode",
                    Message = $"无效的管廊柱间支撑模式：\"{options.RackBraceMode}\"（仅支持 Both / None / EndBayOnly / OneSide）。",
                    Suggestion = "请使用 Both、None、EndBayOnly 或 OneSide。"
                });
            }

            // These three values are consumed by the CAD executor. Reject invalid
            // enum names (including integer strings) before it can default them.
            foreach (var field in new[]
            {
                new { Name = "sectionAlign", Value = options.SectionAlign,
                    Valid = string.IsNullOrWhiteSpace(options.SectionAlign) || TryParseEnumStrict(options.SectionAlign, out SectionAlignment _) },
                new { Name = "sectionOrientation", Value = options.SectionOrientation,
                    Valid = string.IsNullOrWhiteSpace(options.SectionOrientation) || TryParseEnumStrict(options.SectionOrientation, out SectionPlacementOrientation _) },
                new { Name = "planAlign", Value = options.PlanAlign,
                    Valid = string.IsNullOrWhiteSpace(options.PlanAlign) || TryParseEnumStrict(options.PlanAlign, out PlanBaselineAlignment _) }
            })
            {
                if (!field.Valid)
                    diagnostics.Add(new DslDiagnostic { Code = "DSL-ORIENT-001", Severity = CheckSeverity.Fail,
                        NodeId = nodeId ?? string.Empty, Path = optionsPath + "." + field.Name,
                        Message = "无法识别的截面方向/对齐参数：" + field.Value });
            }

            if (!string.IsNullOrWhiteSpace(options.BaseType) &&
                !TryParseEnumStrict(options.BaseType, out ColumnBaseType _))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-OPT-007",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = optionsPath + ".baseType",
                    Message = $"无效的柱脚基础形式 baseType：\"{options.BaseType}\"。",
                    Suggestion = "请使用 None / SimplePadPlate / HingedBasePlate / RigidStiffenedBase / ShoeBoxBase / ConcretePedestalBase。"
                });
            }

            if (!string.IsNullOrWhiteSpace(options.StairLayout) &&
                !TryParseEnumStrict(options.StairLayout, out StairLayoutMode _))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-OPT-008",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = optionsPath + ".stairLayout",
                    Message = $"无效的楼梯布置形式 stairLayout：\"{options.StairLayout}\"。",
                    Suggestion = "请使用 SingleFlight / DoubleFlightParallel / DoubleFlightLTurn / SingleFlightMidLanding。"
                });
            }

            if (!string.IsNullOrWhiteSpace(options.SupportRoot) &&
                !TryParseEnumStrict(options.SupportRoot, out SupportRootType _))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-OPT-009",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = optionsPath + ".supportRoot",
                    Message = $"无效的支吊架生根形式 supportRoot：\"{options.SupportRoot}\"。",
                    Suggestion = "请使用 WeldedToSteel / WallExpansionPlate / WallChemicalPlate / GroundAnchorPlate / EmbeddedPlate。"
                });
            }

            if (!string.IsNullOrWhiteSpace(options.PipeClamp) &&
                !TryParseEnumStrict(options.PipeClamp, out PipeClampType _))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-OPT-010",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = optionsPath + ".pipeClamp",
                    Message = $"无效的管卡形式 pipeClamp：\"{options.PipeClamp}\"。",
                    Suggestion = "请使用 None / UBolt / DoubleBoltClamp / GuideStop。"
                });
            }

            if (options.PipeNominalDia.HasValue)
            {
                double dn = options.PipeNominalDia.Value;
                if (double.IsNaN(dn) || double.IsInfinity(dn) || dn < 15.0 || dn > 2000.0)
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-OPT-011",
                        Severity = CheckSeverity.Fail,
                        NodeId = nodeId ?? string.Empty,
                        Path = optionsPath + ".pipeNominalDia",
                        Message = $"管道公称管径 pipeNominalDia={dn} 超出合法范围（15~2000mm）。",
                        Suggestion = "请设置为 15~2000 之间的数值，如 100 / 150 / 200。"
                    });
                }
            }

            if (options.PipeCount.HasValue)
            {
                int cnt = options.PipeCount.Value;
                if (cnt < 1 || cnt > 12)
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-OPT-012",
                        Severity = CheckSeverity.Fail,
                        NodeId = nodeId ?? string.Empty,
                        Path = optionsPath + ".pipeCount",
                        Message = $"并排管道数量 pipeCount={cnt} 超出合法范围（1~12）。",
                        Suggestion = "请设置为 1~12 之间的整数。"
                    });
                }
            }

            ValidateZoneBayChainText(options.ZoneBaysXText, nodeId, optionsPath + ".zoneBaysXText", allowSectionFallback, diagnostics);
            ValidateZoneBayChainText(options.ZoneBaysYText, nodeId, optionsPath + ".zoneBaysYText", allowSectionFallback, diagnostics);
            ValidatePositiveNumberListText(
                options.RackBaySpacingsText,
                nodeId,
                optionsPath + ".rackBaySpacingsText",
                "DSL-OPT-004",
                "管廊分段跨距 rackBaySpacingsText",
                ZoneBayChain.MaxBayCount,
                diagnostics);
            ValidatePipeSpecsText(options.PipeSpecsText, nodeId, optionsPath + ".pipeSpecsText", diagnostics);
            ValidatePositiveNumberListText(
                options.PipeSpacingsText,
                nodeId,
                optionsPath + ".pipeSpacingsText",
                "DSL-OPT-006",
                "管道逐段间距 pipeSpacingsText",
                0,
                diagnostics);

            if (!string.IsNullOrWhiteSpace(options.PlateShapeMode) &&
                !TryParseEnumStrict(options.PlateShapeMode, out SteelPlateShapeMode _))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-OPT-013",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = optionsPath + ".plateShapeMode",
                    Message = $"无效的钢板形态 plateShapeMode：\"{options.PlateShapeMode}\"。",
                    Suggestion = "请使用 Rectangle / Polygon / PathExtruded / TriangularWeir / RectangularTrough / ConicalSludgeHopper。"
                });
            }
            if (!string.IsNullOrWhiteSpace(options.PlateOrientation) &&
                !TryParseEnumStrict(options.PlateOrientation, out SteelPlateOrientation _))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-OPT-014",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = optionsPath + ".plateOrientation",
                    Message = $"无效的钢板姿态 plateOrientation：\"{options.PlateOrientation}\"。",
                    Suggestion = "请使用 Horizontal / Vertical。"
                });
            }
            if (!string.IsNullOrWhiteSpace(options.PlateSurfaceType) &&
                !TryParseEnumStrict(options.PlateSurfaceType, out SteelPlateSurfaceType _))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-OPT-015",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = optionsPath + ".plateSurfaceType",
                    Message = $"无效的钢板表面型式 plateSurfaceType：\"{options.PlateSurfaceType}\"。",
                    Suggestion = "请使用 Plain / Checkered。"
                });
            }
            if (!string.IsNullOrWhiteSpace(options.PlateContourSerialized) && !FoldedPlate90Geometry.IsFold(options.PlateContourSerialized))
            {
                bool badToken = !PlateContourHoles.TryReadOutline(options.PlateContourSerialized, out var points);
                int validPts = points.Count;
                bool pathMode=string.Equals(options.PlateShapeMode,"PathExtruded",StringComparison.OrdinalIgnoreCase);
                bool compactArc = PlateContourHoles.Outer(options.PlateContourSerialized).Contains("A:");
                bool faceSuffix=options.PlateContourSerialized.Contains("|F:");
                bool xzPath=PlateContourHoles.IsXzPath(options.PlateContourSerialized);
                if (badToken || validPts < (pathMode?2:3) || (!faceSuffix && !PlateContourHoles.TryRead(options.PlateContourSerialized,out _)) ||
                    (xzPath && !pathMode) ||
                    (compactArc && !pathMode && (!string.Equals(options.PlateShapeMode,"Polygon",StringComparison.OrdinalIgnoreCase)||options.PlateBoltEnabled==true)) ||
                    (faceSuffix && (!pathMode || options.PlateBoltEnabled==true)) ||
                    (!faceSuffix && options.PlateContourSerialized.Contains("|") &&
                    (!string.Equals(options.PlateShapeMode,"Polygon",StringComparison.OrdinalIgnoreCase)||options.PlateBoltEnabled==true)))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-OPT-016",
                        Severity = CheckSeverity.Fail,
                        NodeId = nodeId ?? string.Empty,
                        Path = optionsPath + ".plateContourSerialized",
                        Message = "异形钢板轮廓或孔位 plateContourSerialized 无效；孔须完整位于板内、不得相切或重叠，且不得与螺栓阵列共存。",
                        Suggestion = "示例：\"0,0;120,0;120,80;0,80|M:20,20,12;80,50,12,28,30\"；C/R/S/M 只能选一种后缀。"
                    });
                }
            }
            if (options.PlateBoltRows.HasValue && (options.PlateBoltRows.Value < 1 || options.PlateBoltRows.Value > 20))
            {
                diagnostics.Add(new DslDiagnostic { Code = "DSL-OPT-017", Severity = CheckSeverity.Fail, NodeId = nodeId ?? string.Empty, Path = optionsPath + ".plateBoltRows", Message = $"钢板螺栓行数 plateBoltRows={options.PlateBoltRows.Value} 超出范围（1~20）。" });
            }
            if (options.PlateBoltColumns.HasValue && (options.PlateBoltColumns.Value < 1 || options.PlateBoltColumns.Value > 20))
            {
                diagnostics.Add(new DslDiagnostic { Code = "DSL-OPT-017", Severity = CheckSeverity.Fail, NodeId = nodeId ?? string.Empty, Path = optionsPath + ".plateBoltColumns", Message = $"钢板螺栓列数 plateBoltColumns={options.PlateBoltColumns.Value} 超出范围（1~20）。" });
            }
            if (options.PlateBoltDiameter.HasValue && (options.PlateBoltDiameter.Value < 6.0 || options.PlateBoltDiameter.Value > 64.0))
            {
                diagnostics.Add(new DslDiagnostic { Code = "DSL-OPT-017", Severity = CheckSeverity.Fail, NodeId = nodeId ?? string.Empty, Path = optionsPath + ".plateBoltDiameter", Message = $"钢板螺栓直径 plateBoltDiameter={options.PlateBoltDiameter.Value} 超出范围（6~64mm）。" });
            }
            if (options.AnchorBoltCount.HasValue && (options.AnchorBoltCount.Value < 2 || options.AnchorBoltCount.Value > 16))
            {
                diagnostics.Add(new DslDiagnostic { Code = "DSL-OPT-017", Severity = CheckSeverity.Fail, NodeId = nodeId ?? string.Empty, Path = optionsPath + ".anchorBoltCount", Message = $"锚栓数量 anchorBoltCount={options.AnchorBoltCount.Value} 超出范围（2~16）。" });
            }
            if (options.AnchorBoltDia.HasValue && (options.AnchorBoltDia.Value < 12.0 || options.AnchorBoltDia.Value > 64.0))
            {
                diagnostics.Add(new DslDiagnostic { Code = "DSL-OPT-017", Severity = CheckSeverity.Fail, NodeId = nodeId ?? string.Empty, Path = optionsPath + ".anchorBoltDia", Message = $"锚栓直径 anchorBoltDia={options.AnchorBoltDia.Value} 超出范围（12~64mm）。" });
            }
            if (options.BasePlateThickness.HasValue && (options.BasePlateThickness.Value < 6.0 || options.BasePlateThickness.Value > 100.0))
            {
                diagnostics.Add(new DslDiagnostic { Code = "DSL-OPT-017", Severity = CheckSeverity.Fail, NodeId = nodeId ?? string.Empty, Path = optionsPath + ".basePlateThickness", Message = $"柱脚底板厚 basePlateThickness={options.BasePlateThickness.Value} 超出范围（6~100mm）。" });
            }
            if (options.StairWellGap.HasValue && (options.StairWellGap.Value < 0.0 || options.StairWellGap.Value > 2000.0))
            {
                diagnostics.Add(new DslDiagnostic { Code = "DSL-OPT-017", Severity = CheckSeverity.Fail, NodeId = nodeId ?? string.Empty, Path = optionsPath + ".stairWellGap", Message = $"梯井净距 stairWellGap={options.StairWellGap.Value} 超出范围（0~2000mm）。" });
            }
        }

        private static void ValidateZoneBayChainText(
            string text,
            string nodeId,
            string path,
            bool allowSectionFallback,
            List<DslDiagnostic> diagnostics)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            ZoneBayChain chain = ZoneBayChain.Parse(text);
            if (chain.ErrorCount > 0 || !chain.HasBays)
            {
                string detail = chain.Warnings.Count > 0
                    ? string.Join("；", chain.Warnings)
                    : "至少包含一个有效正数跨距段。";
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-OPT-003",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = path,
                    Message = $"逐段规格链格式无效：{detail}",
                    Suggestion = "格式为 \"跨距,柱,梁,次,撑;...\"，例如 \"6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,\"。"
                });
                return;
            }

            if (chain.Warnings.Count > 0)
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-OPT-003",
                    Severity = CheckSeverity.Warning,
                    NodeId = nodeId ?? string.Empty,
                    Path = path,
                    Message = string.Join("；", chain.Warnings)
                });
            }

            for (int b = 0; b < chain.Bays.Count; b++)
            {
                ZoneBaySpec bay = chain.Bays[b];
                ValidateSectionIfPresent(bay.ColumnSection, nodeId, $"{path}[{b}].columnSection", allowSectionFallback, diagnostics);
                ValidateSectionIfPresent(bay.BeamSection, nodeId, $"{path}[{b}].beamSection", allowSectionFallback, diagnostics);
                ValidateSectionIfPresent(bay.SecondarySection, nodeId, $"{path}[{b}].secondarySection", allowSectionFallback, diagnostics);
                ValidateSectionIfPresent(bay.BraceSection, nodeId, $"{path}[{b}].braceSection", allowSectionFallback, diagnostics);
            }
        }

        private static void ValidatePositiveNumberListText(
            string text,
            string nodeId,
            string path,
            string code,
            string fieldLabel,
            int maxCountWarning,
            List<DslDiagnostic> diagnostics)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            string[] tokens = text.Split(new[] { ',', '，', ';', '；', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return;

            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i].Trim();
                if (!double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ||
                    double.IsNaN(v) || double.IsInfinity(v) || v <= 0.0)
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = code,
                        Severity = CheckSeverity.Fail,
                        NodeId = nodeId ?? string.Empty,
                        Path = path,
                        Message = $"{fieldLabel}包含无效数值 \"{tok}\"（需为正数，逗号或分号分隔）。"
                    });
                    return;
                }
            }

            if (maxCountWarning > 0 && tokens.Length > maxCountWarning)
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = code,
                    Severity = CheckSeverity.Warning,
                    NodeId = nodeId ?? string.Empty,
                    Path = path,
                    Message = $"{fieldLabel}数量 {tokens.Length} 超过上限 {maxCountWarning}，建模时将截断多余分段。"
                });
            }
        }

        private static void ValidatePipeSpecsText(
            string text,
            string nodeId,
            string path,
            List<DslDiagnostic> diagnostics)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            string[] tokens = text.Split(new[] { ',', '，', ';', '；', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return;

            for (int i = 0; i < tokens.Length; i++)
            {
                string raw = tokens[i].Trim();
                string numPart = raw.StartsWith("DN", StringComparison.OrdinalIgnoreCase)
                    ? raw.Substring(2).Trim()
                    : raw;
                if (!double.TryParse(numPart, NumberStyles.Float, CultureInfo.InvariantCulture, out double dn) ||
                    double.IsNaN(dn) || double.IsInfinity(dn) || dn < 15.0 || dn > 2000.0)
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-OPT-005",
                        Severity = CheckSeverity.Fail,
                        NodeId = nodeId ?? string.Empty,
                        Path = path,
                        Message = $"管道逐位规格 pipeSpecsText 包含无效项 \"{raw}\"（需为 DN15~DN2000 或 15~2000 数值）。",
                        Suggestion = "示例：\"DN100,DN150,DN200\"。"
                    });
                    return;
                }
            }
        }

        internal static bool TryParseEnumStrict<TEnum>(string text, out TEnum value) where TEnum : struct
        {
            value = default(TEnum);
            if (string.IsNullOrWhiteSpace(text)) return false;
            string trimmed = text.Trim();
            // 禁止纯数字字符串绕过枚举名校验
            if (int.TryParse(trimmed, out _)) return false;
            return Enum.TryParse(trimmed, true, out value) && Enum.IsDefined(typeof(TEnum), value);
        }
    }
}
