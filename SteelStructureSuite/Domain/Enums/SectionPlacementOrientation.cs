namespace SteelStructureSuite.Domain.Enums
{
    /// <summary>型钢绕自身纵轴的放置姿态（侧立 / 平放及 180° 翻转）。</summary>
    public enum SectionPlacementOrientation
    {
        /// <summary>侧立 0°（默认，腹板竖直，截面高度 H 朝 +Z）。</summary>
        Vertical = 0,
        /// <summary>平放 90°（截面顺轴旋转 90°，槽钢开口朝下 ⊓）。</summary>
        Flat90 = 1,
        /// <summary>侧立翻转 180°（腹板竖直，开口反向）。</summary>
        Vertical180 = 2,
        /// <summary>平放翻转 270°（截面旋转 270°，槽钢开口朝上 ⊔）。</summary>
        Flat270 = 3
    }
}
