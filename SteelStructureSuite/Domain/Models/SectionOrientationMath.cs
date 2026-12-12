using System;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>
    /// 三维构件截面局部坐标系与朝向纯数学辅助类（零 AutoCAD 依赖，兼容 net48 / net8.0-windows，供主工程调用与单元测试验证）。
    /// 坐标系约定：
    /// - 局部 Z 轴：沿杆件轴线 p0 -> p1；
    /// - 局部 Y 轴：截面高度（强轴 / upVector 在垂直于杆件轴线平面上的投影方向，满足 dot(yAxis, up) >= 0）；
    /// - 局部 X 轴：截面宽度方向，与 (yAxis, zAxis) 构成标准右手正交单位坐标系（xAxis × yAxis = zAxis）。
    /// </summary>
    public static class SectionOrientationMath
    {
        private const double ZeroLengthEpsilon = 1e-12;
        private const double CollinearDotThreshold = 0.999;

        /// <summary>
        /// 基于杆件方向向量与显式参考高度方向 <c>upVector</c> 构建连续、稳定的右手正交单位局部坐标系。
        /// 当 <c>upVector</c> 与杆件轴线不共线（|dot(up, z)| &lt; 0.999）时，将 <c>upVector</c> 投影到垂直于 Z 轴的平面作为 Y 轴，
        /// 保证 dot(yAxis, upVector) &gt; 0；仅当二者几乎共线或参考向量退化时，按连续稳定的备用参考轴回退，避免 90° 翻转与 NaN。
        /// </summary>
        public static void BuildOrientedAxes(
            double dx,
            double dy,
            double dz,
            double upX,
            double upY,
            double upZ,
            out double xX,
            out double xY,
            out double xZ,
            out double yX,
            out double yY,
            out double yZ,
            out double zX,
            out double zY,
            out double zZ)
        {
            if (!TryNormalize(dx, dy, dz, out zX, out zY, out zZ))
            {
                xX = 1.0; xY = 0.0; xZ = 0.0;
                yX = 0.0; yY = 1.0; yZ = 0.0;
                zX = 0.0; zY = 0.0; zZ = 1.0;
                return;
            }

            bool hasValidUp = TryNormalize(upX, upY, upZ, out double uX, out double uY, out double uZ);
            if (!hasValidUp)
            {
                uX = 0.0;
                uY = 0.0;
                uZ = 1.0;
            }

            double refX = uX;
            double refY = uY;
            double refZ = uZ;

            double dotUpZ = refX * zX + refY * zY + refZ * zZ;
            if (Math.Abs(dotUpZ) >= CollinearDotThreshold)
            {
                // 连续稳定回退：
                // - 非竖直杆件（|z.Z| < 0.9）回退至世界 +Z 轴；
                // - 竖直或近竖直杆件（|z.Z| >= 0.9）回退至世界 -X 轴，使得 X-Z 平面内杆件从 0° 抬升至 90° 时
                //   局部横向轴 xAxis 始终保持在 +Y 方向、yAxis 保持在 X-Z 平面内，彻底消除 90° 突变。
                if (Math.Abs(zZ) < 0.9)
                {
                    refX = 0.0;
                    refY = 0.0;
                    refZ = 1.0;
                }
                else
                {
                    refX = -1.0;
                    refY = 0.0;
                    refZ = 0.0;
                }
            }

            // 右手系：x = normalize(ref × z)，y = normalize(z × x)
            // 恒等式：z × (ref × z) = ref - (ref·z)z，故 y 即为 ref 在垂直于 z 平面上的单位投影，且 dot(y, ref) > 0。
            Cross(refX, refY, refZ, zX, zY, zZ, out double rawXX, out double rawXY, out double rawXZ);
            if (!TryNormalize(rawXX, rawXY, rawXZ, out xX, out xY, out xZ))
            {
                // 二级安全兜底（理论上不会触发）
                Cross(0.0, 1.0, 0.0, zX, zY, zZ, out rawXX, out rawXY, out rawXZ);
                if (!TryNormalize(rawXX, rawXY, rawXZ, out xX, out xY, out xZ))
                {
                    xX = 1.0; xY = 0.0; xZ = 0.0;
                }
            }

            Cross(zX, zY, zZ, xX, xY, xZ, out double rawYX, out double rawYY, out double rawYZ);
            if (!TryNormalize(rawYX, rawYY, rawYZ, out yX, out yY, out yZ))
            {
                yX = 0.0; yY = 1.0; yZ = 0.0;
            }

            // 当调用方提供了有效 upVector 且在近共线回退分支中导致 dot(y, up) < 0 时，同步翻转 x、y 保持右手系且 dot(y, up) >= 0。
            if (hasValidUp)
            {
                double dotYUp = yX * uX + yY * uY + yZ * uZ;
                if (dotYUp < -ZeroLengthEpsilon)
                {
                    xX = -xX; xY = -xY; xZ = -xZ;
                    yX = -yX; yY = -yY; yZ = -yZ;
                }
            }
        }

        /// <summary>
        /// 无显式参考向量时的平滑正交局部坐标系构建方法，用于替代原 |zAxis.Z| &gt; 0.92 硬阈值切换。
        /// 对 X-Z 平面内从 0° 抬升至 90° 的任意杆件，局部宽度轴始终保持在 Y 方向、高度轴始终保持在 X-Z 平面内，无 90° 突变。
        /// </summary>
        public static void BuildStableOrthogonalAxes(
            double dx,
            double dy,
            double dz,
            out double xX,
            out double xY,
            out double xZ,
            out double yX,
            out double yY,
            out double yZ,
            out double zX,
            out double zY,
            out double zZ)
        {
            BuildOrientedAxes(
                dx, dy, dz,
                0.0, 0.0, 1.0,
                out xX, out xY, out xZ,
                out yX, out yY, out yZ,
                out zX, out zY, out zZ);
        }

        /// <summary>
        /// 纯数学计算定向长方体杆件（截面宽 width 沿局部 X 轴、截面高 thickness 沿局部 Y 轴、长度沿 p0 -> p1）的世界坐标包围盒尺寸。
        /// </summary>
        public static void ComputeOrientedBoxBounds(
            double x0,
            double y0,
            double z0,
            double x1,
            double y1,
            double z1,
            double width,
            double thickness,
            double upX,
            double upY,
            double upZ,
            out double sizeX,
            out double sizeY,
            out double sizeZ)
        {
            double dx = x1 - x0;
            double dy = y1 - y0;
            double dz = z1 - z0;
            double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (!IsFinite(len) || len <= ZeroLengthEpsilon)
            {
                sizeX = 0.0;
                sizeY = 0.0;
                sizeZ = 0.0;
                return;
            }

            double w = IsFinite(width) && width > 0.0 ? width : 0.0;
            double t = IsFinite(thickness) && thickness > 0.0 ? thickness : 0.0;

            BuildOrientedAxes(
                dx, dy, dz,
                upX, upY, upZ,
                out double xX, out double xY, out double xZ,
                out double yX, out double yY, out double yZ,
                out double zX, out double zY, out double zZ);

            sizeX = Math.Abs(xX) * w + Math.Abs(yX) * t + Math.Abs(zX) * len;
            sizeY = Math.Abs(xY) * w + Math.Abs(yY) * t + Math.Abs(zY) * len;
            sizeZ = Math.Abs(xZ) * w + Math.Abs(yZ) * t + Math.Abs(zZ) * len;
        }

        private static bool TryNormalize(double vx, double vy, double vz, out double nx, out double ny, out double nz)
        {
            if (!IsFinite(vx) || !IsFinite(vy) || !IsFinite(vz))
            {
                nx = 0.0; ny = 0.0; nz = 0.0;
                return false;
            }

            double lenSq = vx * vx + vy * vy + vz * vz;
            if (!IsFinite(lenSq) || lenSq <= ZeroLengthEpsilon * ZeroLengthEpsilon)
            {
                nx = 0.0; ny = 0.0; nz = 0.0;
                return false;
            }

            double invLen = 1.0 / Math.Sqrt(lenSq);
            nx = vx * invLen;
            ny = vy * invLen;
            nz = vz * invLen;
            return true;
        }

        private static void Cross(
            double ax, double ay, double az,
            double bx, double by, double bz,
            out double rx, out double ry, out double rz)
        {
            rx = ay * bz - az * by;
            ry = az * bx - ax * bz;
            rz = ax * by - ay * bx;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
