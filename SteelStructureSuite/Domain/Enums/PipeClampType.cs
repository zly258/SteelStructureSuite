namespace SteelStructureSuite.Domain.Enums
{
    /// <summary>管道支吊架配套管卡/管部附件形式。</summary>
    public enum PipeClampType
    {
        /// <summary>无管卡（仅型钢支架本体）</summary>
        None = 0,
        /// <summary>U 型管卡（U-Bolt + 螺母）</summary>
        UBolt = 1,
        /// <summary>双螺栓管夹 / 抱箍</summary>
        DoubleBoltClamp = 2,
        /// <summary>导向限位块（两侧角钢/扁钢限位）</summary>
        GuideStop = 3
    }
}
