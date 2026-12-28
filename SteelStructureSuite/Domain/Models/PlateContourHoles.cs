using System;
using System.Collections.Generic;
using System.Globalization;

namespace SteelStructureSuite.Domain.Models
{
    // Compact contour and hole instructions preserve the existing Xrecord.
    internal static class PlateContourHoles
    {
        internal static bool IsXzPath(string value) => (value ?? string.Empty).StartsWith("XZ:",StringComparison.Ordinal);
        internal static string Outer(string value)
        {
            string raw=(value??string.Empty).Split('|')[0];
            return IsXzPath(raw)?raw.Substring(3):raw;
        }

        private static bool Parse(string s,int n,out double[] nums)
        {
            string[] a=s.Split(',');nums=new double[n];
            if(a.Length!=n)return false;
            for(int i=0;i<n;i++)
                if(!double.TryParse(a[i],NumberStyles.Float,CultureInfo.InvariantCulture,out nums[i]) ||
                    double.IsNaN(nums[i]) || double.IsInfinity(nums[i]) || Math.Abs(nums[i])>1e6) return false;
            return true;
        }

        // Each A:cx,cy,r,start,sweep contributes its actual endpoints and sampled
        // circular boundary (maximum 0.05 mm chordal deviation). An implicit
        // straight segment joins successive tokens; closure remains implicit.
        internal static bool TryReadOutline(string value,out List<double[]> pts)
        {
            pts=new List<double[]>();
            string raw=Outer(value);
            if(string.IsNullOrWhiteSpace(raw))return false;
            bool hasArc=raw.IndexOf("A:",StringComparison.Ordinal)>=0;
            if(hasArc && raw.Length>250)return false;
            foreach(string token in raw.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries))
            {
                if(token.StartsWith("A:",StringComparison.Ordinal))
                {
                    if(!Parse(token.Substring(2),5,out var a)||a[2]<.1||Math.Abs(a[3])>360||Math.Abs(a[4])<1e-6||Math.Abs(a[4])>=360)return false;
                    double step=2*Math.Acos(1-Math.Min(.05,a[2]/2)/a[2]);
                    int n=Math.Max((int)Math.Ceiling(Math.Abs(a[4])/10),(int)Math.Ceiling(Math.Abs(a[4])*Math.PI/180/step));
                    if(n>2048 || pts.Count+n+1>2048)return false;
                    for(int i=0;i<=n;i++)
                    {
                        double theta=(a[3]+a[4]*i/n)*Math.PI/180;
                        var p=new[]{a[0]+a[2]*Math.Cos(theta),a[1]+a[2]*Math.Sin(theta)};
                        if(Math.Abs(p[0])>1e6||Math.Abs(p[1])>1e6)return false;
                        if(i==0 && pts.Count>0 && Distance(pts[pts.Count-1],p)<=1e-8)continue;
                        pts.Add(p);
                    }
                }
                else
                {
                    if(!Parse(token,2,out var p))return false;
                    if(pts.Count>=2048)return false;
                    pts.Add(p);
                }
            }
            if(pts.Count>3 && Distance(pts[0],pts[pts.Count-1])<=1e-8)pts.RemoveAt(pts.Count-1);
            return pts.Count>=2;
        }

        private static double Distance(double[] a,double[] b)
        { double x=a[0]-b[0],y=a[1]-b[1];return Math.Sqrt(x*x+y*y); }

        // Capsule as centerline segment plus radius. Width is hole[2], total
        // length hole[3], angle hole[4]. Circles are zero-length capsules.
        internal static double HoleArea(double[] h) => Math.PI*h[2]*h[2]/4 + (h.Length==5 ? (h[3]-h[2])*h[2] : 0);
        private static void Capsule(double[] h,out double[] a,out double[] b)
        {
            double half=h.Length==5?(h[3]-h[2])/2:0,theta=h.Length==5?h[4]*Math.PI/180:0;
            double x=half*Math.Cos(theta),y=half*Math.Sin(theta);
            a=new[]{h[0]-x,h[1]-y}; b=new[]{h[0]+x,h[1]+y};
        }
        private static double PointSegment(double[] p,double[] a,double[] b)
        {
            double dx=b[0]-a[0],dy=b[1]-a[1],n=dx*dx+dy*dy;
            double t=n<1e-20?0:Math.Max(0,Math.Min(1,((p[0]-a[0])*dx+(p[1]-a[1])*dy)/n));
            return Distance(p,new[]{a[0]+t*dx,a[1]+t*dy});
        }
        private static double SegmentDistance(double[] a,double[] b,double[] c,double[] d)
        {
            double cr(double[] x,double[] y,double[] z)=>(y[0]-x[0])*(z[1]-x[1])-(y[1]-x[1])*(z[0]-x[0]);
            if(cr(a,b,c)*cr(a,b,d)<0&&cr(c,d,a)*cr(c,d,b)<0)return 0;
            return Math.Min(Math.Min(PointSegment(a,c,d),PointSegment(b,c,d)),Math.Min(PointSegment(c,a,b),PointSegment(d,a,b)));
        }
        internal static List<double[]> SlotOutline(double[] hole)
        {
            Capsule(hole,out var a,out var b);
            double r=hole[2]/2,theta=hole[4]*Math.PI/180;
            int n=Math.Max(18,(int)Math.Ceiling(Math.PI/(2*Math.Acos(1-Math.Min(.05,r/2)/r))));
            var pts=new List<double[]>();
            for(int i=0;i<=n;i++)
            {
                double q=theta-Math.PI/2+Math.PI*i/n;pts.Add(new[]{b[0]+r*Math.Cos(q),b[1]+r*Math.Sin(q)});
            }
            for(int i=0;i<=n;i++)
            {
                double q=theta+Math.PI/2+Math.PI*i/n;pts.Add(new[]{a[0]+r*Math.Cos(q),a[1]+r*Math.Sin(q)});
            }
            return pts;
        }
        // Explicit developed-face machining for a bent vertical plate. A face
        // index is the zero-based straight centerline segment (arcs intentionally
        // excluded from face machining). u = station from its start; z is height.
        // F:face,u,z,width,totalLength,angleDeg; ... ; L=W denotes circular hole.
        internal static bool TryReadFaceHoles(string value,double thickness,double height,out List<double[]> faces)
        {
            faces=new List<double[]>();
            if(value==null||value.IndexOf('|')<0)return true;
            string[] regions=value.Split('|');
            if(regions.Length!=2||value.Length>250||!regions[1].StartsWith("F:",StringComparison.Ordinal)||regions[0].Contains("A:")||IsXzPath(value)||
                !TryReadOutline(value,out var pts)||thickness<2||height<10)return false;
            foreach(string token in regions[1].Substring(2).Split(';'))
            {
                if(!Parse(token,6,out var f)||f[0]!=Math.Truncate(f[0])||f[0]<0||f[0]>=pts.Count-1||
                   f[3]<.1||f[4]<f[3]||f[4]>10000||Math.Abs(f[5])>360||faces.Count>=128)return false;
                var h=new[]{f[1],f[2],f[3],f[4],f[5]};
                Capsule(h,out var a,out var b);double r=f[3]/2;
                int k=(int)f[0];double l=Distance(pts[k],pts[k+1]);
                if(Math.Min(a[0],b[0])-r<=thickness||Math.Max(a[0],b[0])+r>=l-thickness||
                    Math.Min(a[1],b[1])-r<=0||Math.Max(a[1],b[1])+r>=height)return false;
                foreach(var old in faces)
                    if(old[0]==f[0]) { var q=new[]{old[1],old[2],old[3],old[4],old[5]}; Capsule(q,out var c,out var d);
                        if(SegmentDistance(a,b,c,d)<=r+old[3]/2+1e-7)return false; }
                faces.Add(f);
            }
            return faces.Count>0;
        }

        internal static bool TryPathLength(string value,out double length)
        {
            length=0;double[] previous=null;
            foreach(string token in Outer(value).Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries))
            {
                if(token.StartsWith("A:",StringComparison.Ordinal))
                {
                    if(!Parse(token.Substring(2),5,out var a)||a[2]<.1||Math.Abs(a[4])>=360)return false;
                    double t=a[3]*Math.PI/180,u=(a[3]+a[4])*Math.PI/180;
                    var first=new[]{a[0]+a[2]*Math.Cos(t),a[1]+a[2]*Math.Sin(t)};
                    var end=new[]{a[0]+a[2]*Math.Cos(u),a[1]+a[2]*Math.Sin(u)};
                    if(previous!=null)length+=Distance(previous,first);
                    length+=a[2]*Math.Abs(a[4])*Math.PI/180;previous=end;
                }
                else
                {
                    if(!Parse(token,2,out var p))return false;
                    if(previous!=null)length+=Distance(previous,p);
                    previous=p;
                }
            }
            return length>0&&!double.IsNaN(length)&&!double.IsInfinity(length);
        }
        // Native boundary edge: an exact line or an exact circular arc. Bulge
        // preserves major (>180 degree) arcs in an AutoCAD closed polyline.
        internal sealed class PathEdge
        {
            internal double[] Start, End, Center;
            internal double Sweep;
            internal double Bulge => Math.Tan(Sweep / 4);
            internal PathEdge(double[] a, double[] b, double[] center = null, double sweep = 0)
            { Start=a; End=b; Center=center; Sweep=sweep; }
            internal double Radius => Center==null?0:Distance(Start,Center);
            internal PathEdge Reverse() => new PathEdge(End,Start,Center,-Sweep);
            internal double[] Tangent(bool end)
            {
                if(Center==null)return Unit(Sub(End,Start));
                var radial=Unit(Sub(end?End:Start,Center));
                return Scale(Perp(radial),Math.Sign(Sweep));
            }
        }
        private static double[] Add(double[] a,double[] b)=>new[]{a[0]+b[0],a[1]+b[1]};
        private static double[] Sub(double[] a,double[] b)=>new[]{a[0]-b[0],a[1]-b[1]};
        private static double[] Scale(double[] a,double s)=>new[]{a[0]*s,a[1]*s};
        private static double[] Perp(double[] a)=>new[]{-a[1],a[0]};
        private static double Dot(double[] a,double[] b)=>a[0]*b[0]+a[1]*b[1];
        private static double Cross(double[] a,double[] b)=>a[0]*b[1]-a[1]*b[0];
        private static double[] Unit(double[] a)=>Scale(a,1/Math.Sqrt(Dot(a,a)));
        private static double[] CirclePoint(double[] c,double r,double a)=>Add(c,new[]{r*Math.Cos(a),r*Math.Sin(a)});

        private static bool TryReadPathEdges(string raw,out List<PathEdge> edges)
        {
            edges=new List<PathEdge>();double[] last=null;
            raw=Outer(raw);
            if(string.IsNullOrWhiteSpace(raw)||raw.Length>250)return false;
            foreach(string token in raw.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries))
            {
                double[] first,end,center=null;double sweep=0;
                if(token.StartsWith("A:",StringComparison.Ordinal))
                {
                    if(!Parse(token.Substring(2),5,out var a)||a[2]<.1||Math.Abs(a[3])>360||Math.Abs(a[4])<1e-6||Math.Abs(a[4])>=360)return false;
                    center=new[]{a[0],a[1]};sweep=a[4]*Math.PI/180;
                    first=CirclePoint(center,a[2],a[3]*Math.PI/180);
                    end=CirclePoint(center,a[2],a[3]*Math.PI/180+sweep);
                }
                else { if(!Parse(token,2,out var pt))return false; first=end=pt; }
                if(last!=null && Distance(last,first)>1e-8)
                {
                    if(Distance(last,first)<=.5)return false;
                    edges.Add(new PathEdge(last,first));
                }
                if(center!=null)edges.Add(new PathEdge(first,end,center,sweep));
                last=end;
            }
            return edges.Count>0;
        }

        private static PathEdge Offset(PathEdge edge,double offset)
        {
            var a=Add(edge.Start,Scale(Perp(edge.Tangent(false)),offset));
            var b=Add(edge.End,Scale(Perp(edge.Tangent(true)),offset));
            if(edge.Center!=null && edge.Radius-Math.Sign(edge.Sweep)*offset<=1e-6)return null;
            return new PathEdge(a,b,edge.Center,edge.Sweep);
        }

        // Infinite supporting curves are intersected only near the shared
        // vertex. This is a true miter, including non-tangent line/arc joins.
        private static bool Join(PathEdge a,PathEdge b,double[] vertex,double half,out double[] at)
        {
            at=null;
            var candidates=new List<double[]>();
            const double eps=1e-7;
            if(Distance(a.End,b.Start)<eps)candidates.Add(a.End);
            else if(a.Center==null&&b.Center==null)
            {
                var d=a.Tangent(true);var e=b.Tangent(false);double den=Cross(d,e);
                if(Math.Abs(den)<1e-12)return false;
                candidates.Add(Add(a.End,Scale(d,Cross(Sub(b.Start,a.End),e)/den)));
            }
            else if(a.Center==null||b.Center==null)
            {
                var line=a.Center==null?a:b;var arc=a.Center==null?b:a;
                var v=line.Tangent(false);var q=Sub(arc.Center,line.Start);
                var foot=Add(line.Start,Scale(v,Dot(q,v)));
                double d=Distance(foot,arc.Center),r=arc.Radius;
                if(d>r+eps)return false;
                double k=Math.Sqrt(Math.Max(0,(r-d)*(r+d)));
                candidates.Add(Add(foot,Scale(v,k)));candidates.Add(Add(foot,Scale(v,-k)));
            }
            else
            {
                double d=Distance(a.Center,b.Center),r=a.Radius,s=b.Radius;
                if(d<eps||d>r+s+eps||d<Math.Abs(r-s)-eps)return false;
                var v=Scale(Sub(b.Center,a.Center),1/d);
                double x=(r*r-s*s+d*d)/(2*d);
                double h=Math.Sqrt(Math.Max(0,(r-x)*(r+x)));
                var foot=Add(a.Center,Scale(v,x));
                candidates.Add(Add(foot,Scale(Perp(v),h)));candidates.Add(Add(foot,Scale(Perp(v),-h)));
            }
            double best=double.PositiveInfinity;
            foreach(var p in candidates)
            {
                double dist=Distance(p,vertex);
                if(dist<best){best=dist;at=p;}
            }
            return at!=null&&best<=2*half+eps;
        }
        private static bool TryOffsetSide(List<PathEdge> path,double offset,out List<PathEdge> side)
        {
            side=new List<PathEdge>();
            foreach(var edge in path){var e=Offset(edge,offset);if(e==null)return false;side.Add(e);}
            for(int i=0;i<side.Count-1;i++)
            {
                var a=side[i];var b=side[i+1];
                if(!Join(a,b,path[i].End,Math.Abs(offset),out var at))return false;
                a.End=b.Start=at;
            }
            for(int i=0;i<side.Count;i++)
            {
                var e=side[i];var orig=path[i];
                if(Distance(e.Start,e.End)<1e-7)return false;
                if(e.Center!=null)
                {
                    var a=Sub(e.Start,e.Center);var b=Sub(e.End,e.Center);
                    double theta=Math.Atan2(Cross(a,b),Dot(a,b));
                    theta+=2*Math.PI*Math.Round((orig.Sweep-theta)/(2*Math.PI));
                    if(theta*orig.Sweep<=0||Math.Abs(theta)>=2*Math.PI||Math.Abs(Distance(e.Start,e.Center)-Distance(e.End,e.Center))>1e-6)return false;
                    e.Sweep=theta;
                }
                else if(Dot(Sub(e.End,e.Start),Sub(orig.End,orig.Start))<=0)return false;
            }
            return true;
        }
        internal static List<PathEdge> ExactHoleOutline(double[] hole)
        {
            Capsule(hole,out var a,out var b);
            double r=hole[2]/2,theta=hole.Length==5?hole[4]*Math.PI/180:0;
            var result=new List<PathEdge>();
            if(Distance(a,b)<1e-8)
            {
                var pts=new double[4][];
                for(int i=0;i<4;i++)pts[i]=CirclePoint(a,r,theta+i*Math.PI/2);
                for(int i=0;i<4;i++)result.Add(new PathEdge(pts[i],pts[(i+1)%4],a,Math.PI/2));
            }
            else
            {
                var b0=CirclePoint(b,r,theta-Math.PI/2);
                var b1=CirclePoint(b,r,theta+Math.PI/2);
                var a0=CirclePoint(a,r,theta+Math.PI/2);
                var a1=CirclePoint(a,r,theta-Math.PI/2);
                result.Add(new PathEdge(b0,b1,b,Math.PI));
                result.Add(new PathEdge(b1,a0));
                result.Add(new PathEdge(a0,a1,a,Math.PI));
                result.Add(new PathEdge(a1,b0));
            }
            return result;
        }
        internal static double ExactArea(List<PathEdge> outline)
        {
            double sum=0;
            foreach(var e in outline)
            {
                sum+=Cross(e.Start,e.End);
                if(e.Center!=null)sum+=e.Radius*e.Radius*(e.Sweep-Math.Sin(e.Sweep));
            }
            return Math.Abs(sum)/2;
        }
        // Exact closed line/circle-arc polygon. This uses the same tokens as
        // open paths but closes once and checks actual supporting curves,
        // not intersections of sampled chords.
        private const double CurveTol=1e-7;
        internal static bool IsOnArc(PathEdge e,double[] p,bool interior=false)
        {
            if(Math.Abs(Distance(e.Center,p)-e.Radius)>CurveTol)return false;
            double a=Math.Atan2(e.Start[1]-e.Center[1],e.Start[0]-e.Center[0]);
            double b=Math.Atan2(p[1]-e.Center[1],p[0]-e.Center[0]);
            double tau=2*Math.PI,d=(Math.Sign(e.Sweep)*(b-a)+2*tau)%tau;
            if(d>tau-1e-10)d=0;
            return interior?d>CurveTol/e.Radius&&d<Math.Abs(e.Sweep)-CurveTol/e.Radius:d<=Math.Abs(e.Sweep)+CurveTol/e.Radius;
        }
        private static double[] ArcMid(PathEdge e)
        {
            double a=Math.Atan2(e.Start[1]-e.Center[1],e.Start[0]-e.Center[0])+e.Sweep/2;
            return CirclePoint(e.Center,e.Radius,a);
        }
        private static bool InSegment(double[] p,PathEdge e)=>PointSegment(p,e.Start,e.End)<=CurveTol;
        // Return exact intersection points. An interval overlap is separately
        // reported to reject even an adjacent reversed/coincident boundary.
        internal static List<double[]> CurveCrossings(PathEdge a,PathEdge b,out bool overlap)
        {
            overlap=false;var r=new List<double[]>();
            if(a.Center==null&&b.Center==null)
            {
                var u=Sub(a.End,a.Start);var v=Sub(b.End,b.Start);double den=Cross(u,v);
                if(Math.Abs(den)<=1e-12*Math.Sqrt(Dot(u,u)*Dot(v,v)))
                {
                    if(Math.Abs(Cross(Sub(b.Start,a.Start),u))>CurveTol*Math.Sqrt(Dot(u,u)))return r;
                    double length=Distance(a.Start,a.End);
                    var d=Scale(u,1/length);double t0=Dot(Sub(b.Start,a.Start),d),t1=Dot(Sub(b.End,a.Start),d);
                    double lo=Math.Max(0,Math.Min(t0,t1)),hi=Math.Min(length,Math.Max(t0,t1));
                    if(hi-lo>CurveTol)overlap=true;
                    else if(hi>=lo-CurveTol)r.Add(Add(a.Start,Scale(d,(hi+lo)/2)));
                }
                else
                {
                    var p=Add(a.Start,Scale(u,Cross(Sub(b.Start,a.Start),v)/den));
                    if(InSegment(p,a)&&InSegment(p,b))r.Add(p);
                }
            }
            else if(a.Center==null||b.Center==null)
            {
                var l=a.Center==null?a:b;var c=a.Center==null?b:a;
                var u=Unit(Sub(l.End,l.Start));var foot=Add(l.Start,Scale(u,Dot(Sub(c.Center,l.Start),u)));
                double d=Distance(foot,c.Center);
                if(d<=c.Radius+CurveTol)
                {
                    double k=Math.Sqrt(Math.Max(0,c.Radius*c.Radius-d*d));
                    foreach(var p in new[]{Add(foot,Scale(u,k)),Add(foot,Scale(u,-k))})
                        if(InSegment(p,l)&&IsOnArc(c,p))r.Add(p);
                }
            }
            else
            {
                double d=Distance(a.Center,b.Center),ra=a.Radius,rb=b.Radius;
                if(d<=CurveTol&&Math.Abs(ra-rb)<=CurveTol)
                {
                    overlap=IsOnArc(a,b.Start,true)||IsOnArc(a,b.End,true)||IsOnArc(b,a.Start,true)||IsOnArc(b,a.End,true)||IsOnArc(a,ArcMid(b),true)||IsOnArc(b,ArcMid(a),true);
                    foreach(var p in new[]{a.Start,a.End,b.Start,b.End})if(IsOnArc(a,p)&&IsOnArc(b,p))r.Add(p);
                }
                else if(d>CurveTol&&d<=ra+rb+CurveTol&&d>=Math.Abs(ra-rb)-CurveTol)
                {
                    var u=Scale(Sub(b.Center,a.Center),1/d);double t=(ra*ra-rb*rb+d*d)/(2*d);
                    double k=Math.Sqrt(Math.Max(0,ra*ra-t*t));var f=Add(a.Center,Scale(u,t));
                    foreach(var p in new[]{Add(f,Scale(Perp(u),k)),Add(f,Scale(Perp(u),-k))})
                        if(IsOnArc(a,p)&&IsOnArc(b,p))r.Add(p);
                }
            }
            return r;
        }
        internal static bool TryExactPolygonOutline(string raw,out List<PathEdge> edges,out double width,out double height)
        {
            width=height=0;edges=new List<PathEdge>();
            if(IsXzPath(raw)||!TryReadPathEdges(raw,out edges)||edges.Count==0)return false;
            double close=Distance(edges[edges.Count-1].End,edges[0].Start);
            if(close>1e-8)
            {
                if(close<=.5)return false;
                edges.Add(new PathEdge(edges[edges.Count-1].End,edges[0].Start));
            }
            if(edges.Count<2||ExactArea(edges)<=1e-6)return false;
            // Exact cardinal extents, not tessellation bounds.
            var pts=new List<double[]>();
            for(int i=0;i<edges.Count;i++)
            {
                var a=edges[i];pts.Add(a.Start);pts.Add(a.End);
                if(Distance(a.End,edges[(i+1)%edges.Count].Start)>CurveTol)return false;
                if(a.Center!=null)
                    for(int k=0;k<4;k++){var p=CirclePoint(a.Center,a.Radius,k*Math.PI/2);if(IsOnArc(a,p))pts.Add(p);}
                for(int j=i+1;j<edges.Count;j++)
                {
                    var b=edges[j];bool next=j==i+1,closePair=i==0&&j==edges.Count-1;
                    var hits=CurveCrossings(a,b,out bool overlap);if(overlap)return false;
                    foreach(var p in hits)
                        if(!(next&&Distance(p,a.End)<=CurveTol*10)&&!(closePair&&Distance(p,a.Start)<=CurveTol*10))return false;
                }
            }
            double minx=double.PositiveInfinity,miny=minx,maxx=double.NegativeInfinity,maxy=maxx;
            foreach(var p in pts)
            {
                if(Math.Abs(p[0])>1e6||Math.Abs(p[1])>1e6)return false;
                minx=Math.Min(minx,p[0]);maxx=Math.Max(maxx,p[0]);miny=Math.Min(miny,p[1]);maxy=Math.Max(maxy,p[1]);
            }
            width=maxx-minx;height=maxy-miny;return width>0&&height>0;
        }
        internal static double SegmentArcDistance(double[] a,double[] b,PathEdge e)
        {
            if(e.Center==null)return SegmentDistance(a,b,e.Start,e.End);
            double best=Math.Min(PointSegment(e.Start,a,b),PointSegment(e.End,a,b));
            foreach(var p in new[]{a,b})
            {
                var v=Sub(p,e.Center);double n=Math.Sqrt(Dot(v,v));
                if(n>CurveTol&&IsOnArc(e,Add(e.Center,Scale(v,e.Radius/n))))best=Math.Min(best,Math.Abs(n-e.Radius));
            }
            if(Distance(a,b)<=CurveTol)return best;
            var line=new PathEdge(a,b);
            if(CurveCrossings(line,e,out _).Count>0)return 0;
            var normal=Perp(Unit(Sub(b,a)));
            foreach(var s in new[]{-1,1})
            {
                var p=Add(e.Center,Scale(normal,s*e.Radius));
                if(IsOnArc(e,p))best=Math.Min(best,PointSegment(p,a,b));
            }
            return best;
        }
        internal static bool ExactInside(List<PathEdge> edges,double x,double y,double clearance)
        {
            // Avoid horizontal ray precisely through vertices/tangent extrema.
            // A perturbation less than known boundary distance cannot change containment.
            double delta=Math.Min(clearance/8,.0001);bool suitable=false;
            for(int i=1;i<=16;i++)
            {
                double test=y+delta*i/16; suitable=true;
                foreach(var e in edges)
                    if(Math.Abs(test-e.Start[1])<1e-10||Math.Abs(test-e.End[1])<1e-10||
                       (e.Center!=null&&(Math.Abs(test-e.Center[1]-e.Radius)<1e-10||Math.Abs(test-e.Center[1]+e.Radius)<1e-10)))
                    {suitable=false;break;}
                if(suitable){y=test;break;}
            }
            if(!suitable)return false;
            bool inside=false;
            foreach(var e in edges)
            {
                if(e.Center==null)
                {
                    var a=e.Start;var b=e.End;
                    if((a[1]>y)!=(b[1]>y)&&x<(b[0]-a[0])*(y-a[1])/(b[1]-a[1])+a[0])inside=!inside;
                }
                else
                {
                    double dy=y-e.Center[1];if(Math.Abs(dy)>=e.Radius)continue;
                    double dx=Math.Sqrt(e.Radius*e.Radius-dy*dy);
                    foreach(var xx in new[]{e.Center[0]-dx,e.Center[0]+dx})
                        if(xx>x&&IsOnArc(e,new[]{xx,y}))inside=!inside;
                }
            }
            return inside;
        }

        internal static bool TryExactPathOutline(string raw,double thickness,out List<PathEdge> outline)
        {
            outline=new List<PathEdge>();
            if(!(thickness>=2&&thickness<=1e6)||!TryReadPathEdges(raw,out var path)||
                !TryOffsetSide(path,thickness/2,out var left)||!TryOffsetSide(path,-thickness/2,out var right))return false;
            outline.AddRange(left);
            outline.Add(new PathEdge(left[left.Count-1].End,right[right.Count-1].End));
            for(int i=right.Count-1;i>=0;i--)outline.Add(right[i].Reverse());
            outline.Add(new PathEdge(right[0].Start,left[0].Start));
            return ExactArea(outline)>1e-6;
        }

        // Deterministic center-aligned path envelope, matching the native
        // non-corrugated miter rule. A valid footprint must be one simple polygon.
        internal static bool TryPathFootprint(string raw,double thickness,out List<double[]> footprint)
        {
            footprint=new List<double[]>();
            if((raw??string.Empty).Contains("A:")&&!TryExactPathOutline(raw,thickness,out _))return false;
            if(!TryReadOutline(raw,out var path)||thickness<2||thickness>1e6||
                double.IsNaN(thickness)||double.IsInfinity(thickness))return false;
            int n=path.Count;var left=new List<double[]>();var right=new List<double[]>();
            var normals=new List<double[]>();
            for(int i=0;i<n-1;i++)
            {
                var a=path[i];var b=path[i+1];double l=Distance(a,b);
                if(l<=.5)return false;
                normals.Add(new[]{-(b[1]-a[1])/l,(b[0]-a[0])/l});
            }
            for(int i=0;i<n;i++)
            {
                double[] v;double m=1;
                if(i==0)v=normals[0];else if(i==n-1)v=normals[n-2];
                else
                {
                    var a=normals[i-1];var b=normals[i];double x=a[0]+b[0],y=a[1]+b[1],l=Math.Sqrt(x*x+y*y);
                    if(l<1e-4)return false;
                    v=new[]{x/l,y/l};double den=v[0]*a[0]+v[1]*a[1];
                    if(den<=.5)return false; // reject rather than clip the miter
                    m=1/den;
                }
                var p=path[i];left.Add(new[]{p[0]+v[0]*m*thickness/2,p[1]+v[1]*m*thickness/2});
                right.Add(new[]{p[0]-v[0]*m*thickness/2,p[1]-v[1]*m*thickness/2});
            }
            footprint.AddRange(left);right.Reverse();footprint.AddRange(right);
            double area=0;
            for(int i=0;i<footprint.Count;i++)
            {
                var a=footprint[i];var b=footprint[(i+1)%footprint.Count];area+=a[0]*b[1]-b[0]*a[1];
                for(int j=i+2;j<footprint.Count;j++)
                {
                    if(i==0&&j==footprint.Count-1)continue;
                    if(SegmentDistance(a,b,footprint[j],footprint[(j+1)%footprint.Count])<=1e-8)return false;
                }
            }
            return Math.Abs(area)>1e-6;
        }
        internal static bool TryRead(string value,out List<double[]> holes)
        {
            holes=new List<double[]>();
            if(value==null||value.IndexOf('|')<0)return true;
            string[] regions=value.Split('|');
            if(regions.Length!=2||value.Length>250||!TryReadOutline(value,out var pts)||pts.Count<3)return false;
            bool curved=regions[0].Contains("A:");
            List<PathEdge> exact=null;
            if(curved&&!TryExactPolygonOutline(value,out exact,out _,out _))return false;
            var candidates=new List<double[]>();
            bool grid=regions[1].StartsWith("G:",StringComparison.Ordinal);
            bool slotGrid=regions[1].StartsWith("J:",StringComparison.Ordinal);
            // R: x,y,d,dx,dy,n encodes a regularly pitched row in the local plane.
            // Same exact source diameter and coordinates as an expanded C: list.
            if(regions[1].StartsWith("C:",StringComparison.Ordinal))
            {
                foreach(string row in regions[1].Substring(2).Split(';'))
                {
                    if(!Parse(row,3,out var h))return false;
                    candidates.Add(h);
                }
            }
            else if(regions[1].StartsWith("R:",StringComparison.Ordinal))
            {
                if(!Parse(regions[1].Substring(2),6,out var row) || row[5] != Math.Truncate(row[5]) || row[5]<1 || row[5]>128)return false;
                for(int i=0;i<(int)row[5];i++)candidates.Add(new[]{row[0]+i*row[3],row[1]+i*row[4],row[2]});
            }
            // G: x0,y0,d,px,py,nx,ny; axis aligned positive pitch, up to 256.
            // Validate analytic pitch separation once; each expanded hole must still
            // pass the exact same containment test as a single explicit hole.
            else if(grid)
            {
                // A bounded list of independent rectangular sub-grids supports
                // actual mixed cable openings and repeated perimeter fixing holes.
                // The same geometric overlap check applies between every sub-grid.
                foreach(string row in regions[1].Substring(2).Split(';'))
                {
                    if(!Parse(row,7,out var g)||g[2]<=0||g[3]<=g[2]+1e-7||g[4]<=g[2]+1e-7||
                        g[5]!=Math.Truncate(g[5])||g[6]!=Math.Truncate(g[6])||
                        g[5]<1||g[6]<1||g[5]>256||g[6]>256||candidates.Count+g[5]*g[6]>256)return false;
                    for(int j=0;j<(int)g[6];j++)
                        for(int i=0;i<(int)g[5];i++)
                            candidates.Add(new[]{g[0]+i*g[3],g[1]+j*g[4],g[2]});
                }
            }
            else if(slotGrid)
            {
                foreach(string row in regions[1].Substring(2).Split(';'))
                {
                    if(!Parse(row,9,out var g)||g[2]<.1||g[3]<=g[2]||g[3]>10000||Math.Abs(g[4])>360||
                        g[5]<=0||g[6]<=0||g[7]!=Math.Truncate(g[7])||g[8]!=Math.Truncate(g[8])||
                        g[7]<1||g[8]<1||g[7]>256||g[8]>256||candidates.Count+g[7]*g[8]>256)return false;
                    for(int j=0;j<(int)g[8];j++)
                        for(int i=0;i<(int)g[7];i++)
                            candidates.Add(new[]{g[0]+i*g[5],g[1]+j*g[6],g[2],g[3],g[4]});
                }
            }
            else if(regions[1].StartsWith("S:",StringComparison.Ordinal)||regions[1].StartsWith("M:",StringComparison.Ordinal))
            {
                bool mixed=regions[1].StartsWith("M:",StringComparison.Ordinal);
                foreach(string row in regions[1].Substring(2).Split(';'))
                {
                    if(mixed&&Parse(row,3,out var circle)){candidates.Add(circle);continue;}
                    if(!Parse(row,5,out var h)||h[3]<=h[2]||Math.Abs(h[4])>360||h[2]<.1||h[3]>10000)return false;
                    candidates.Add(h);
                }
            }
            else return false;
            if(candidates.Count<1||candidates.Count>((grid||slotGrid)?256:128))return false;
            foreach(var hole in candidates)
            {
                if(hole[2]<=0||Math.Abs(hole[0])>1e6||Math.Abs(hole[1])>1e6)return false;
                double x=hole[0],y=hole[1],r=hole[2]/2;
                Capsule(hole,out var sa,out var sb);
                bool inside=false;
                if(curved)
                {
                    double clearance=double.PositiveInfinity;
                    foreach(var edge in exact)clearance=Math.Min(clearance,SegmentArcDistance(sa,sb,edge));
                    if(clearance<=r+CurveTol||!ExactInside(exact,x,y,clearance))return false;
                    inside=true;
                }
                for(int i=0;!curved&&i<pts.Count;i++)
                {
                    var a=pts[i];var b=pts[(i+1)%pts.Count];double dx=b[0]-a[0],dy=b[1]-a[1],len2=dx*dx+dy*dy;
                    if(len2<=0||SegmentDistance(sa,sb,a,b)<=r+1e-7)return false;
                    if((a[1]>y)!=(b[1]>y)&&x<(b[0]-a[0])*(y-a[1])/(b[1]-a[1])+a[0])inside=!inside;
                }
                if(!inside)return false;
                if(!grid||regions[1].Contains(";"))foreach(var old in holes)
                {
                    Capsule(old,out var oa,out var ob);
                    if(SegmentDistance(sa,sb,oa,ob)<=r+old[2]/2+1e-7)return false;
                }
                holes.Add(hole);
            }
            return true;
        }
    }
}
