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
        // Deterministic center-aligned path envelope, matching the native
        // non-corrugated miter rule. A valid footprint must be one simple polygon.
        internal static bool TryPathFootprint(string raw,double thickness,out List<double[]> footprint)
        {
            footprint=new List<double[]>();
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
            var candidates=new List<double[]>();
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
            else if(regions[1].StartsWith("S:",StringComparison.Ordinal))
            {
                foreach(string row in regions[1].Substring(2).Split(';'))
                {
                    if(!Parse(row,5,out var h)||h[3]<=h[2]||Math.Abs(h[4])>360||h[2]<.1||h[3]>10000)return false;
                    candidates.Add(h);
                }
            }
            else return false;
            if(candidates.Count<1||candidates.Count>128)return false;
            foreach(var hole in candidates)
            {
                if(hole[2]<=0||Math.Abs(hole[0])>1e6||Math.Abs(hole[1])>1e6)return false;
                double x=hole[0],y=hole[1],r=hole[2]/2;
                Capsule(hole,out var sa,out var sb);
                bool inside=false;
                for(int i=0;i<pts.Count;i++)
                {
                    var a=pts[i];var b=pts[(i+1)%pts.Count];double dx=b[0]-a[0],dy=b[1]-a[1],len2=dx*dx+dy*dy;
                    if(len2<=0||SegmentDistance(sa,sb,a,b)<=r+1e-7)return false;
                    if((a[1]>y)!=(b[1]>y)&&x<(b[0]-a[0])*(y-a[1])/(b[1]-a[1])+a[0])inside=!inside;
                }
                if(!inside)return false;
                foreach(var old in holes)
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
