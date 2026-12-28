namespace SteelStructureSuite.Domain.Models
{
    public class MemberPartBillItem
    {
        public string ParentTag { get; set; }
        public int PartNo { get; set; }
        public string PartRole { get; set; }
        public string SectionName { get; set; }
        public string ShapeTypeName { get; set; }
        public string Material { get; set; }
        /// <summary>Fabrication identity; stock procurement weight and length remain gross.</summary>
        public string FabricationKey { get; set; }
        public string MachiningInstructions { get; set; }
        public int Count { get; set; }
        public double SingleLengthMm { get; set; }
        public double UnitWeightKgPerM { get; set; }
        public double TotalWeightKg { get; set; }
        public double TotalSurfaceAreaM2 { get; set; }
        /// <summary>混凝土体积(m³)；钢材行为 0。</summary>
        public double TotalVolumeM3 { get; set; }
    }
}
