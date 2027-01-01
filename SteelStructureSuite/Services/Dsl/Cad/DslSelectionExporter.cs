using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Dsl.Cad
{
    /// <summary>从 CAD 选区反向导出 DSL 文档的统计结果。</summary>
    public sealed class DslSelectionExportResult
    {
        public DslDocument Document { get; set; } = new DslDocument();
        public string Json { get; set; } = string.Empty;
        public int ExportedAxisGridCount { get; set; }
        public int ExportedStructureCount { get; set; }
        public int ExportedConnectionCount { get; set; }
        public int SkippedEntityCount { get; set; }
    }

    /// <summary>
    /// SteelStructureDSL Phase 3 CAD 反向导出器：
    /// 仅读取既有实体 XData（AxisGridStorage / SteelDataStorage / ConnectionDataStorage），
    /// 绝不修改任何图元或既有存储格式，将选中的既有工程模型导出为标准 DSL v1.0 JSON。
    /// </summary>
    public static class DslSelectionExporter
    {
        public static DslSelectionExportResult ExportEntities(
            Database db,
            IEnumerable<ObjectId> selectedIds,
            string projectName = "CAD 选区反向导出")
        {
            if (db == null) throw new ArgumentNullException(nameof(db));

            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Metadata = new DslMetadata
                {
                    ProjectName = string.IsNullOrWhiteSpace(projectName) ? "CAD 选区反向导出" : projectName.Trim(),
                    Designer = "SS_DSL_EXPORT_SELECTION",
                    Units = new DslUnitsSpec()
                },
                ValidationPolicy = new DslValidationPolicy
                {
                    Mode = "strict"
                }
            };

            var res = new DslSelectionExportResult { Document = doc };
            if (selectedIds == null)
            {
                res.Json = DslJsonCodec.SerializeDocument(doc);
                return res;
            }

            var seenGridIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenConnectionGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenStructureIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var handleToNodeId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var pendingConnections = new List<Tuple<string, StoredConnectionRecord>>();
            var bolts=new Dictionary<string,List<ThroughBoltStored>>();

            int structureSeq = 1;
            int connectionSeq = 1;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in selectedIds)
                {
                    if (id.IsNull || id.IsErased || !id.IsValid) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    if (ent == null)
                    {
                        res.SkippedEntityCount++;
                        continue;
                    }

                    if(DslThroughBoltCad.TryRead(tr,ent,out var bolt))
                    {
                        if(!bolts.TryGetValue(bolt.Key,out var list))bolts[bolt.Key]=list=new List<ThroughBoltStored>();
                        list.Add(bolt);continue;
                    }
                    // 1. 尝试读取轴网放置参数（AxisGridStorage）
                    if (AxisGridStorage.TryReadPlacedParams(tr, ent, out AxisGridParams gridParams, out string gridId) &&
                        gridParams != null)
                    {
                        string key = string.IsNullOrWhiteSpace(gridId) ? $"GRID-EXP-{seenGridIds.Count + 1:D2}" : gridId.Trim();
                        if (seenGridIds.Add(key))
                        {
                            DslAxisGridSpec gridSpec = DslRoundTripVerifier.FromAxisGridParams(key, gridParams);
                            if (gridSpec != null)
                            {
                                doc.AxisGrids.Add(gridSpec);
                                res.ExportedAxisGridCount++;
                            }
                        }
                        continue;
                    }

                    // 2. 尝试读取深化节点存储记录（ConnectionDataStorage）
                    if (ConnectionDataStorage.TryReadConnectionData(tr, ent, out StoredConnectionRecord connRec) &&
                        connRec != null && connRec.Input != null)
                    {
                        string grpKey = !string.IsNullOrWhiteSpace(connRec.GroupName)
                            ? connRec.GroupName.Trim()
                            : ent.Handle.ToString().ToUpperInvariant();
                        if (seenConnectionGroups.Add(grpKey))
                        {
                            string nodeId = !string.IsNullOrWhiteSpace(connRec.Input.ConnectionId)
                                ? connRec.Input.ConnectionId.Trim()
                                : $"CN-EXP-{connectionSeq:D2}";
                            connectionSeq++;
                            pendingConnections.Add(Tuple.Create(nodeId, connRec));
                        }
                        continue;
                    }

                    // 3. 尝试读取显式几何原语（12 类 Dsl*Cad XRecord）
                    if (TryReadExplicitStructure(tr, ent, out DslStructureSpec explicitSpec) && explicitSpec != null)
                    {
                        string nodeId = AllocateStructureNodeId(explicitSpec.Id, explicitSpec.Tag, seenStructureIds, ref structureSeq);
                        explicitSpec.Id = nodeId;

                        string handleHex = ent.Handle.ToString().ToUpperInvariant();
                        handleToNodeId[handleHex] = nodeId;

                        doc.Metadata.Description = DslGeometryGate.Notice + "; selection contains geometry-only source entities; review actual loads separately.";
                        doc.Structures.Add(explicitSpec);
                        res.ExportedStructureCount++;
                        continue;
                    }

                    // 4. 尝试读取参数化钢结构构件（SteelDataStorage）
                    if (SteelDataStorage.TryReadParams(ent, out SteelStructureParams sp) && sp != null)
                    {
                        string nodeId = AllocateStructureNodeId(null, sp.Tag, seenStructureIds, ref structureSeq);

                        string handleHex = ent.Handle.ToString().ToUpperInvariant();
                        handleToNodeId[handleHex] = nodeId;

                        if (sp.GeometryOnlyUnreviewed)
                            doc.Metadata.Description = DslGeometryGate.Notice + "; selection contains geometry-only source entities; review actual loads separately.";
                        doc.Structures.Add(MapSteelParamsToDslStructure(nodeId, sp));
                        res.ExportedStructureCount++;
                        continue;
                    }

                    res.SkippedEntityCount++;
                }

                tr.Commit();
            }

            // 将连接节点的 MainHandle / SecondaryHandle 反查为同批导出的 dslNodeId（如有）
            for (int i = 0; i < pendingConnections.Count; i++)
            {
                string nodeId = pendingConnections[i].Item1;
                StoredConnectionRecord rec = pendingConnections[i].Item2;

                string mainRef = null;
                if (!string.IsNullOrWhiteSpace(rec.MainHandle))
                    handleToNodeId.TryGetValue(rec.MainHandle.Trim().ToUpperInvariant(), out mainRef);

                string secRef = null;
                if (!string.IsNullOrWhiteSpace(rec.SecondaryHandle))
                    handleToNodeId.TryGetValue(rec.SecondaryHandle.Trim().ToUpperInvariant(), out secRef);

                DslConnectionSpec connSpec = DslRoundTripVerifier.FromConnectionInput(
                    nodeId,
                    rec.Input,
                    rec.Origin.X,
                    rec.Origin.Y,
                    rec.Origin.Z,
                    new[] { rec.MainAxis.X, rec.MainAxis.Y, rec.MainAxis.Z },
                    new[] { rec.SecondaryAxis.X, rec.SecondaryAxis.Y, rec.SecondaryAxis.Z },
                    mainRef,
                    secRef);

                if (connSpec != null)
                {
                    doc.Connections.Add(connSpec);
                    res.ExportedConnectionCount++;
                }
            }

            foreach(var pair in bolts)
            {
                var b=pair.Value[0];
                if(pair.Value.Count!=5||!handleToNodeId.TryGetValue(b.MainHandle.ToUpperInvariant(),out var main)||
                   !handleToNodeId.TryGetValue(b.SecondaryHandle.ToUpperInvariant(),out var sec))
                    throw new InvalidOperationException("ThroughBolt 导出必须选择全部5件螺栓实体及两实体母材。");
                b.Spec.Id="TB-EXP-"+(++connectionSeq);
                b.Spec.Members.MainRef=main;b.Spec.Members.SecondaryRef=sec;
                doc.Connections.Add(b.Spec);res.ExportedConnectionCount++;
            }
            if(bolts.Count>0)
            {
                // Geometry-only contract: export only supported explicit shape fields.
                // Existing generic selection export includes unrelated default knobs.
                foreach(var s in doc.Structures)
                {
                    var o=s.Options;var g=s.Geometry;
                    if(s.StructureType=="SteelPlate")
                    {
                        s.Geometry=new DslStructureGeometrySpec{Span=g.Span,Height=g.Height,Length=g.Length,PlateThicknessMm=g.PlateThicknessMm};
                        s.Options=new DslStructureOptionsSpec{PlateShapeMode=o.PlateShapeMode,PlateOrientation=o.PlateOrientation,PlateSurfaceType=o.PlateSurfaceType,
                            PlateContourSerialized=o.PlateContourSerialized,PlateBoltEnabled=o.PlateBoltEnabled,PlanAlign=o.PlanAlign};
                    }
                    else if(s.StructureType=="LinearSteelMember"||s.StructureType=="SteelColumn")
                    {
                        bool col=s.StructureType=="SteelColumn";
                        s.Geometry=new DslStructureGeometrySpec{Span=col?null:g.Span,Height=col?g.Height:null};
                        s.Options=new DslStructureOptionsSpec{BaseType=o.BaseType,SectionAlign=o.SectionAlign,SectionOrientation=o.SectionOrientation,PlanAlign=o.PlanAlign,
                            SectionRollDeg=o.SectionRollDeg,MemberMachining=o.MemberMachining,MemberTaperEndDiameterMm=o.MemberTaperEndDiameterMm,
                            EndPointOffsetZ=col?null:o.EndPointOffsetZ,StartCutYawDeg=o.StartCutYawDeg,StartCutPitchDeg=o.StartCutPitchDeg,EndCutYawDeg=o.EndCutYawDeg,EndCutPitchDeg=o.EndCutPitchDeg};
                    }
                    else throw new InvalidOperationException("ThroughBolt 回读仅支持已明确验证的单杆和钢板。");
                }
                doc.Metadata.Tags=new List<string>{"geometry-reference"};
            }
            res.Json = DslJsonCodec.SerializeDocument(doc);
            if(bolts.Count>0)
            {
                if(!DslGeometryGate.DryRun(res.Json,out var plan).CanExecuteGeometry)
                    throw new InvalidOperationException("ThroughBolt 回读与当前母材参数不一致。");
                foreach(var records in bolts.Values)
                    DslThroughBoltCad.VerifyReadBack(db,plan.Operations.OfType<CreateThroughBoltOp>().Single(op=>op.SourceNodeId==records[0].Spec.Id),records);
            }
            return res;
        }

        private static string AllocateStructureNodeId(
            string preferredId,
            string tag,
            HashSet<string> seenStructureIds,
            ref int structureSeq)
        {
            if (!string.IsNullOrWhiteSpace(preferredId))
            {
                string trimmed = preferredId.Trim();
                if (seenStructureIds.Add(trimmed))
                    return trimmed;
            }

            while (true)
            {
                string candidate = !string.IsNullOrWhiteSpace(tag)
                    ? $"{tag.Trim()}-{structureSeq:D2}"
                    : $"ST-EXP-{structureSeq:D2}";
                structureSeq++;
                if (seenStructureIds.Add(candidate))
                    return candidate;
            }
        }

        private static bool TryReadExplicitStructure(Transaction tr, Entity ent, out DslStructureSpec spec)
        {
            if (DslProfileExtrusionCad.TryRead(tr, ent, out spec)) return true;
            if (DslProfileRevolutionCad.TryRead(tr, ent, out spec)) return true;
            if (DslSphericalJointCad.TryRead(tr, ent, out spec)) return true;
            if (DslSphericalCapCad.TryRead(tr, ent, out spec)) return true;
            if (DslEllipsoidalHeadCad.TryRead(tr, ent, out spec)) return true;
            if (DslWeldedGratingCad.TryRead(tr, ent, out spec)) return true;
            if (DslCircularTubePathCad.TryRead(tr, ent, out spec)) return true;
            if (DslClippedSteelStockCad.TryRead(tr, ent, out spec)) return true;
            if (DslTankShellCad.TryRead(tr, ent, out spec)) return true;
            if (DslTankSpiralStairCad.TryRead(tr, ent, out spec)) return true;
            if (DslTankRoofPlatformCad.TryRead(tr, ent, out spec)) return true;
            if (DslSaddleSupportCad.TryRead(tr, ent, out spec)) return true;
            spec = null;
            return false;
        }

        private static DslStructureSpec MapSteelParamsToDslStructure(string nodeId, SteelStructureParams sp)
        {
            double rotationDeg = sp.RotationRad * 180.0 / Math.PI;
            if(FoldedPlate90Geometry.IsFold(sp.PlateContourSerialized))
            {
                if(!FoldedPlate90Geometry.TryParse(sp.PlateContourSerialized,sp.PlateThickness,sp.Height,out _))throw new InvalidOperationException("B90 导出参数无效。");
                return new DslStructureSpec{Id=nodeId,Tag=string.IsNullOrWhiteSpace(sp.Tag)?nodeId:sp.Tag,
                    StructureType=sp.StructureType.ToString(),Material=sp.Material,
                    Placement=new DslPlacementSpec{Mode="world",Origin=new List<double>{sp.Origin.X,sp.Origin.Y,sp.Origin.Z},RotationDeg=rotationDeg},
                    Geometry=new DslStructureGeometrySpec{Height=sp.Height,PlateThicknessMm=sp.PlateThickness},
                    Options=new DslStructureOptionsSpec{PlateShapeMode=sp.PlateShapeMode.ToString(),PlateOrientation=sp.PlateOrientation.ToString(),
                        PlateSurfaceType=sp.PlateSurfaceType.ToString(),PlanAlign=sp.PlanAlign.ToString(),SectionAlign=sp.SectionAlign.ToString(),
                        SectionOrientation=sp.SectionOrientation.ToString(),PlateContourSerialized=sp.PlateContourSerialized,PlateBoltEnabled=sp.PlateBoltEnabled}};
            }
            return new DslStructureSpec
            {
                Id = nodeId,
                Tag = string.IsNullOrWhiteSpace(sp.Tag) ? nodeId : sp.Tag,
                StructureType = sp.StructureType.ToString(),
                Placement = new DslPlacementSpec
                {
                    Mode = "world",
                    Origin = new List<double> { sp.Origin.X, sp.Origin.Y, sp.Origin.Z },
                    RotationDeg = rotationDeg
                },
                Geometry = new DslStructureGeometrySpec
                {
                    Span = sp.Span,
                    Length = sp.Length,
                    Height = sp.Height,
                    SubHeight = sp.SubHeight,
                    BayCount = sp.BayCount,
                    PlateThicknessMm = sp.StructureType == ParametricStructureType.SteelPlate ? (double?)sp.PlateThickness : null
                },
                Sections = new DslStructureSectionsSpec
                {
                    ColumnSection = sp.ColumnSection,
                    BeamSection = sp.BeamSection,
                    BraceSection = sp.BraceSection
                },
                Material = sp.Material,
                Options = DslRoundTripVerifier.BuildStructureOptions(
                    sp.SectionAlign.ToString(),
                    sp.SectionOrientation.ToString(),
                    sp.PlanAlign.ToString(),
                    sp.ZoneBaysXText,
                    sp.ZoneBaysYText,
                    sp.RackTierCount,
                    sp.RackBaySpacingsText,
                    sp.RackBraceMode,
                    sp.PipeSpecsText,
                    sp.PipeSpacingsText,
                    sp.BaseType != ColumnBaseType.None ? sp.BaseType.ToString() : null,
                    sp.StairLayout != StairLayoutMode.SingleFlight ? sp.StairLayout.ToString() : null,
                    (sp.IsPipeSupport || sp.SupportRoot != SupportRootType.WallExpansionPlate) ? sp.SupportRoot.ToString() : null,
                    (sp.IsPipeSupport || sp.PipeClamp != PipeClampType.UBolt) ? sp.PipeClamp.ToString() : null,
                    (sp.IsPipeSupport || Math.Abs(sp.PipeNominalDia - 100.0) > 1e-6) ? (double?)sp.PipeNominalDia : null,
                    (sp.IsPipeSupport || sp.PipeCount != 1) ? (int?)sp.PipeCount : null,
                    Math.Abs(sp.EndPointOffsetZ) > 1e-6 ? (double?)sp.EndPointOffsetZ : null,
                    sp.SupportInverted ? (bool?)true : null,
                    sp.SkipStartPost ? (bool?)true : null,
                    sp.StairTurnLeft ? (bool?)true : null,
                    sp.StairWellGap > 1e-6 ? (double?)sp.StairWellGap : null,
                    sp.StructureType == ParametricStructureType.SteelPlate ? sp.PlateShapeMode.ToString() : null,
                    sp.StructureType == ParametricStructureType.SteelPlate ? sp.PlateOrientation.ToString() : null,
                    sp.StructureType == ParametricStructureType.SteelPlate ? sp.PlateSurfaceType.ToString() : null,
                    sp.StructureType == ParametricStructureType.SteelPlate ? sp.PlateContourSerialized : null,
                    sp.PlateBoltEnabled ? (bool?)true : null,
                    sp.PlateBoltEnabled ? (int?)sp.PlateBoltRows : null,
                    sp.PlateBoltEnabled ? (int?)sp.PlateBoltColumns : null,
                    sp.PlateBoltEnabled ? (double?)sp.PlateBoltDiameter : null,
                    sp.PlateBoltEnabled ? (double?)sp.PlateBoltLength : null,
                    sp.PlateBoltEnabled ? sp.PlateBoltDesignation : null,
                    sp.PlateBoltEnabled ? sp.PlateBoltGrade : null,
                    sp.PlateBoltEnabled ? (double?)sp.PlateBoltEdgeMargin : null,
                    sp.BaseType != ColumnBaseType.None ? (double?)sp.BasePlateThickness : null,
                    sp.BaseType != ColumnBaseType.None ? (double?)sp.BasePlateMargin : null,
                    sp.BaseType != ColumnBaseType.None ? (double?)sp.BaseStiffenerHeight : null,
                    sp.BaseType != ColumnBaseType.None ? (double?)sp.AnchorBoltDia : null,
                    sp.BaseType != ColumnBaseType.None ? (int?)sp.AnchorBoltCount : null,
                    sp.BaseType == ColumnBaseType.ConcretePedestalBase ? (double?)sp.PedestalWidth : null,
                    sp.BaseType == ColumnBaseType.ConcretePedestalBase ? (double?)sp.PedestalLength : null,
                    sp.BaseType == ColumnBaseType.ConcretePedestalBase ? (double?)sp.PedestalDepth : null,
                    sp.PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper ? (double?)sp.PlateBottomWidth : null,
                    sp.PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper ? (double?)sp.PlateBottomLength : null,
                    sp.PlateShapeMode == SteelPlateShapeMode.TriangularWeir ? (double?)sp.PlateWeirNotchWidth : null,
                    sp.PlateShapeMode == SteelPlateShapeMode.TriangularWeir ? (double?)sp.PlateWeirNotchDepth : null,
                    sp.PlateShapeMode == SteelPlateShapeMode.TriangularWeir ? (int?)sp.PlateWeirNotchCount : null,
                    Math.Abs(sp.StartCutYawDeg) > 1e-9 ? (double?)sp.StartCutYawDeg : null,
                    Math.Abs(sp.StartCutPitchDeg) > 1e-9 ? (double?)sp.StartCutPitchDeg : null,
                    Math.Abs(sp.EndCutYawDeg) > 1e-9 ? (double?)sp.EndCutYawDeg : null,
                    Math.Abs(sp.EndCutPitchDeg) > 1e-9 ? (double?)sp.EndCutPitchDeg : null,
                    sp.SectionRollDeg,
                    sp.MemberMachining,
                    sp.StructureType == ParametricStructureType.SpiralStair ? (int?)sp.SpiralStepCount : null,
                    sp.StructureType == ParametricStructureType.SpiralStair ? sp.SpiralTreadMode : null,
                    sp.StructureType == ParametricStructureType.SpiralStair ? (double?)sp.SpiralTreadDepth : null,
                    sp.StructureType == ParametricStructureType.SpiralStair ? (double?)sp.SpiralTreadThickness : null,
                    sp.StructureType == ParametricStructureType.SpiralStair ? (double?)sp.SpiralTreadLipHeight : null,
                    sp.StructureType == ParametricStructureType.SpiralStair ? (double?)sp.SpiralAngleLeg : null,
                    sp.StructureType == ParametricStructureType.SpiralStair ? (double?)sp.SpiralAngleThickness : null, sp.MemberTaperEndDiameterMm)
            };
        }
    }
}
