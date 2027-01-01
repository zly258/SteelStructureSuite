using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Runtime.Serialization.Json;
using System.Xml;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// Explicit geometry-only workflow for drawing reconstruction. It never invokes
    /// load/capacity review, never changes the source policy, and does not certify
    /// geometry or engineering before the CAD solids are built and inspected.
    /// Only currently deterministic, independent stock/plate geometry is enabled.
    /// </summary>
    public static class DslGeometryGate
    {
        public const string Status = "NotEvaluated";
        public const string Mode = "geometry-only";
        public const string Notice = "GEOMETRY ONLY / ENGINEERING NOT EVALUATED";
        private static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
        private static bool Size(double? x, double min) => x.HasValue && Finite(x.Value) && x.Value >= min && x.Value <= 1000000;
        private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        private static void Fail(DslValidationReport r, string id, string path, string text)
        {
            r.Diagnostics.Add(new DslDiagnostic { Code="DSL-GEOM-001", Severity=CheckSeverity.Fail, NodeId=id ?? "", Path=path, Message=text });
        }

        public static DslValidationReport DryRun(string json, out ModelingExecutionPlan plan)
            => DryRun(json, out plan, null);

        public static DslValidationReport DryRun(string json, out ModelingExecutionPlan plan, Action<string> progress)
        {
            plan = null;
            progress?.Invoke("正在解析 DSL 文件…");
            var report = new DslValidationReport { PolicyMode=Mode, EngineeringReviewStatus=Status };
            var parse = DslDocumentParser.Parse(json);
            report.Diagnostics.AddRange(parse.Diagnostics);
            if (!parse.IsSuccess) return Finish(report);
            var raw = parse.Document;
            progress?.Invoke("正在校验 DSL 字段与策略…");
            // 与 Schema 对齐：缺省按 strict；只有真正弱化检查的子字段才拦截，并逐项指出违规子字段。
            var policy = raw.ValidationPolicy;
            if (policy != null)
            {
                if (policy.AllowSectionFallback == true)
                    Fail(report,null,"$.validationPolicy.allowSectionFallback","几何入口不接受 validationPolicy.allowSectionFallback=true（弱化了截面缺失检查）。");
                if (policy.EnforceConstructionBounds == false)
                    Fail(report,null,"$.validationPolicy.enforceConstructionBounds","几何入口不接受 validationPolicy.enforceConstructionBounds=false（弱化了构造边界检查）。");
                if (!string.IsNullOrWhiteSpace(policy.Mode) && !Eq(policy.Mode.Trim(),"strict"))
                    Fail(report,null,"$.validationPolicy.mode",$"几何入口仅接受 validationPolicy.mode=\"strict\"（当前为 \"{policy.Mode}\"）。");
                if (policy.EnforceEngineeringReview == false)
                {
                    report.Diagnostics.Add(new DslDiagnostic {
                        Code="DSL-GEOM-POLICY-NOTE", Severity=CheckSeverity.Warning,
                        Path="$.validationPolicy.enforceEngineeringReview",
                        Message="几何入口不执行工程承载力校核（GEOMETRY ONLY / ENGINEERING NOT EVALUATED），已按声明继续执行几何校验。"
                    });
                }
            }
            // 自动深化节点（非 ThroughBolt）几何入口暂不执行：仅告警跳过，继续创建其余实体。
            if (raw.Connections != null && raw.Connections.Count > 0)
            {
                var keptConnections = new List<DslConnectionSpec>();
                foreach (var c in raw.Connections)
                {
                    if (c != null && Eq(c.ConnectionType, DslThroughBolt.Type))
                        keptConnections.Add(c);
                    else if (c != null)
                        report.Diagnostics.Add(new DslDiagnostic {
                            Code = "DSL-GEOM-SKIP-NODE",
                            Severity = CheckSeverity.Warning,
                            NodeId = c.Id ?? "",
                            Path = "$.connections",
                            Message = $"自动深化节点 {c.Id}（{c.ConnectionType}）暂不在几何入口执行，已跳过并继续创建其余实体。"
                        });
                }
                raw.Connections = keptConnections;
            }
            try { CheckJsonShape(json, raw, report); }
            catch (Exception ex) { Fail(report,null,"$","几何字段校验失败："+ex.Message); }
            if (report.Diagnostics.Any(d => d.Severity == CheckSeverity.Fail)) return Finish(report);
            // 展开原生阵列/镜像（polarArray / linearArray / mirror）
            if (raw.Structures.Any(s => s?.Pattern != null))
            {
                raw.Structures = DslPatternExpander.ExpandStructures(raw.Structures, report);
                if (report.Diagnostics.Any(d => d.Severity == CheckSeverity.Fail)) return Finish(report);
            }
            var explicitProfileOps=new List<IModelingIrOp>();
            var explicitOpById = new Dictionary<string, IModelingIrOp>(StringComparer.OrdinalIgnoreCase);
            var nodeById = new Dictionary<string, DslStructureSpec>(StringComparer.OrdinalIgnoreCase);
            var explicitNodes=raw.Structures.Where(s=>s?.StructureType==DslProfileExtrusion.Type||s?.StructureType==DslProfileRevolution.Type||s?.StructureType==DslSphericalCap.Type||s?.StructureType==DslEllipsoidalHead.Type||s?.StructureType==DslSphericalJoint.Type||s?.StructureType==DslWeldedGrating.Type||s?.StructureType==DslCircularTubePath.Type||s?.StructureType==DslClippedSteelStock.Type||s?.StructureType==DslTankShell.Type||s?.StructureType==DslTankSpiralStair.Type||s?.StructureType==DslTankRoofPlatform.Type||s?.StructureType==DslSaddleSupport.Type).ToList();
            // 通用 trimToHost / hostConstraint 引用先后顺序校验
            {
                var seenAll = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int ni = 0; ni < raw.Structures.Count; ni++)
                {
                    var node = raw.Structures[ni];
                    if (node == null) continue;
                    if (node.TrimToHost != null)
                    {
                        foreach (var targetId in node.TrimToHost)
                        {
                            if (string.IsNullOrWhiteSpace(targetId) || !seenAll.Contains(targetId))
                                Fail(report, node.Id, $"$.structures[{ni}].trimToHost", $"trimToHost 引用的宿主 \"{targetId}\" 必须为排在当前节点之前的有效节点。");
                        }
                    }
                    if (node.HostConstraint != null && (string.IsNullOrWhiteSpace(node.HostConstraint.HostId) || !seenAll.Contains(node.HostConstraint.HostId)))
                    {
                        Fail(report, node.Id, $"$.structures[{ni}].hostConstraint.hostId", $"hostConstraint 引用的宿主 \"{node.HostConstraint.HostId}\" 必须为排在当前节点之前的有效节点。");
                    }
                    if (!string.IsNullOrWhiteSpace(node.Id))
                    {
                        seenAll.Add(node.Id);
                        nodeById[node.Id] = node;
                    }
                }
            }
            if(explicitNodes.Count>0)
            {
                if(report.Diagnostics.Any(d=>d.Severity==CheckSeverity.Fail))return Finish(report);
                var preceding=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var tubePaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int ni = 0; ni < raw.Structures.Count; ni++)
                {
                    var node = raw.Structures[ni];
                    if(node?.ProfileExtrusion?.TrimAgainst!=null&&node.ProfileExtrusion.TrimAgainst.Any(id=>!preceding.Contains(id)))
                        Fail(report,node.Id,$"$.structures[{ni}].profileExtrusion.trimAgainst","Explicit trim targets must be earlier independent source nodes.");
                    if(node?.ProfileExtrusion?.TrimTubeOuterEnvelopeAgainst!=null&&node.ProfileExtrusion.TrimTubeOuterEnvelopeAgainst.Any(id=>!tubePaths.Contains(id)))
                        Fail(report,node.Id,$"$.structures[{ni}].profileExtrusion.trimTubeOuterEnvelopeAgainst","An outer-envelope cutter must reference an earlier actual CircularTubePath source, never arbitrary stock.");
                    if(node?.ProfileExtrusion?.SphereFitAgainst!=null)
                    {
                        var ends=new HashSet<int>();
                        foreach(var fit in node.ProfileExtrusion.SphereFitAgainst)
                        {
                            try
                            {
                                if(!preceding.Contains(fit))throw new DslFieldException("profileExtrusion.sphereFitAgainst","Sphere fit target must be an earlier actual source.");
                                var target=raw.Structures.SingleOrDefault(v=>v!=null&&Eq(v.Id,fit));
                                if(!ends.Add(DslProfileExtrusion.ValidateSphereFit(node,target)))
                                    throw new DslFieldException("profileExtrusion.sphereFitAgainst","Only one actual sphere fit per tube end.");
                            }
                            catch(DslFieldException fex){Fail(report,node?.Id,$"$.structures[{ni}].{fex.FieldPath}",fex.Message);}
                            catch(Exception ex){Fail(report,node?.Id,$"$.structures[{ni}].profileExtrusion.sphereFitAgainst",ex.Message);}
                        }
                    }
                    if(node!=null){preceding.Add(node.Id);if(node.StructureType==DslCircularTubePath.Type)tubePaths.Add(node.Id);}
                }
                var vectorAdjustments = new List<string>();
                progress?.Invoke($"正在校验显式几何构件 0/{explicitNodes.Count}…");
                using (DslVectorMath.CaptureAdjustments(vectorAdjustments.Add))
                {
                    foreach(var node in explicitNodes)
                    {
                        int ni = raw.Structures.IndexOf(node);
                        if (progress != null && ((ni & 31) == 0 || ni == explicitNodes.Count - 1))
                            progress($"正在校验显式几何构件 {Math.Min(ni + 1, explicitNodes.Count)}/{explicitNodes.Count}：{node?.Id}");
                        try
                        {
                            var builtOp = node.StructureType==DslProfileExtrusion.Type?(IModelingIrOp)DslProfileExtrusion.Plan(node):node.StructureType==DslProfileRevolution.Type?(IModelingIrOp)DslProfileRevolution.Plan(node):node.StructureType==DslSphericalCap.Type?(IModelingIrOp)DslSphericalCap.Plan(node):node.StructureType==DslEllipsoidalHead.Type?(IModelingIrOp)DslEllipsoidalHead.Plan(node):node.StructureType==DslSphericalJoint.Type?(IModelingIrOp)DslSphericalJoint.Plan(node):node.StructureType==DslCircularTubePath.Type?(IModelingIrOp)DslCircularTubePath.Plan(node):node.StructureType==DslClippedSteelStock.Type?(IModelingIrOp)DslClippedSteelStock.Plan(node):node.StructureType==DslTankShell.Type?(IModelingIrOp)DslTankShell.Plan(node):node.StructureType==DslTankSpiralStair.Type?(IModelingIrOp)DslTankSpiralStair.Plan(node):node.StructureType==DslTankRoofPlatform.Type?(IModelingIrOp)DslTankRoofPlatform.Plan(node):node.StructureType==DslSaddleSupport.Type?(IModelingIrOp)DslSaddleSupport.Plan(node):DslWeldedGrating.Plan(node);
                            AppendTrimToHostDepends(builtOp, node.TrimToHost);
                            explicitProfileOps.Add(builtOp);
                            if (!string.IsNullOrWhiteSpace(node.Id)) explicitOpById[node.Id] = builtOp;
                        }
                        catch(DslFieldException fex) { Fail(report,node?.Id,$"$.structures[{ni}].{fex.FieldPath}",fex.Message); }
                        catch(Exception ex) { Fail(report,node?.Id,$"$.structures[{ni}]",ex.Message); }
                    }
                }
                foreach (var note in vectorAdjustments.Distinct(StringComparer.Ordinal))
                    report.Diagnostics.Add(new DslDiagnostic { Code="DSL-GEOM-VECTOR-INFO", Severity=CheckSeverity.Pass, Path="$", Message=note });
                if(report.Diagnostics.Any(d=>d.Severity==CheckSeverity.Fail))return Finish(report);
                // 执行宿主壁面侧向约束校验（inner / outer）
                foreach (var node in explicitNodes)
                {
                    if (node?.HostConstraint == null) continue;
                    int ni = raw.Structures.IndexOf(node);
                    try
                    {
                        nodeById.TryGetValue(node.HostConstraint.HostId, out var hostNode);
                        explicitOpById.TryGetValue(node.HostConstraint.HostId, out var hostOp);
                        explicitOpById.TryGetValue(node.Id, out var curOp);
                        DslHostConstraintValidator.Validate(node, hostNode, curOp, hostOp);
                    }
                    catch (DslFieldException fex) { Fail(report, node?.Id, $"$.structures[{ni}].{fex.FieldPath}", fex.Message); }
                    catch (Exception ex) { Fail(report, node?.Id, $"$.structures[{ni}].hostConstraint", ex.Message); }
                }
                if(report.Diagnostics.Any(d=>d.Severity==CheckSeverity.Fail))return Finish(report);
                // Parser has already verified globally unique IDs. Remaining members
                // still pass the ordinary geometry-only semantic/stock validation.
                raw.Structures=raw.Structures.Except(explicitNodes).ToList();
                if(raw.Structures.Count==0)
                {
                    if(raw.Connections.Count>0)
                    {Fail(report,null,"$.connections","ThroughBolt requires validated ordinary stock and flat polygon plate hosts; explicit profile geometry cannot be a host.");return Finish(report);}
                    var result=new ModelingExecutionPlan{DslVersion=raw.DslVersion,ProjectName=raw.Metadata?.ProjectName,GeometryOnlyUnreviewed=true};
                    var gridOps = CompileAxisGridOperations(raw, report);
                    if (report.Diagnostics.Any(d => d.Severity == CheckSeverity.Fail)) return Finish(report);
                    var explicitGroupOps = BuildExplicitGroupOperations(raw, explicitNodes, report);
                    if (report.Diagnostics.Any(d => d.Severity == CheckSeverity.Fail)) return Finish(report);
                    result.Operations.AddRange(gridOps);
                    result.Operations.AddRange(explicitProfileOps);
                    result.Operations.AddRange(explicitGroupOps);
                    plan=result;report.PlanId=result.PlanId;report.CanExecuteGeometry=true;
                    report.Diagnostics.Add(new DslDiagnostic{Code="DSL-GEOM-NOT-EVALUATED",Severity=CheckSeverity.Warning,
                        Path="$",Message="Explicit profile geometry only; source intersections and engineering are not evaluated by this gate."});
                    return Finish(report);
                }
            }
            var nativeUnreviewedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (raw.CustomSections != null)
            {
                for (int i = 0; i < raw.CustomSections.Count; i++)
                    DslSemanticValidator.TryValidateCustomSection(raw.CustomSections[i], null, $"$.customSections[{i}]", report.Diagnostics, out _);
            }
            for (int i=0;i<raw.Structures.Count;i++)
            {
                var s=raw.Structures[i]; if(s==null) continue;
                if (progress != null && ((i & 31) == 0 || i == raw.Structures.Count - 1))
                    progress($"正在校验构件 {i + 1}/{raw.Structures.Count}：{s.Id}");
                string path=$"$.structures[{i}]";
                bool linear=Eq(s.StructureType,"LinearSteelMember"), column=Eq(s.StructureType,"SteelColumn"), plate=Eq(s.StructureType,"SteelPlate"),spiral=Eq(s.StructureType,"SpiralStair"), circular=Eq(s.StructureType,"ArcSteelMember");
                bool isRegisteredNative = DslSemanticValidator.TryParseEnumStrict(s.StructureType, out ParametricStructureType parsedNativeType)
                    && Enum.IsDefined(typeof(ParametricStructureType), parsedNativeType);
                if (!linear && !column && !plate && !spiral && !circular)
                {
                    if (isRegisteredNative)
                    {
                        if (!string.IsNullOrWhiteSpace(s.Id)) nativeUnreviewedIds.Add(s.Id.Trim());
                        report.Diagnostics.Add(new DslDiagnostic {
                            Code = "DSL-GEOM-NATIVE-UNREVIEWED",
                            Severity = CheckSeverity.Warning,
                            NodeId = s.Id ?? "",
                            Path = path + ".structureType",
                            Message = $"原生构件类型 {s.StructureType} 进入仅几何预览/检查路径（未经工程承载力校核）。"
                        });
                    }
                    else
                    {
                        Fail(report,s.Id,path+".structureType","支持明确直杆、立柱、钢板、储罐螺旋盘梯、圆弧斜翼缘槽钢及已登记原生构件类型的几何检查。");
                        continue;
                    }
                }
                if (s.Sections?.CustomSection != null)
                    DslSemanticValidator.TryValidateCustomSection(s.Sections.CustomSection, s.Id, path + ".sections.customSection", report.Diagnostics, out _);
                if (s.DecomposeToMembers==true || (!string.IsNullOrWhiteSpace(s.Options?.BaseType) && !Eq(s.Options.BaseType,"None")))
                    Fail(report,s.Id,path+".options","禁止自动柱脚及拆分生成未提供几何。");
                var p=s.Placement;
                if (p==null || !Eq(p.Mode,"world") || p.Origin==null || p.Origin.Count!=3 ||
                    p.Origin.Any(v=>!Finite(v) || Math.Abs(v)>100000000) || !Finite(p.RotationDeg ?? 0) ||
                    Math.Abs(p.RotationDeg ?? 0)>360000)
                    Fail(report,s.Id,path+".placement","必须提供 3 个有限世界坐标与有效旋转。");
                if (!linear && !circular &&
                    ((!string.IsNullOrWhiteSpace(s.Options?.SectionOrientation) && !Eq(s.Options.SectionOrientation, "Vertical")) ||
                     (!string.IsNullOrWhiteSpace(s.Options?.SectionAlign) && !Eq(s.Options.SectionAlign, "Center")) ||
                     (!string.IsNullOrWhiteSpace(s.Options?.PlanAlign) && !Eq(s.Options.PlanAlign, "Center"))))
                    Fail(report,s.Id,path+".options","本几何入口非默认型钢方向与基线对齐仅适用于独立线性杆件。");
                var g=s.Geometry;
                if (linear && (!Size(g?.Span,50) || !Finite(s.Options?.EndPointOffsetZ ?? 0) || Math.Abs(s.Options?.EndPointOffsetZ ?? 0)>1000000))
                    Fail(report,s.Id,path+".geometry","独立杆件必须提供 50~1000000 mm 的实际水平跨度及有限高差。");
                if (column && !Size(g?.Height,1))
                    Fail(report,s.Id,path+".geometry.height","无柱脚独立竖向型钢必须提供 1~1000000 mm 的实际高度，不允许自动加长。");
                if ((linear||column) && (string.IsNullOrWhiteSpace(s.Sections?.ColumnSection) ||
                    SectionCatalogService.TryFindByName(s.Sections.ColumnSection)==null))
                {
                    string secDetail;
                    if (!string.IsNullOrWhiteSpace(s.Sections?.ColumnSection))
                        secDetail = $"sections.columnSection=\"{s.Sections.ColumnSection}\" 不在标准型钢库中，请从 catalog-sections.compact.json 选择真实截面代号。";
                    else if (!string.IsNullOrWhiteSpace(s.Sections?.BeamSection) || !string.IsNullOrWhiteSpace(s.Sections?.BraceSection))
                        secDetail = $"{s.StructureType} 的实际截面必须写入 sections.columnSection（当前仅提供 beamSection/braceSection，几何/工程入口不会读取这些键作为柱截面）；请将截面代号迁移到 sections.columnSection 后重试。";
                    else
                        secDetail = $"{s.StructureType} 必须在 sections.columnSection 提供标准型钢库中的真实截面代号，禁止默认替代。";
                    Fail(report,s.Id,path+".sections.columnSection","必须提供存在的实际截面；禁止默认替代。"+secDetail);
                }
                if ((linear||column)&&!string.IsNullOrWhiteSpace(s.Sections?.ColumnSection)&&
                    SectionCatalogService.TryFindByName(s.Sections.ColumnSection)?.HasRoundedColdFormedProfile==true&&
                    ((!string.IsNullOrWhiteSpace(s.Options?.SectionAlign)&&!Eq(s.Options.SectionAlign,"Center"))||
                     (!string.IsNullOrWhiteSpace(s.Options?.PlanAlign)&&!Eq(s.Options.PlanAlign,"Center"))))
                    Fail(report,s.Id,path+".options","显式圆角 C/Z 以真实基准居中定位；禁止使用未经验证的偏边基线。");
                if(circular)
                {
                    var sec=string.IsNullOrWhiteSpace(s.Sections?.ColumnSection)?null:SectionCatalogService.TryFindByName(s.Sections.ColumnSection);
                    bool vertical=string.IsNullOrWhiteSpace(s.Options?.SectionOrientation)||Eq(s.Options.SectionOrientation,"Vertical");
                    bool flipped=Eq(s.Options?.SectionOrientation,"Vertical180");
                    bool centered=(string.IsNullOrWhiteSpace(s.Options?.SectionAlign)||Eq(s.Options.SectionAlign,"Center"))&&
                        (string.IsNullOrWhiteSpace(s.Options?.PlanAlign)||Eq(s.Options.PlanAlign,"Center"));
                    if(sec==null||sec.Shape!=SectionShapeType.Channel||!sec.HasTaperedChannel||sec.HasParallelRolledRootFillets||!Size(g?.Span,20)||g.Span.Value<=sec.B/2||
                        !Size(g?.SubHeight,1)||g.SubHeight.Value>360||!(vertical||flipped)||!centered||
                        !Finite(s.Options?.EndPointOffsetZ??0)||(s.Options?.EndPointOffsetZ??0)!=0)
                        Fail(report,s.Id,path+".geometry","圆弧槽钢需明确有效斜翼缘截面、中心对齐、直立/反向直立、水平定半径及1~360°角。");
                    else
                    {
                        try { SteelStructureSuite.Domain.Models.TaperedChannelProfile.Create(sec).CircularVolumeMm3(
                            g.Span.Value,g.SubHeight.Value,sec.B,vertical?1:-1); }
                        catch(Exception ex) { Fail(report,s.Id,path+".sections.columnSection",ex.Message); }
                    }
                }
                if(spiral)
                {
                    if(!Size(g?.Span,2)||!Size(g?.Length,1)||!Size(g?.Height,1)||
                        !Finite(g?.SubHeight??0)||(g?.SubHeight??0)<18||(g?.SubHeight??0)>36000||
                        !((g?.Span??0)/2-(g?.Length??0)>=1)||
                        string.IsNullOrWhiteSpace(s.Sections?.ColumnSection)||SectionCatalogService.TryFindByName(s.Sections.ColumnSection)==null||
                        string.IsNullOrWhiteSpace(s.Sections?.BeamSection)||SectionCatalogService.TryFindByName(s.Sections.BeamSection)==null)
                        Fail(report,s.Id,path+".geometry","盘梯必须明确外径、净宽、实际高度、旋转角、斜梁截面和扶手截面，不自动替代。");
                }
                if (plate)
                {
                    bool polygon=Eq(s.Options?.PlateShapeMode,"Polygon");
                    bool pathPlate=Eq(s.Options?.PlateShapeMode,"PathExtruded");
                    if (!polygon && !pathPlate && !Eq(s.Options?.PlateShapeMode,"Rectangle"))
                        Fail(report,s.Id,path+".options.plateShapeMode","必须明确 Rectangle、Polygon 或有效 PathExtruded；不自动替代其他轮廓。");
                    if (!Eq(s.Options?.PlateOrientation,"Horizontal") && !Eq(s.Options?.PlateOrientation,"Vertical"))
                        Fail(report,s.Id,path+".options.plateOrientation","必须明确钢板水平或竖直方向。");
                    if (!Size(g?.PlateThicknessMm,2) || (!polygon && !pathPlate && (!Size(g?.Span,10) || !Size(Eq(s.Options?.PlateOrientation,"Vertical")?g?.Height:g?.Length,10))))
                        Fail(report,s.Id,path+".geometry","必须给出实际板厚及矩形平面尺寸。");
                    bool fold90=SteelStructureSuite.Domain.Models.FoldedPlate90Geometry.IsFold(s.Options?.PlateContourSerialized);
                    if(fold90&&(!pathPlate||!Eq(s.Options?.PlateOrientation,"Vertical")||!Eq(s.Options?.PlanAlign,"Center")||
                        !Eq(s.Options?.PlateSurfaceType,"Plain")||!SteelStructureSuite.Domain.Models.FoldedPlate90Geometry.TryParse(s.Options.PlateContourSerialized,g?.PlateThicknessMm??0,g?.Height??0,out _)))
                        Fail(report,s.Id,path+".options","B90 明确单折板契约无效；禁止普通板回退。");
                    if(pathPlate && !fold90 && (!Eq(s.Options?.PlateOrientation,"Vertical") ||
                        (!string.IsNullOrWhiteSpace(s.Options?.PlanAlign)&&!Eq(s.Options.PlanAlign,"Center")) ||
                        !Size(g?.Height,10) || !Size(g?.PlateThicknessMm,2) ||
                        !SteelStructureSuite.Domain.Models.PlateContourHoles.TryPathFootprint(s.Options.PlateContourSerialized,g.PlateThicknessMm.Value,out _) ||
                        !SteelStructureSuite.Domain.Models.PlateContourHoles.TryReadFaceHoles(s.Options.PlateContourSerialized,g.PlateThicknessMm.Value,g.Height.Value,out _)))
                        Fail(report,s.Id,path+".options","明确弯板须为有效中心路径和实际板厚、高度、合法面孔。");
                    if (s.Options?.PlateBoltEnabled==true || (!string.IsNullOrWhiteSpace(s.Options?.PlateSurfaceType) && !Eq(s.Options.PlateSurfaceType,"Plain")))
                        Fail(report,s.Id,path+".options","本入口不将自动螺栓或花纹简化表示为实际加工几何。");
                }
                // Geometry-only may store an unspecified source material, never an invented grade.
                if (string.IsNullOrWhiteSpace(s.Material)) s.Material="UNSPECIFIED";
            }
            if (report.Diagnostics.Any(d=>d.Severity==CheckSeverity.Fail)) return Finish(report);
            var explicitBolts=raw.Connections;
            var boltOps=new List<CreateThroughBoltOp>();
            foreach(var bolt in explicitBolts)
            {
                try
                {
                    var op=DslThroughBolt.Plan(bolt,raw.Structures);
                    if(boltOps.Any(old=>string.Equals(old.DependsOn[0],op.DependsOn[0],StringComparison.OrdinalIgnoreCase)&&
                        old.Center.Zip(op.Center,(a,b)=>(a-b)*(a-b)).Sum()<=1e-10))
                        throw new ArgumentException("同一实际母材孔不得重复安装螺栓。");
                    boltOps.Add(op);
                }
                catch(Exception ex) { Fail(report,bolt?.Id,"$.connections",ex.Message); }
            }
            if(report.Diagnostics.Any(d=>d.Severity==CheckSeverity.Fail))return Finish(report);
            raw.Connections=new List<DslConnectionSpec>();
            progress?.Invoke("正在执行语义校验与执行计划编译…");
            var semantic=DslSemanticValidator.ValidateAndHydrate(raw);
            report.Diagnostics.AddRange(semantic.Diagnostics);
            if (!semantic.IsValid) return Finish(report);
            var compiled=DslIrCompiler.Compile(semantic);
            var compiledStructures = compiled.Operations.OfType<CreateStructureOp>().ToList();
            bool onlySupportedOps = compiled.Operations.All(x => x is CreateStructureOp || x is CreateAxisGridOp || x is GenerateGridMembersOp || x is AssignAssemblyGroupOp);
            if (compiledStructures.Count != raw.Structures.Count || !onlySupportedOps ||
                compiledStructures.Any(st => st.DecomposeToMembers ||
                    (st.IsZoneAssembly && !nativeUnreviewedIds.Contains(st.SourceNodeId ?? string.Empty))))
            { Fail(report,null,"$","几何执行计划包含未获支持的操作。"); return Finish(report); }
            // 编组必须在上游全部实体（含显式几何与螺栓）创建后执行。
            var trailingGroupOps = compiled.Operations.OfType<AssignAssemblyGroupOp>().ToList();
            if (trailingGroupOps.Count > 0)
                compiled.Operations.RemoveAll(x => x is AssignAssemblyGroupOp);
            // Geometry-only connection operations never enter load/capacity calculation.
            compiled.Operations.AddRange(explicitProfileOps);
            compiled.Operations.AddRange(boltOps);
            compiled.Operations.AddRange(trailingGroupOps);
            foreach(var st in compiled.Operations.OfType<CreateStructureOp>()) st.EngineeringInput=null;
            compiled.GeometryOnlyUnreviewed=true;
            plan=compiled;
            report.PlanId=plan.PlanId;
            report.CanExecuteGeometry=true;
            report.Diagnostics.Add(new DslDiagnostic { Code="DSL-GEOM-NOT-EVALUATED", Severity=CheckSeverity.Warning,
                Path="$", Message="几何语义通过；尚未构造并检查 CAD 实体。结构承载力、荷载、规范及施工验收均未评估。" });
            return Finish(report);
        }

        /// <summary>编译轴网与轴网联动建模指令：复用现有语义校验与 IR 编译器，与 SS_DSL_APPLY 行为一致。</summary>
        private static List<IModelingIrOp> CompileAxisGridOperations(DslDocument raw, DslValidationReport report)
        {
            var ops = new List<IModelingIrOp>();
            if (raw == null) return ops;
            bool hasGrids = raw.AxisGrids != null && raw.AxisGrids.Count > 0;
            bool hasGridModelings = raw.GridModelings != null && raw.GridModelings.Count > 0;
            if (!hasGrids && !hasGridModelings) return ops;

            var light = new DslDocument
            {
                DslVersion = raw.DslVersion,
                MinSuiteVersion = raw.MinSuiteVersion,
                Metadata = raw.Metadata,
                ValidationPolicy = raw.ValidationPolicy,
                AxisGrids = raw.AxisGrids ?? new List<DslAxisGridSpec>(),
                GridModelings = raw.GridModelings ?? new List<DslGridModelingSpec>(),
                Structures = new List<DslStructureSpec>(),
                Connections = new List<DslConnectionSpec>(),
                AssemblyGroups = new List<DslAssemblyGroupSpec>()
            };
            var semantic = DslSemanticValidator.ValidateAndHydrate(light);
            report.Diagnostics.AddRange(semantic.Diagnostics);
            if (!semantic.IsValid) return ops;
            var compiled = DslIrCompiler.Compile(semantic);
            foreach (var op in compiled.Operations)
            {
                if (op is CreateAxisGridOp || op is GenerateGridMembersOp)
                    ops.Add(op);
            }
            return ops;
        }

        /// <summary>为仅含显式几何的文档生成编组指令（成员须均为显式几何节点）。</summary>
        private static List<IModelingIrOp> BuildExplicitGroupOperations(DslDocument raw, List<DslStructureSpec> explicitNodes, DslValidationReport report)
        {
            var ops = new List<IModelingIrOp>();
            if (raw?.AssemblyGroups == null || raw.AssemblyGroups.Count == 0) return ops;
            var explicitIds = new HashSet<string>(
                (explicitNodes ?? new List<DslStructureSpec>())
                    .Where(n => n != null && !string.IsNullOrWhiteSpace(n.Id))
                    .Select(n => n.Id.Trim()),
                StringComparer.OrdinalIgnoreCase);
            int seq = 0;
            for (int i = 0; i < raw.AssemblyGroups.Count; i++)
            {
                var grp = raw.AssemblyGroups[i];
                if (grp == null || string.IsNullOrWhiteSpace(grp.GroupName) || grp.MemberRefs == null || grp.MemberRefs.Count == 0)
                    continue;
                var members = grp.MemberRefs.Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m.Trim()).ToList();
                var missing = members.Where(m => !explicitIds.Contains(m)).ToList();
                if (missing.Count > 0)
                {
                    Fail(report, grp.GroupName, $"$.assemblyGroups[{i}].memberRefs",
                        $"编组 {grp.GroupName} 引用了非显式几何节点：{string.Join(", ", missing)}。");
                    continue;
                }
                ops.Add(new AssignAssemblyGroupOp
                {
                    OpId = $"OP-GRP-{(++seq):D3}",
                    SourceNodeId = grp.GroupName.Trim(),
                    DependsOn = new List<string>(members),
                    GroupName = grp.GroupName.Trim(),
                    MemberNodeIds = members
                });
            }
            return ops;
        }

        private static void AppendTrimToHostDepends(IModelingIrOp op, List<string> trimToHost)
        {
            if (op == null || trimToHost == null || trimToHost.Count == 0) return;
            List<string> list = null;
            if (op is CreateProfileRevolutionOp r) list = r.DependsOnList;
            else if (op is CreateSphericalCapOp c) list = c.DependsOnList;
            else if (op is CreateEllipsoidalHeadOp h) list = h.DependsOnList;
            else if (op is CreateTankShellOp ts) list = ts.DependsOnList;
            else if (op is CreateTankSpiralStairOp ss) list = ss.DependsOnList;
            else if (op is CreateTankRoofPlatformOp rp) list = rp.DependsOnList;
            else if (op is CreateSaddleSupportOp sd) list = sd.DependsOnList;
            else if (op is CreateSphericalJointOp j) list = j.DependsOnList;
            else if (op is CreateWeldedGratingOp g) list = g.DependsOnList;
            else if (op is CreateProfileExtrusionOp e)
            {
                if (e.DependsOn is List<string> el) list = el;
                else { list = e.DependsOn?.ToList() ?? new List<string>(); e.DependsOn = list; }
            }
            else if (op is CreateCircularTubePathOp t)
            {
                if (t.DependsOn is List<string> tl) list = tl;
                else { list = t.DependsOn?.ToList() ?? new List<string>(); t.DependsOn = list; }
            }
            else if (op is CreateClippedSteelStockOp cs)
            {
                if (cs.DependsOn is List<string> csl) list = csl;
                else { list = cs.DependsOn?.ToList() ?? new List<string>(); cs.DependsOn = list; }
            }
            if (list == null) return;
            foreach (var id in trimToHost)
            {
                if (!string.IsNullOrWhiteSpace(id) && !list.Contains(id, StringComparer.OrdinalIgnoreCase))
                    list.Add(id);
            }
        }

        private static DslValidationReport Finish(DslValidationReport r)
        {
            r.FailCount=r.Diagnostics.Count(d=>d.Severity==CheckSeverity.Fail);
            r.WarningCount=r.Diagnostics.Count(d=>d.Severity==CheckSeverity.Warning);
            r.CanExecute=false; // never mistaken for the strict engineering gate
            if(r.FailCount>0) r.CanExecuteGeometry=false;
            return r;
        }

        // Zero third-party dependencies, identical net48/net8 JSON-key checks.
        // Metadata is provenance, not geometry; all actual geometry keys are explicit.
        private static IEnumerable<XmlElement> Children(XmlElement e) =>
            e==null?Enumerable.Empty<XmlElement>():e.ChildNodes.OfType<XmlElement>();
        private static string Name(XmlElement e) => e.HasAttribute("item")?e.GetAttribute("item"):e.LocalName;
        private static XmlElement Find(XmlElement e,string key)=>Children(e).FirstOrDefault(x=>Name(x)==key);
        private static void Keys(XmlElement e, string allowed, string path, DslValidationReport r)
        {
            var names=new HashSet<string>(StringComparer.Ordinal);
            var legal=new HashSet<string>(allowed.Split(' '),StringComparer.Ordinal);
            foreach(var child in Children(e))
            {
                string n=Name(child);
                if(!names.Add(n) || !legal.Contains(n))
                    Fail(r,null,path+"."+n,"未知、重复或本几何模式不支持的字段。");
            }
        }
        private static void CheckJsonShape(string json,DslDocument raw,DslValidationReport r)
        {
            var bytes=Encoding.UTF8.GetBytes(json);
            if(bytes.Length>20000000)throw new ArgumentException("几何文件超过 20 MB");
            using(var reader=JsonReaderWriterFactory.CreateJsonReader(bytes,new XmlDictionaryReaderQuotas { MaxDepth=64, MaxArrayLength=1000000, MaxStringContentLength=20000000, MaxBytesPerRead=4096, MaxNameTableCharCount=1000000 }))
            {
                var xml=new XmlDocument { XmlResolver=null };
                xml.Load(reader);var root=xml.DocumentElement;
                Keys(root,"$schema dslVersion minSuiteVersion metadata validationPolicy axisGrids gridModelings structures connections assemblyGroups customSections","$",r);
                Keys(Find(root,"validationPolicy"),"mode enforceConstructionBounds enforceEngineeringReview allowSectionFallback","$.validationPolicy",r);
                var conn=Children(Find(root,"connections")).ToList();
                if(conn.Count!=raw.Connections.Count)throw new ArgumentException("connections 数量不一致");
                for(int i=0;i<conn.Count;i++)
                {
                    var e=conn[i];string p="$.connections["+i+"]";
                    Keys(e,"id connectionType placement members detailing",p,r);
                    Keys(Find(e,"placement"),"mode origin rotationDeg",p+".placement",r);
                    Keys(Find(e,"members"),"mainRef secondaryRef",p+".members",r);
                    Keys(Find(e,"detailing"),"boltDesignation boltLengthMm washerBoreMm nutAcrossFlatsMm",p+".detailing",r);
                }
                var items=Children(Find(root,"structures")).ToList();
                if(items.Count!=raw.Structures.Count)throw new ArgumentException("structures 数量不一致");
                for(int i=0;i<items.Count;i++)
                {
                    var e=items[i];var s=raw.Structures[i];string path=$"$.structures[{i}]";
                    if(s==null)continue;
                    if(s.StructureType==DslEllipsoidalHead.Type)
                    {
                        Keys(e,"id tag structureType placement material ellipsoidalHead trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var head=Find(e,"ellipsoidalHead");
                        Keys(head,"outerDiameterMm riseMm wallThicknessMm straightFlangeMm axis role sourceId",path+".ellipsoidalHead",r);
                        foreach(var k in new[]{"outerDiameterMm","riseMm","wallThicknessMm","axis","role"})
                            if(Find(head,k)==null)Fail(r,s.Id,path+".ellipsoidalHead."+k,"Explicit ellipsoidal head required field.");
                        continue;
                    }
                    if(s.StructureType==DslTankShell.Type)
                    {
                        Keys(e,"id tag structureType placement material tankShell trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var ts=Find(e,"tankShell");
                        Keys(ts,"diameterMm diameterReference totalHeightMm courseThicknessesMm courseHeightsMm role sourceId",path+".tankShell",r);
                        foreach(var k in new[]{"diameterMm","courseThicknessesMm","role"})
                            if(Find(ts,k)==null)Fail(r,s.Id,path+".tankShell."+k,"Explicit tankShell required field.");
                        continue;
                    }
                    if(s.StructureType==DslTankSpiralStair.Type)
                    {
                        Keys(e,"id tag structureType placement material tankSpiralStair trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var ss=Find(e,"tankSpiralStair");
                        Keys(ss,"tankDiameterMm totalHeightMm startAngleDeg clockwise slopeDeg stairWidthMm innerClearanceMm stepRiseMm treadThicknessMm stringerHeightMm stringerThicknessMm handrailHeightMm railDiameterMm postSpacingMm bracketSpacingMm bracketThicknessMm bracketDepthMm role sourceId",path+".tankSpiralStair",r);
                        foreach(var k in new[]{"tankDiameterMm","totalHeightMm","role"})
                            if(Find(ss,k)==null)Fail(r,s.Id,path+".tankSpiralStair."+k,"Explicit tankSpiralStair required field.");
                        continue;
                    }
                    if(s.StructureType==DslTankRoofPlatform.Type)
                    {
                        Keys(e,"id tag structureType placement material tankRoofPlatform trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var rp=Find(e,"tankRoofPlatform");
                        Keys(rp,"tankDiameterMm elevationMm innerRadiusMm outerRadiusMm startAngleDeg sweepAngleDeg deckThicknessMm radialBeamHeightMm radialBeamWidthMm radialBeamCount ringBeamHeightMm ringBeamWidthMm supportHeightMm supportSizeMm handrailHeightMm postSpacingMm railDiameterMm role sourceId",path+".tankRoofPlatform",r);
                        foreach(var k in new[]{"tankDiameterMm","innerRadiusMm","outerRadiusMm","sweepAngleDeg","role"})
                            if(Find(rp,k)==null)Fail(r,s.Id,path+".tankRoofPlatform."+k,"Explicit tankRoofPlatform required field.");
                        continue;
                    }
                    if(s.StructureType==DslSaddleSupport.Type)
                    {
                        Keys(e,"id tag structureType placement material saddleSupport trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var sd=Find(e,"saddleSupport");
                        Keys(sd,"vesselOuterDiameterMm wrapAngleDeg centerHeightMm saddleWidthMm webThicknessMm wearPlateThicknessMm basePlateLengthMm basePlateWidthMm basePlateThicknessMm ribCount ribThicknessMm anchorBoltDiameterMm anchorBoltCount anchorBoltSpacingYmm anchorBoltEdgeDistanceMm standardModel role sourceId",path+".saddleSupport",r);
                        bool hasStandardModel = Find(sd,"standardModel") is System.Xml.XmlElement smNode && !string.IsNullOrWhiteSpace(smNode.InnerText);
                        foreach(var k in new[]{"vesselOuterDiameterMm","centerHeightMm","saddleWidthMm"})
                            if(!hasStandardModel && Find(sd,k)==null)Fail(r,s.Id,path+".saddleSupport."+k,"Explicit saddleSupport required field.");
                        if(Find(sd,"role")==null)Fail(r,s.Id,path+".saddleSupport.role","Explicit saddleSupport required field.");
                        continue;
                    }
                    if(s.StructureType==DslSphericalCap.Type)
                    {
                        Keys(e,"id tag structureType placement material sphericalCap trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var cap=Find(e,"sphericalCap");
                        Keys(cap,"baseDiameterMm riseMm wallThicknessMm axis role",path+".sphericalCap",r);
                        foreach(var k in new[]{"baseDiameterMm","riseMm","wallThicknessMm","axis","role"})
                            if(Find(cap,k)==null)Fail(r,s.Id,path+".sphericalCap."+k,"Explicit spherical cap required field.");
                        continue;
                    }
                    if(s.StructureType==DslSphericalJoint.Type)
                    {
                        Keys(e,"id tag structureType placement material sphericalJoint trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var sj=Find(e,"sphericalJoint");
                        Keys(sj,"outerDiameterMm wallThicknessMm boreDiameterMm boreAxis role sourceId",path+".sphericalJoint",r);
                        foreach(var k in new[]{"outerDiameterMm","wallThicknessMm","boreDiameterMm","boreAxis","role"})
                            if(Find(sj,k)==null)Fail(r,s.Id,path+".sphericalJoint."+k,"Explicit spherical joint required field.");
                        continue;
                    }
                    if(s.StructureType==DslClippedSteelStock.Type)
                    {
                        Keys(e,"id tag structureType placement material clippedSteelStock trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var cs=Find(e,"clippedSteelStock");
                        Keys(cs,"section spanMm deltaZMm sectionRollDeg memberMachining clipPlanes role",path+".clippedSteelStock",r);
                        foreach(var plane in Children(Find(cs,"clipPlanes")))Keys(plane,"point normal",path+".clippedSteelStock.clipPlanes",r);
                        foreach(var k in new[]{"section","spanMm","deltaZMm","sectionRollDeg","memberMachining","clipPlanes","role"})
                            if(Find(cs,k)==null)Fail(r,s.Id,path+".clippedSteelStock."+k,"Explicit ClippedSteelStock field is required.");
                        continue;
                    }
                    if(s.StructureType==DslCircularTubePath.Type)
                    {
                        Keys(e,"id tag structureType placement material circularTubePath trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var tp=Find(e,"circularTubePath");
                        Keys(tp,"axisX axisY points cornerRadiiMm helixRadiusMm helixRiseMm helixSweepDeg outerDiameterMm wallThicknessMm startCapMm endCapMm role",path+".circularTubePath",r);
                        bool helix=Find(tp,"helixRadiusMm")!=null||Find(tp,"helixRiseMm")!=null||Find(tp,"helixSweepDeg")!=null;
                        if(helix&&(Find(tp,"points")!=null||Find(tp,"cornerRadiiMm")!=null))
                            Fail(r,s.Id,path+".circularTubePath","Helix cannot mix planar points and corner radii.");
                        var required=new[]{"axisX","axisY","outerDiameterMm","wallThicknessMm","startCapMm","endCapMm","role"}.Concat(
                            helix?new[]{"helixRadiusMm","helixRiseMm","helixSweepDeg"}:new[]{"points","cornerRadiiMm"});
                        foreach(var k in required)
                            if(Find(tp,k)==null)Fail(r,s.Id,path+".circularTubePath."+k,"Explicit CircularTubePath field is required.");
                        continue;
                    }
                    if(s.StructureType==DslWeldedGrating.Type)
                    {
                        Keys(e,"id tag structureType placement material weldedGratingPanel trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        Keys(Find(e,"weldedGratingPanel"),"role lengthMm widthMm bearingDepthMm bearingThicknessMm bearingPitchMm crossbarShape crossbarDiameterMm crossbarDepthMm crossbarThicknessMm crossbarPitchMm bandThicknessMm noseProjectionMm noseThicknessMm bearingCount crossbarCount",path+".weldedGratingPanel",r);
                        continue;
                    }
                    if(s.StructureType==DslProfileRevolution.Type)
                    {
                        Keys(e,"id tag structureType placement material profileRevolution trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var spec=Find(e,"profileRevolution");
                        Keys(spec,"profile circularTube curveSegments allowAxisTouch helixRiseMm axis radialDirection radiusMm sweepDeg role sourceId",path+".profileRevolution",r);
                        Keys(Find(spec,"circularTube"),"outerDiameterMm wallThicknessMm",path+".profileRevolution.circularTube",r);
                        foreach(var seg in Children(Find(spec,"curveSegments")))
                            Keys(seg,"type start end mid center semiAxisR semiAxisZ startAngleDeg endAngleDeg points",path+".profileRevolution.curveSegments",r);
                        continue;
                    }
                    if(s.StructureType==DslProfileExtrusion.Type)
                    {
                        Keys(e,"id tag structureType placement material profileExtrusion trimToHost hostConstraint pattern",path,r);
                        Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                        Keys(Find(e,"hostConstraint"),"hostId side clearanceMm",path+".hostConstraint",r);
                        Keys(Find(e,"pattern"),"type axisOrigin axis count totalAngleDeg stepAngleDeg direction spacingMm planePoint planeNormal keepSource",path+".pattern",r);
                        var pe=Find(e,"profileExtrusion");
                        Keys(pe,"profile profileBulges holes trimAgainst trimTubeOuterEnvelopeAgainst sphereFitAgainst clipPlanes transverseBores axisX axisY direction lengthMm role sourceId",path+".profileExtrusion",r);
                        foreach(var plane in Children(Find(pe,"clipPlanes")))Keys(plane,"point normal",path+".profileExtrusion.clipPlanes",r);
                        foreach(var bore in Children(Find(pe,"transverseBores")))Keys(bore,"center axis diameterMm depthMm expectedRemovedVolumeMm3",path+".profileExtrusion.transverseBores",r);

                        continue;
                    }
                    Keys(e,"id tag structureType placement geometry sections material decomposeToMembers options engineering",path,r);
                    Keys(Find(e,"placement"),"mode origin rotationDeg",path+".placement",r);
                    bool nativeOther = !Eq(s.StructureType,"LinearSteelMember") && !Eq(s.StructureType,"SteelColumn") &&
                        !Eq(s.StructureType,"SteelPlate") && !Eq(s.StructureType,"SpiralStair") && !Eq(s.StructureType,"ArcSteelMember") &&
                        DslSemanticValidator.TryParseEnumStrict(s.StructureType, out ParametricStructureType nativeEnum) &&
                        Enum.IsDefined(typeof(ParametricStructureType), nativeEnum);
                    string geomAllowed = Eq(s.StructureType,"SteelPlate") ? "span length height plateThicknessMm"
                        : Eq(s.StructureType,"SteelColumn") ? "height"
                        : Eq(s.StructureType,"SpiralStair") ? "span length height subHeight"
                        : Eq(s.StructureType,"ArcSteelMember") ? "span subHeight"
                        : nativeOther ? "span length height subHeight plateThicknessMm bayCount"
                        : "span";
                    Keys(Find(e,"geometry"),geomAllowed,path+".geometry",r);
                    Keys(Find(e,"sections"),"columnSection beamSection braceSection customSection",path+".sections",r);
                    string o="baseType sectionAlign sectionOrientation planAlign";
                    o+=Eq(s.StructureType,"SteelPlate")?" plateShapeMode plateOrientation plateContourSerialized plateSurfaceType plateBoltEnabled":
                        Eq(s.StructureType,"SpiralStair")?" spiralStepCount spiralTreadMode spiralTreadDepth spiralTreadThickness spiralTreadLipHeight spiralAngleLeg spiralAngleThickness":
                        Eq(s.StructureType,"ArcSteelMember")?" endPointOffsetZ":
                        " startCutYawDeg startCutPitchDeg endCutYawDeg endCutPitchDeg sectionRollDeg memberMachining memberTaperEndDiameterMm";
                    if(Eq(s.StructureType,"LinearSteelMember"))o+=" endPointOffsetZ";
                    Keys(Find(e,"options"),o,path+".options",r);
                }
            }
        }
    }
}
