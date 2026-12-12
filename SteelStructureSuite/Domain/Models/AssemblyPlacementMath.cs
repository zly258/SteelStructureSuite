namespace SteelStructureSuite.Domain.Models
{
    /// <summary>
    /// 组合体放置标高锁定纯数值计算辅助类（不依赖 AutoCAD 程序集，便于单元测试）。
    /// </summary>
    public static class AssemblyPlacementMath
    {
        /// <summary>
        /// 计算标高锁定状态下的实际放置坐标：
        /// 当 <paramref name="pinned"/> 为 true 时仅更新 XY 平面位置，Z 保持 <paramref name="elevationZ"/>；
        /// 否则原样返回拾取点坐标。
        /// </summary>
        public static void ResolveCoordinatesAfterElevation(
            double pickedX,
            double pickedY,
            double pickedZ,
            double elevationZ,
            bool pinned,
            out double outX,
            out double outY,
            out double outZ)
        {
            outX = pickedX;
            outY = pickedY;
            outZ = pinned ? elevationZ : pickedZ;
        }
    }
}
