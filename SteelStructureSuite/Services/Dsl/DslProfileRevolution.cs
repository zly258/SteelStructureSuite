// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
namespace SteelStructureSuite.Services.Dsl
{
    public sealed class CreateProfileRevolutionOp : IModelingIrOp
    {
        public string OpId{get;set;} public string SourceNodeId{get;set;}
        public ModelingIrOpKind Kind=>ModelingIrOpKind.CreateProfileRevolution;
        public IReadOnlyList<string> DependsOn => DependsOnList;
        public List<string> DependsOnList { get; } = new List<string>();
        public DslStructureSpec Source{get;set;}
        public double VolumeMm3{get;set;}
        public double[][] Bounds{get;set;}
        /// <summary>是否为光顺曲线段回转（ellipseArc/arc/spline）。</summary>
        public bool IsCurvedProfile{get;set;}
        /// <summary>剖面是否允许并接触回转轴（如封闭封头）。</summary>
        public bool TouchesRevolutionAxis{get;set;}
        /// <summary>是否为带轴向升程的螺旋扫掠。</summary>
        public bool IsHelicalSweep{get;set;}
    }
    /// <summary>Exact circular sweep: radial/axial section revolves around an arbitrary axis.</summary>
    public static class DslProfileRevolution
    {
        public const string Type="ProfileRevolution";
        private static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        private static bool Vec(IList<double> x,int n,double max)=>x!=null&&x.Count==n&&x.All(v=>Finite(v)&&Math.Abs(v)<=max);
        private static double Dot(IList<double>a,IList<double>b)=>DslProfileExtrusion.Dot(a,b);
        private static double Dist2(IList<double> a, IList<double> b) => Math.Sqrt((a[0]-b[0])*(a[0]-b[0])+(a[1]-b[1])*(a[1]-b[1]));

        private static List<double[]> SampleCurveSegments(IList<DslRevolutionCurveSegment> segs)
        {
            var pts = new List<double[]>();
            var segEnds = new List<(double[] s, double[] e)>();
            foreach (var seg in segs)
            {
                if (seg == null || string.IsNullOrWhiteSpace(seg.Type))
                    throw new ArgumentException("curveSegments 包含空段或缺失 type。");
                string kind = seg.Type.Trim();
                if (kind == "line")
                {
                    if (!Vec(seg.Start, 2, 1e7) || !Vec(seg.End, 2, 1e7))
                        throw new ArgumentException("curveSegments line 段需要有效 start/end。");
                    if (pts.Count == 0) pts.Add(new[] { seg.Start[0], seg.Start[1] });
                    pts.Add(new[] { seg.End[0], seg.End[1] });
                    segEnds.Add((new[] { seg.Start[0], seg.Start[1] }, new[] { seg.End[0], seg.End[1] }));
                }
                else if (kind == "arc")
                {
                    if (!Vec(seg.Start, 2, 1e7) || !Vec(seg.End, 2, 1e7))
                        throw new ArgumentException("curveSegments arc 段需要有效 start/end。");
                    if (Vec(seg.Mid, 2, 1e7))
                    {
                        double x1 = seg.Start[0], y1 = seg.Start[1], x2 = seg.Mid[0], y2 = seg.Mid[1], x3 = seg.End[0], y3 = seg.End[1];
                        double d = 2.0 * (x1 * (y2 - y3) + x2 * (y3 - y1) + x3 * (y1 - y2));
                        if (Math.Abs(d) < 1e-8) throw new ArgumentException("curveSegments arc 三点共线。");
                        double cx = ((x1*x1+y1*y1)*(y2-y3)+(x2*x2+y2*y2)*(y3-y1)+(x3*x3+y3*y3)*(y1-y2))/d;
                        double cy = ((x1*x1+y1*y1)*(x3-x2)+(x2*x2+y2*y2)*(x1-x3)+(x3*x3+y3*y3)*(x2-x1))/d;
                        double r = Math.Sqrt((x1-cx)*(x1-cx)+(y1-cy)*(y1-cy));
                        double a1 = Math.Atan2(y1-cy, x1-cx), a2 = Math.Atan2(y2-cy, x2-cx), a3 = Math.Atan2(y3-cy, x3-cx);
                        double Norm(double a) => ((a - a1) % (2*Math.PI) + 2*Math.PI) % (2*Math.PI);
                        double d2 = Norm(a2), d3 = Norm(a3);
                        double sweep = d2 < d3 ? d3 : d3 - 2*Math.PI;
                        if (pts.Count == 0) pts.Add(new[] { x1, y1 });
                        for (int i = 1; i <= 32; i++)
                        {
                            double a = a1 + sweep * i / 32.0;
                            pts.Add(new[] { cx + r * Math.Cos(a), cy + r * Math.Sin(a) });
                        }
                    }
                    else if (Vec(seg.Center, 2, 1e7))
                    {
                        double cx = seg.Center[0], cy = seg.Center[1];
                        double r = Math.Sqrt((seg.Start[0]-cx)*(seg.Start[0]-cx)+(seg.Start[1]-cy)*(seg.Start[1]-cy));
                        if (r < 1e-4) throw new ArgumentException("curveSegments arc 半径无效。");
                        double a1 = Math.Atan2(seg.Start[1]-cy, seg.Start[0]-cx);
                        double a2 = Math.Atan2(seg.End[1]-cy, seg.End[0]-cx);
                        double sweep = a2 - a1;
                        while (sweep <= -Math.PI) sweep += 2*Math.PI;
                        while (sweep > Math.PI) sweep -= 2*Math.PI;
                        if (pts.Count == 0) pts.Add(new[] { seg.Start[0], seg.Start[1] });
                        for (int i = 1; i <= 32; i++)
                        {
                            double a = a1 + sweep * i / 32.0;
                            pts.Add(new[] { cx + r * Math.Cos(a), cy + r * Math.Sin(a) });
                        }
                    }
                    else
                    {
                        throw new ArgumentException("curveSegments arc 段需要 mid 或 center。");
                    }
                    segEnds.Add((new[] { seg.Start[0], seg.Start[1] }, new[] { seg.End[0], seg.End[1] }));
                }
                else if (kind == "ellipseArc")
                {
                    if (!Vec(seg.Center, 2, 1e7) || !seg.SemiAxisR.HasValue || !seg.SemiAxisZ.HasValue ||
                        !Finite(seg.SemiAxisR.Value) || !Finite(seg.SemiAxisZ.Value) ||
                        seg.SemiAxisR.Value <= 0 || seg.SemiAxisZ.Value <= 0 ||
                        !seg.StartAngleDeg.HasValue || !seg.EndAngleDeg.HasValue ||
                        !Finite(seg.StartAngleDeg.Value) || !Finite(seg.EndAngleDeg.Value))
                    {
                        throw new ArgumentException("curveSegments ellipseArc 段缺少必要参数。");
                    }
                    double cx = seg.Center[0], cy = seg.Center[1], ar = seg.SemiAxisR.Value, az = seg.SemiAxisZ.Value;
                    double a0 = seg.StartAngleDeg.Value * Math.PI / 180.0;
                    double a1 = seg.EndAngleDeg.Value * Math.PI / 180.0;
                    var sp = new[] { cx + ar * Math.Cos(a0), cy + az * Math.Sin(a0) };
                    var ep = new[] { cx + ar * Math.Cos(a1), cy + az * Math.Sin(a1) };
                    if (pts.Count == 0) pts.Add(sp);
                    for (int i = 1; i <= 64; i++)
                    {
                        double a = a0 + (a1 - a0) * i / 64.0;
                        pts.Add(new[] { cx + ar * Math.Cos(a), cy + az * Math.Sin(a) });
                    }
                    segEnds.Add((sp, ep));
                }
                else if (kind == "spline")
                {
                    if (seg.Points == null || seg.Points.Count < 3 || seg.Points.Any(pt => !Vec(pt, 2, 1e7)))
                        throw new ArgumentException("curveSegments spline 段至少需要 3 个有效二维拟合点。");
                    var sp = new[] { seg.Points[0][0], seg.Points[0][1] };
                    var ep = new[] { seg.Points[seg.Points.Count - 1][0], seg.Points[seg.Points.Count - 1][1] };
                    if (pts.Count == 0) pts.Add(sp);
                    for (int i = 1; i < seg.Points.Count; i++)
                        pts.Add(new[] { seg.Points[i][0], seg.Points[i][1] });
                    segEnds.Add((sp, ep));
                }
                else
                {
                    throw new ArgumentException("不支持的 curveSegments 类型: " + kind);
                }
            }
            for (int i = 0; i < segEnds.Count; i++)
            {
                var cur = segEnds[i].e;
                var nxt = segEnds[(i + 1) % segEnds.Count].s;
                if (Dist2(cur, nxt) > 1e-2)
                    throw new ArgumentException("curveSegments 必须首尾连续闭合。");
            }
            if (pts.Count > 2 && Dist2(pts[0], pts[pts.Count - 1]) < 1e-2)
                pts.RemoveAt(pts.Count - 1);
            if (pts.Count < 3)
                throw new ArgumentException("curveSegments 采样后点数不足以构成闭合剖面。");
            return pts;
        }

        public static CreateProfileRevolutionOp Plan(DslStructureSpec node)
        {
            var s=node?.ProfileRevolution;var p=node?.Placement;
            if(node==null||node.StructureType!=Type||s==null||p==null||p.Mode!="world"||p.RotationDeg.GetValueOrDefault()!=0||
                !Vec(p.Origin,3,1e8)||string.IsNullOrWhiteSpace(node.Material)||string.IsNullOrWhiteSpace(s.Role)||
                node.Geometry!=null||node.Options!=null||node.Sections!=null||node.ProfileExtrusion!=null||node.CircularTubePath!=null||node.ClippedSteelStock!=null||node.SphericalCap!=null||node.EllipsoidalHead!=null||node.SphericalJoint!=null||node.WeldedGratingPanel!=null||node.Engineering!=null||
                node.DecomposeToMembers==true)
                throw new ArgumentException("ProfileRevolution requires explicit geometry-only world placement, material and role.");
            var revOrtho = DslVectorMath.Orthonormalize(s.Axis, "profileRevolution.axis", s.RadialDirection, "profileRevolution.radialDirection");
            s.Axis = revOrtho.U;
            s.RadialDirection = revOrtho.V;
            bool isHelix = s.HelixRiseMm.HasValue && Math.Abs(s.HelixRiseMm.Value) > 1e-6;
            if (!Finite(s.RadiusMm) || s.RadiusMm <= 0 || s.RadiusMm > 1e7)
                throw new DslFieldException("profileRevolution.radiusMm", "radiusMm 须为 0~1e7 mm 的正数。");
            if (!Finite(s.SweepDeg) || Math.Abs(s.SweepDeg) < 0.001)
                throw new DslFieldException("profileRevolution.sweepDeg", "sweepDeg 绝对值须 >= 0.001。");
            if (isHelix)
            {
                if (Math.Abs(s.SweepDeg) > 1080.0 || !Finite(s.HelixRiseMm.Value) || Math.Abs(s.HelixRiseMm.Value) > 1e6)
                    throw new DslFieldException("profileRevolution.helixRiseMm", "螺旋扫掠需满足 |sweepDeg| <= 1080 且 |helixRiseMm| <= 1e6。");
            }
            else if (Math.Abs(s.SweepDeg) > 359.999 && Math.Abs(s.SweepDeg) != 360)
            {
                throw new DslFieldException("profileRevolution.sweepDeg", "非螺旋回转需为部分角度或精确 ±360°。");
            }
            bool hasCurve = s.CurveSegments != null && s.CurveSegments.Count > 0;
            if (isHelix && hasCurve)
                throw new DslFieldException("profileRevolution.helixRiseMm", "螺旋扫掠暂仅支持 profile 多边形或 circularTube 圆管截面。");
            int modeCount = (s.Profile != null ? 1 : 0) + (s.CircularTube != null ? 1 : 0) + (hasCurve ? 1 : 0);
            if (modeCount != 1) throw new DslFieldException("profileRevolution", "Provide exactly one of polygon profile, circular tube section, or curveSegments.");
            double area,moment,radialMin;
            double tubeRadius=0;
            List<double[]> sampledPts = null;
            bool touchesAxis = false;
            if(s.CircularTube!=null)
            {
                if(!isHelix && Math.Abs(s.SweepDeg)==360)throw new DslFieldException("profileRevolution.circularTube","Full-turn revolution is limited to explicit closed polygon annular stock.");
                var t=s.CircularTube;
                if(!Finite(t.OuterDiameterMm)||!Finite(t.WallThicknessMm)||t.OuterDiameterMm<=0||t.WallThicknessMm<=0||
                    t.WallThicknessMm>=t.OuterDiameterMm/2)throw new DslFieldException("profileRevolution.circularTube","Circular tube requires actual OD and positive wall smaller than radius.");
                tubeRadius=t.OuterDiameterMm/2;double inner=tubeRadius-t.WallThicknessMm;
                area=Math.PI*(tubeRadius*tubeRadius-inner*inner);moment=0;radialMin=-tubeRadius;
            }
            else if (hasCurve)
            {
                sampledPts = SampleCurveSegments(s.CurveSegments);
                radialMin = sampledPts.Min(v => v[0]);
                if (s.RadiusMm + radialMin < -1e-4)
                    throw new DslFieldException("profileRevolution.curveSegments", "Curve profile must not cross the revolution axis.");
                touchesAxis = s.RadiusMm + radialMin <= 0.01;
                double signed = 0, weighted = 0;
                for (int i = 0; i < sampledPts.Count; i++)
                {
                    var v = sampledPts[i];
                    var w = sampledPts[(i + 1) % sampledPts.Count];
                    double c = v[0] * w[1] - w[0] * v[1];
                    signed += c;
                    weighted += (v[0] + w[0]) * c;
                }
                area = Math.Abs(signed) * 0.5;
                if (area <= 1e-4) throw new DslFieldException("profileRevolution.curveSegments", "curveSegments 闭合面积无效。");
                moment = (weighted / (3.0 * signed)) * area;
            }
            else
            {
                // Re-use validated explicit polygon contract; area/centroid from shoelace exact polygon.
                var q=new DslStructureSpec {Id=node.Id,StructureType=DslProfileExtrusion.Type,Material=node.Material,
                    Placement=new DslPlacementSpec{Mode="world",Origin=new List<double>{0,0,0}},
                    ProfileExtrusion=new DslProfileExtrusionSpec{Role=s.Role,Profile=s.Profile,AxisX=new List<double>{1,0,0},
                        AxisY=new List<double>{0,1,0},Direction=new List<double>{0,0,1},LengthMm=1}};
                var prism=DslProfileExtrusion.Plan(q);
                area=prism.VolumeMm3;radialMin=s.Profile.Min(v=>v[0]);
                double signed=0,weighted=0;var a=s.Profile;
                for(int i=0;i<a.Count;i++)
                {
                    var v=a[i];var w=a[(i+1)%a.Count];double c=v[0]*w[1]-v[1]*w[0];
                    signed+=c;weighted+=(v[0]+w[0])*c;
                }
                moment=weighted/(3*signed)*area;
            }
            bool allowTouch = hasCurve || s.AllowAxisTouch == true;
            if (allowTouch)
            {
                if (s.RadiusMm + radialMin < -1e-4)
                    throw new DslFieldException("profileRevolution.radiusMm", "Section must not cross the revolution axis.");
                touchesAxis = s.RadiusMm + radialMin <= 0.01;
            }
            else if (s.RadiusMm + radialMin <= 0.01)
            {
                throw new DslFieldException("profileRevolution.radiusMm", "Section must not cross or touch the revolution axis (set allowAxisTouch:true to close at axis).");
            }
            var tangent=DslProfileExtrusion.Cross(s.Axis,s.RadialDirection);
            double sweep=s.SweepDeg*Math.PI/180,lo=Math.Min(0,sweep),hi=Math.Max(0,sweep);
            var bounds=new[]{new double[3],new double[3]};
            var boundPts = hasCurve ? sampledPts : (s.Profile != null ? s.Profile.Select(v => new[] { v[0], v[1] }).ToList() : null);
            double rise = isHelix ? s.HelixRiseMm.Value : 0.0;
            double vol;
            if (isHelix)
            {
                double helixLen = Math.Sqrt(Math.Pow(s.RadiusMm * Math.Abs(sweep), 2) + rise * rise);
                double cosP = (s.RadiusMm * Math.Abs(sweep)) / helixLen;
                double sinP = (sweep >= 0 ? 1.0 : -1.0) * (rise / helixLen);
                vol = area * helixLen + (s.RadiusMm * sweep * sweep / helixLen) * moment;
                if (s.CircularTube != null)
                {
                    int nb = Math.Max(360, (int)Math.Ceiling(Math.Abs(s.SweepDeg) * 2.0));
                    for (int k = 0; k < 3; k++) { bounds[0][k] = double.PositiveInfinity; bounds[1][k] = double.NegativeInfinity; }
                    for (int j = 0; j <= nb; j++)
                    {
                        double frac = (double)j / nb;
                        double th = sweep * frac;
                        double ct = Math.Cos(th), st = Math.Sin(th);
                        for (int k = 0; k < 3; k++)
                        {
                            double er = ct * s.RadialDirection[k] + st * tangent[k];
                            double et = -st * s.RadialDirection[k] + ct * tangent[k];
                            double ck = p.Origin[k] + s.RadiusMm * er + rise * frac * s.Axis[k];
                            double tk = (s.RadiusMm * sweep / helixLen) * et + (rise / helixLen) * s.Axis[k];
                            double radProj = tubeRadius * Math.Sqrt(Math.Max(0.0, 1.0 - tk * tk));
                            if (ck - radProj < bounds[0][k]) bounds[0][k] = ck - radProj;
                            if (ck + radProj > bounds[1][k]) bounds[1][k] = ck + radProj;
                        }
                    }
                }
                else
                {
                    for (int k = 0; k < 3; k++)
                    {
                        double u = s.RadialDirection[k], v = tangent[k], w = s.Axis[k];
                        double C = (rise / sweep) * w;
                        double loK = double.PositiveInfinity, hiK = double.NegativeInfinity;
                        foreach (var a in boundPts)
                        {
                            double A = (s.RadiusMm + a[0]) * u - a[1] * sinP * v;
                            double B = (s.RadiusMm + a[0]) * v + a[1] * sinP * u;
                            double D = a[1] * cosP * w;
                            double M = Math.Sqrt(A * A + B * B);
                            var qs = new List<double> { lo, hi };
                            if (M > 1e-12 && Math.Abs(C) <= M)
                            {
                                double phi = Math.Atan2(B, A);
                                double beta = Math.Asin(Math.Max(-1.0, Math.Min(1.0, C / M)));
                                for (int m = -5; m <= 5; m++)
                                {
                                    double q1 = phi + beta + 2.0 * Math.PI * m;
                                    if (q1 > lo && q1 < hi) qs.Add(q1);
                                    double q2 = phi + (Math.PI - beta) + 2.0 * Math.PI * m;
                                    if (q2 > lo && q2 < hi) qs.Add(q2);
                                }
                            }
                            foreach (double q in qs)
                            {
                                double val = p.Origin[k] + A * Math.Cos(q) + B * Math.Sin(q) + C * q + D;
                                if (val < loK) loK = val;
                                if (val > hiK) hiK = val;
                            }
                        }
                        bounds[0][k] = loK;
                        bounds[1][k] = hiK;
                    }
                }
            }
            else
            {
                for(int k=0;k<3;k++)
                {
                    double u=s.RadialDirection[k],v=tangent[k],phase=Math.Atan2(v,u);
                    var candidates=new List<double>{lo,hi};
                    for(int i=-3;i<=3;i++){double q=phase+i*Math.PI;if(q>lo&&q<hi)candidates.Add(q);}
                    var projections=candidates.Select(a=>u*Math.Cos(a)+v*Math.Sin(a)).ToArray();
                    double l=projections.Min(),h=projections.Max();
                    if(s.CircularTube!=null)
                    {
                        bounds[0][k]=p.Origin[k]+s.RadiusMm*l-tubeRadius*Math.Sqrt(l*l+s.Axis[k]*s.Axis[k]);
                        bounds[1][k]=p.Origin[k]+s.RadiusMm*h+tubeRadius*Math.Sqrt(h*h+s.Axis[k]*s.Axis[k]);
                    }
                    else
                    {
                        bounds[0][k]=boundPts.Min(a=>p.Origin[k]+(s.RadiusMm+a[0])*l+a[1]*s.Axis[k]);
                        bounds[1][k]=boundPts.Max(a=>p.Origin[k]+(s.RadiusMm+a[0])*h+a[1]*s.Axis[k]);
                    }
                }
                vol = Math.Abs(sweep) * (area * s.RadiusMm + moment);
            }
            return new CreateProfileRevolutionOp{OpId="OP-REVOLVE-"+node.Id,SourceNodeId=node.Id,Source=node,
                Bounds=bounds,VolumeMm3=vol,IsCurvedProfile=hasCurve,TouchesRevolutionAxis=touchesAxis,IsHelicalSweep=isHelix};
        }
    }
}
