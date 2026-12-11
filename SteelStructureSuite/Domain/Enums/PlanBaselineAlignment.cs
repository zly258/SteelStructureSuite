namespace SteelStructureSuite.Domain.Enums
{
    /// <summary>单根型钢在平面内相对绘制基线的横向对齐方式（与标高方向 SectionAlignment 相互独立）。</summary>
    public enum PlanBaselineAlignment
    {
        /// <summary>中心对齐（默认，截面中心沿绘制基线）。</summary>
        Center = 0,
        /// <summary>左侧对齐（绘制基线贴合构件左侧边缘，构件主体位于基线右侧）。</summary>
        Left = 1,
        /// <summary>右侧对齐（绘制基线贴合构件右侧边缘，构件主体位于基线左侧）。</summary>
        Right = 2
    }
}
