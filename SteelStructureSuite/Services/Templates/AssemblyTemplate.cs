using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Templates
{
    /// <summary>
    /// 自由组合体模板中的单个成员快照（相对组合体基点的局部坐标与参数）。
    /// </summary>
    [DataContract]
    public sealed class AssemblyTemplateMember
    {
        [DataMember(Order = 1)] public ParametricStructureType StructureType { get; set; }
        [DataMember(Order = 2)] public double RelX { get; set; }
        [DataMember(Order = 3)] public double RelY { get; set; }
        [DataMember(Order = 4)] public double RelZ { get; set; }
        [DataMember(Order = 5)] public double RotationRad { get; set; }
        [DataMember(Order = 6)] public double Span { get; set; }
        [DataMember(Order = 7)] public double Length { get; set; }
        [DataMember(Order = 8)] public double Height { get; set; }
        [DataMember(Order = 9)] public double SubHeight { get; set; }
        [DataMember(Order = 10)] public double EndPointOffsetZ { get; set; }
        [DataMember(Order = 11)] public int BayCount { get; set; } = 2;
        [DataMember(Order = 12)] public string ColumnSection { get; set; }
        [DataMember(Order = 13)] public string BeamSection { get; set; }
        [DataMember(Order = 14)] public string BraceSection { get; set; }
        [DataMember(Order = 15)] public string Material { get; set; } = "Q355B";
        [DataMember(Order = 16)] public SectionAlignment SectionAlign { get; set; }
        [DataMember(Order = 17)] public ColumnBaseType BaseType { get; set; }
        [DataMember(Order = 18)] public double BasePlateThickness { get; set; } = 20.0;
        [DataMember(Order = 19)] public double BasePlateMargin { get; set; } = 120.0;
        [DataMember(Order = 20)] public double BaseStiffenerHeight { get; set; } = 180.0;
        [DataMember(Order = 21)] public double AnchorBoltDia { get; set; } = 24.0;
        [DataMember(Order = 22)] public int AnchorBoltCount { get; set; } = 4;
        [DataMember(Order = 23)] public double PedestalWidth { get; set; } = 600.0;
        [DataMember(Order = 24)] public double PedestalLength { get; set; } = 600.0;
        [DataMember(Order = 25)] public double PedestalDepth { get; set; } = 600.0;
        [DataMember(Order = 26)] public double TopRadius { get; set; }
        [DataMember(Order = 27)] public bool HelixCounterClockwise { get; set; } = true;
        [DataMember(Order = 28)] public SupportRootType SupportRoot { get; set; } = SupportRootType.WallExpansionPlate;
        [DataMember(Order = 29)] public bool SupportInverted { get; set; }
        [DataMember(Order = 30)] public PipeClampType PipeClamp { get; set; } = PipeClampType.UBolt;
        [DataMember(Order = 31)] public double PipeNominalDia { get; set; } = 100.0;
        [DataMember(Order = 32)] public int PipeCount { get; set; } = 1;
        [DataMember(Order = 33)] public double PipeSpacing { get; set; }

        public static AssemblyTemplateMember FromParams(SteelStructureParams p, Point3d baseOrigin)
        {
            return new AssemblyTemplateMember
            {
                StructureType = p.StructureType,
                RelX = Math.Round(p.Origin.X - baseOrigin.X, 3),
                RelY = Math.Round(p.Origin.Y - baseOrigin.Y, 3),
                RelZ = Math.Round(p.Origin.Z - baseOrigin.Z, 3),
                RotationRad = p.RotationRad,
                Span = p.Span,
                Length = p.Length,
                Height = p.Height,
                SubHeight = p.SubHeight,
                EndPointOffsetZ = p.EndPointOffsetZ,
                BayCount = p.BayCount,
                ColumnSection = p.ColumnSection,
                BeamSection = p.BeamSection,
                BraceSection = p.BraceSection,
                Material = p.Material,
                SectionAlign = p.SectionAlign,
                BaseType = p.BaseType,
                BasePlateThickness = p.BasePlateThickness,
                BasePlateMargin = p.BasePlateMargin,
                BaseStiffenerHeight = p.BaseStiffenerHeight,
                AnchorBoltDia = p.AnchorBoltDia,
                AnchorBoltCount = p.AnchorBoltCount,
                PedestalWidth = p.PedestalWidth,
                PedestalLength = p.PedestalLength,
                PedestalDepth = p.PedestalDepth,
                TopRadius = p.TopRadius,
                HelixCounterClockwise = p.HelixCounterClockwise,
                SupportRoot = p.SupportRoot,
                SupportInverted = p.SupportInverted,
                PipeClamp = p.PipeClamp,
                PipeNominalDia = p.PipeNominalDia,
                PipeCount = p.PipeCount,
                PipeSpacing = p.PipeSpacing
            };
        }

        public SteelStructureParams ToParams(Point3d targetOrigin, double groupRotationRad)
        {
            double cos = Math.Cos(groupRotationRad);
            double sin = Math.Sin(groupRotationRad);
            double rx = RelX * cos - RelY * sin;
            double ry = RelX * sin + RelY * cos;

            return new SteelStructureParams
            {
                StructureType = StructureType,
                Origin = new Point3d(targetOrigin.X + rx, targetOrigin.Y + ry, targetOrigin.Z + RelZ),
                RotationRad = RotationRad + groupRotationRad,
                Span = Span,
                Length = Length,
                Height = Height,
                SubHeight = SubHeight,
                EndPointOffsetZ = EndPointOffsetZ,
                BayCount = BayCount,
                ColumnSection = ColumnSection ?? "HW200x200x8x12",
                BeamSection = BeamSection ?? "HW200x200x8x12",
                BraceSection = BraceSection ?? "L100x100x8",
                Material = Material ?? "Q355B",
                SectionAlign = SectionAlign,
                BaseType = BaseType,
                BasePlateThickness = BasePlateThickness,
                BasePlateMargin = BasePlateMargin,
                BaseStiffenerHeight = BaseStiffenerHeight,
                AnchorBoltDia = AnchorBoltDia,
                AnchorBoltCount = AnchorBoltCount,
                PedestalWidth = PedestalWidth,
                PedestalLength = PedestalLength,
                PedestalDepth = PedestalDepth,
                TopRadius = TopRadius,
                HelixCounterClockwise = HelixCounterClockwise,
                SupportRoot = SupportRoot,
                SupportInverted = SupportInverted,
                PipeClamp = PipeClamp,
                PipeNominalDia = PipeNominalDia,
                PipeCount = PipeCount,
                PipeSpacing = PipeSpacing
            };
        }
    }

    /// <summary>
    /// 自由组合体模板：保存由多个立柱、横杆、斜撑等组成的组合体，支持跨图纸一键动态放置。
    /// </summary>
    [DataContract]
    public sealed class AssemblyTemplate
    {
        [DataMember(Order = 1)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
        [DataMember(Order = 2)] public string Name { get; set; } = string.Empty;
        [DataMember(Order = 3)] public string Note { get; set; } = string.Empty;
        [DataMember(Order = 4)] public DateTime CreatedAt { get; set; } = DateTime.Now;
        [DataMember(Order = 5)] public DateTime UpdatedAt { get; set; } = DateTime.Now;
        [DataMember(Order = 6)] public double ApproxSpan { get; set; }
        [DataMember(Order = 7)] public double ApproxHeight { get; set; }
        [DataMember(Order = 8)] public string MainSectionSummary { get; set; } = string.Empty;
        [DataMember(Order = 9)] public List<AssemblyTemplateMember> Members { get; set; } = new List<AssemblyTemplateMember>();

        public static AssemblyTemplate CreateFromStructures(string name, string note, IList<SteelStructureParams> structures)
        {
            var valid = (structures ?? Array.Empty<SteelStructureParams>()).Where(s => s != null).ToList();
            if (valid.Count == 0) return null;

            // 以整体最小 X / 最小 Y / 最小 Z 作为组合体插入基点（左下角底中心基准）
            double minX = valid.Min(s => s.Origin.X);
            double minY = valid.Min(s => s.Origin.Y);
            double minZ = valid.Min(s => s.Origin.Z);
            Point3d baseOrigin = new Point3d(minX, minY, minZ);

            double maxX = valid.Max(s => s.Origin.X + (s.StructureType == ParametricStructureType.LinearSteelMember ? Math.Max(0, s.Span * Math.Cos(s.RotationRad)) : 0));
            double maxZ = valid.Max(s => s.Origin.Z + (s.StructureType == ParametricStructureType.SteelColumn ? s.Height : Math.Max(0, s.EndPointOffsetZ)));

            var secs = valid
                .Select(s => s.ColumnSection)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var tpl = new AssemblyTemplate
            {
                Name = (name ?? "组合体模板").Trim(),
                Note = (note ?? string.Empty).Trim(),
                ApproxSpan = Math.Round(Math.Max(0.0, maxX - minX), 0),
                ApproxHeight = Math.Round(Math.Max(0.0, maxZ - minZ), 0),
                MainSectionSummary = secs.Count <= 2 ? string.Join(" / ", secs) : string.Join(" / ", secs.Take(2)) + " 等"
            };

            foreach (SteelStructureParams s in valid)
            {
                tpl.Members.Add(AssemblyTemplateMember.FromParams(s, baseOrigin));
            }
            return tpl;
        }
    }
}
