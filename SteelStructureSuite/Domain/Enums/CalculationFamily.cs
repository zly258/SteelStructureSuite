namespace SteelStructureSuite.Domain.Enums
{
    /// <summary>
    /// 119 类参数化钢结构构件的 9 大工程计算族分类。
    /// 每个 <see cref="ParametricStructureType"/> 唯一归属于一个计算族。
    /// </summary>
    public enum CalculationFamily
    {
        /// <summary>门架 / 桁架 / 框架</summary>
        Frame = 0,

        /// <summary>平台 / 梯道 / 栏杆</summary>
        PlatformStair = 1,

        /// <summary>单根型钢与参数化钢板</summary>
        MemberPlate = 2,

        /// <summary>化工容器与石化装置构件</summary>
        Chemical = 3,

        /// <summary>电力变电 / 新能源 / 冶金厂房构件</summary>
        PowerMetallurgy = 4,

        /// <summary>区域成套组合构件</summary>
        Zone = 5,

        /// <summary>特种工业与空间网格结构</summary>
        Special = 6,

        /// <summary>工业管道支吊架</summary>
        PipeSupport = 7,

        /// <summary>钢桥工程（钢箱梁桥 / 系杆拱桥 / 钢桁梁桥）</summary>
        SteelBridge = 8
    }
}
