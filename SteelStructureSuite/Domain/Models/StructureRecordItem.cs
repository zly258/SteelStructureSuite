using Autodesk.AutoCAD.DatabaseServices;

namespace SteelStructureSuite.Domain.Models
{
    public class StructureRecordItem
    {
        public ObjectId EntityId { get; set; }
        public SteelStructureParams Params { get; set; }

        public bool IsConnection { get; set; }
        public string ConnectionGroupName { get; set; } = string.Empty;
        public string CustomTag { get; set; }
        public string CustomTypeName { get; set; }
        public string CustomSizeSummary { get; set; }
        public string CustomMainSection { get; set; }
        public string CustomMaterial { get; set; }
        public string CustomPositionStr { get; set; }
        public string CustomGroupDisplay { get; set; }

        public string Tag => CustomTag ?? Params?.Tag ?? string.Empty;
        public string TypeName => CustomTypeName ?? Params?.StructureTypeDisplayName ?? string.Empty;
        public string SizeSummary => CustomSizeSummary ?? (Params != null ? $"{Params.Span:0}×{Params.Length:0}×{Params.Height:0}" : string.Empty);
        public string MainSection => CustomMainSection ?? Params?.PrimarySectionDisplayName ?? string.Empty;
        public string Material => CustomMaterial ?? Params?.Material ?? string.Empty;
        public double WeightKg { get; set; }
        public string PositionStr => CustomPositionStr ?? (Params != null ? $"({Params.Origin.X:0}, {Params.Origin.Y:0}, {Params.Origin.Z:0})" : string.Empty);
        public string AssemblyGroupId => Params?.AssemblyGroupId ?? string.Empty;
        public string AssemblyGroupName => Params?.AssemblyGroupName ?? string.Empty;
        public string AssemblyGroupDisplay => CustomGroupDisplay ?? (string.IsNullOrWhiteSpace(AssemblyGroupName) ? "-" : AssemblyGroupName);
    }
}
