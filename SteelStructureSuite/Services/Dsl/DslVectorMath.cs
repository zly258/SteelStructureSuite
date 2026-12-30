// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>携带精确字段相对路径的 DSL 校验异常（供门禁精准定位报错字段）。</summary>
    public sealed class DslFieldException : ArgumentException
    {
        public string FieldPath { get; }

        public DslFieldException(string fieldPath, string message) : base(message)
        {
            FieldPath = fieldPath ?? string.Empty;
        }
    }

    /// <summary>
    /// DSL 向量数学与容差归一化工具：容许 4~6 位小数舍入误差并做严格正交化，杜绝 1e-9 误杀与笼统报错。
    /// </summary>
    public static class DslVectorMath
    {
        /// <summary>模长低于该值视为真正退化零向量（硬拒绝）。</summary>
        public const double MinNorm = 1e-6;
        /// <summary>允许的舍入偏差上限（1e-2 以内自动归一化/正交化，仅记 info）。</summary>
        public const double UnitTol = 1e-2;
        public const double OrthoTol = 1e-2;
        /// <summary>两轴点积绝对值超过该值视为接近共线（硬拒绝）。</summary>
        public const double CollinearDotLimit = 0.99;

        [ThreadStatic]
        private static Action<string> _adjustmentSink;

        /// <summary>在作用域内捕获向量容差归一化/正交化提示，供门禁写入 info 诊断。</summary>
        public static IDisposable CaptureAdjustments(Action<string> sink)
        {
            var previous = _adjustmentSink;
            _adjustmentSink = sink;
            return new AdjustmentScope(previous);
        }

        private sealed class AdjustmentScope : IDisposable
        {
            private readonly Action<string> _previous;
            public AdjustmentScope(Action<string> previous) { _previous = previous; }
            public void Dispose() { _adjustmentSink = _previous; }
        }

        internal static void NotifyAdjustment(string message)
        {
            _adjustmentSink?.Invoke(message);
        }

        public static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);

        public static double Dot(IList<double> a, IList<double> b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

        public static List<double> Cross(IList<double> a, IList<double> b) => new List<double>
        {
            a[1] * b[2] - a[2] * b[1],
            a[2] * b[0] - a[0] * b[2],
            a[0] * b[1] - a[1] * b[0]
        };

        /// <summary>
        /// 校验 3D 向量并返回归一化结果：仅在模长 &lt; 1e-6 或偏差超过容差时拒绝；
        /// 1e-9 ~ 1e-2 的舍入偏差自动归一化并记 info，不再以 1e-9 硬报错。
        /// </summary>
        public static List<double> NormalizeUnit(IList<double> v, string fieldPath, double tol = UnitTol)
        {
            if (v == null || v.Count != 3 || v.Any(x => !Finite(x) || Math.Abs(x) > 1e6))
                throw new DslFieldException(fieldPath, $"字段 {fieldPath} 须为 3 个有限数值组成的方向向量。");
            double lenSq = Dot(v, v);
            double len = Math.Sqrt(lenSq);
            if (!Finite(len) || len < MinNorm)
                throw new DslFieldException(fieldPath, $"字段 {fieldPath} 模长过小或为零向量（当前 {len:G6}），无法归一化。");
            if (Math.Abs(len - 1.0) > tol)
                throw new DslFieldException(fieldPath, $"字段 {fieldPath} 须为单位向量（当前模长 {len:F6}，允许偏差 ±{tol:G}）。");
            var normalized = new List<double> { v[0] / len, v[1] / len, v[2] / len };
            if (Math.Abs(len - 1.0) > 1e-9)
                NotifyAdjustment($"字段 {fieldPath} 模长 {len:F9} 存在舍入偏差，已自动归一化。");
            return normalized;
        }

        /// <summary>
        /// 校验两向量并输出严格正交基：仅在模长 &lt; 1e-6 或 |点积| &gt; 0.99 接近共线时拒绝；
        /// 其余舍入偏差自动归一化并做一次 Gram-Schmidt 正交化，并可由第三轴叉乘重建右手系。
        /// </summary>
        public static (List<double> U, List<double> V) Orthonormalize(
            IList<double> u, string uPath,
            IList<double> v, string vPath,
            double tol = UnitTol)
        {
            var un = NormalizeUnit(u, uPath, tol);
            var vn = NormalizeUnit(v, vPath, tol);
            double dot = Dot(un, vn);
            if (Math.Abs(dot) > CollinearDotLimit)
                throw new DslFieldException(vPath, $"字段 {uPath} 与 {vPath} 接近共线（|点积|={Math.Abs(dot):F6} > {CollinearDotLimit:G}），无法构成有效坐标系。");
            if (Math.Abs(dot) > 1e-9)
                NotifyAdjustment($"字段 {uPath} 与 {vPath} 点积 {dot:F9} 存在舍入偏差，已按 Gram-Schmidt 正交化。");
            var vp = new List<double>
            {
                vn[0] - dot * un[0],
                vn[1] - dot * un[1],
                vn[2] - dot * un[2]
            };
            double vLen = Math.Sqrt(Dot(vp, vp));
            if (vLen <= 1e-12)
                throw new DslFieldException(vPath, $"字段 {vPath} 与 {uPath} 共线，无法构成正交基。");
            return (un, new List<double> { vp[0] / vLen, vp[1] / vLen, vp[2] / vLen });
        }

        /// <summary>绕单位轴 axis（过 origin）使用 Rodrigues 公式旋转点 p（弧度）。</summary>
        public static List<double> RotatePoint(IList<double> p, IList<double> origin, IList<double> axis, double rad)
        {
            var rel = new List<double> { p[0] - origin[0], p[1] - origin[1], p[2] - origin[2] };
            var rot = RotateVector(rel, axis, rad);
            return new List<double> { origin[0] + rot[0], origin[1] + rot[1], origin[2] + rot[2] };
        }

        /// <summary>绕单位轴 axis 使用 Rodrigues 公式旋转向量 v（弧度）。</summary>
        public static List<double> RotateVector(IList<double> v, IList<double> axis, double rad)
        {
            double c = Math.Cos(rad), s = Math.Sin(rad);
            double d = Dot(axis, v);
            var kxv = Cross(axis, v);
            return new List<double>
            {
                v[0] * c + kxv[0] * s + axis[0] * d * (1.0 - c),
                v[1] * c + kxv[1] * s + axis[1] * d * (1.0 - c),
                v[2] * c + kxv[2] * s + axis[2] * d * (1.0 - c)
            };
        }

        /// <summary>关于过 planePoint、单位法向为 planeNormal 的平面反射点 p。</summary>
        public static List<double> MirrorPoint(IList<double> p, IList<double> planePoint, IList<double> planeNormal)
        {
            double dist = (p[0] - planePoint[0]) * planeNormal[0]
                        + (p[1] - planePoint[1]) * planeNormal[1]
                        + (p[2] - planePoint[2]) * planeNormal[2];
            return new List<double>
            {
                p[0] - 2.0 * dist * planeNormal[0],
                p[1] - 2.0 * dist * planeNormal[1],
                p[2] - 2.0 * dist * planeNormal[2]
            };
        }

        /// <summary>关于单位法向为 planeNormal 的平面反射方向向量 v。</summary>
        public static List<double> MirrorVector(IList<double> v, IList<double> planeNormal)
        {
            double d = Dot(v, planeNormal);
            return new List<double>
            {
                v[0] - 2.0 * d * planeNormal[0],
                v[1] - 2.0 * d * planeNormal[1],
                v[2] - 2.0 * d * planeNormal[2]
            };
        }
    }
}
