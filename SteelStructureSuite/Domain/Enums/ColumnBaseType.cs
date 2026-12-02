namespace SteelStructureSuite.Domain.Enums
{
    /// <summary>单根型钢底部基础/柱脚形式。</summary>
    public enum ColumnBaseType
    {
        None = 0,                 // 无基础/垫板
        SimplePadPlate = 1,       // 简易矩形钢垫板
        HingedBasePlate = 2,      // 铰接柱脚(底板 + 地脚螺栓)
        RigidStiffenedBase = 3,   // 刚接加劲柱脚(底板 + 四面加劲肋 + 地脚螺栓)
        ShoeBoxBase = 4,          // 靴座式柱脚(底板 + 两侧靴板 + 顶压板 + 锚栓)
        ConcretePedestalBase = 5  // 钢柱脚 + 混凝土独立基础短柱墩
    }
}
