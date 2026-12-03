namespace SteelStructureSuite.Domain.Enums
{
    /// <summary>管道支吊架生根形式（参考 HG/T 21629 G1~G3 与 25S402 常用做法）。</summary>
    public enum SupportRootType
    {
        /// <summary>钢结构焊接生根（直接焊于钢梁/钢柱，无锚板）</summary>
        WeldedToSteel = 0,
        /// <summary>混凝土锚板 + 膨胀螺栓（G2）</summary>
        WallExpansionPlate = 1,
        /// <summary>混凝土锚板 + 化学螺栓（G3）</summary>
        WallChemicalPlate = 2,
        /// <summary>地面底板 + 地脚螺栓（G1/G4~G6）</summary>
        GroundAnchorPlate = 3,
        /// <summary>预埋钢板 + 锚筋</summary>
        EmbeddedPlate = 4
    }
}
