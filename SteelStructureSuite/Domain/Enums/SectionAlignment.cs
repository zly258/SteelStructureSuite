namespace SteelStructureSuite.Domain.Enums
{
    /// <summary>截面相对目标标高的对齐基准。</summary>
    public enum SectionAlignment
    {
        Center = 0, // 截面轴线与目标标高等高
        Top = 1,    // 截面顶面与目标标高等高(梁顶齐平 TOS)
        Bottom = 2  // 截面底面与目标标高等高(梁底齐平 BOS)
    }
}
