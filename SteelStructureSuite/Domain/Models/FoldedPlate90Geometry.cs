using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>Strict 90° single bend: one constant axial interval, two separately shaped flat wings.
    /// Coordinates: (u,s) = axial station along local Y and reach away from tangent.
    /// Local A: (-radius,u,-s); B: (s,u,+radius); bend: X&lt;0,Z&gt;0.
    /// A/B outline start with the identical full tangent edge 0,0;L,0.
    /// The compact text is bounded by the existing single Xrecord text slot.</summary>
    internal sealed class FoldedPlate90Geometry
    {
        internal double Radius, Thickness, AxisLength, Rx, Ry, Rz;
        internal List<double[]> A, B, HolesA, HolesB;
        internal double OuterRadius => Radius + Thickness;
        internal double MidRadius => Radius + Thickness / 2;
        internal double AreaA => Area(A) - HolesA.Sum(PlateContourHoles.HoleArea);
        internal double AreaB => Area(B) - HolesB.Sum(PlateContourHoles.HoleArea);
        internal double BendCrossArea => Math.PI * Thickness * (2 * Radius + Thickness) / 4;
        internal double Volume => Thickness * (AreaA + AreaB) + BendCrossArea * AxisLength;
        internal double SurfaceArea => 2*(AreaA+AreaB)+Thickness*(Perimeter(A)+Perimeter(B)-2*AxisLength+HolesA.Concat(HolesB).Sum(h=>Math.PI*h[2]))
            + Math.PI*(Radius+OuterRadius)*AxisLength/2 + 2*BendCrossArea;
        internal static bool IsFold(string raw) => (raw ?? "").StartsWith("B90:", StringComparison.Ordinal);
        private static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
        private static bool Parse(string s,int n,out double[] vs)
        {
            var tok=s.Split(',');vs=new double[n];
            if(tok.Length!=n)return false;
            for(int i=0;i<n;i++)if(!double.TryParse(tok[i],NumberStyles.Float,CultureInfo.InvariantCulture,out vs[i])||
                !Finite(vs[i])||Math.Abs(vs[i])>1e6)return false;
            return true;
        }
        private static double Area(List<double[]> ps)
        {
            double area=0;
            for(int i=0;i<ps.Count;i++) {var a=ps[i];var b=ps[(i+1)%ps.Count];area+=a[0]*b[1]-b[0]*a[1];}
            return Math.Abs(area)/2;
        }
        private static double Perimeter(List<double[]> ps)
        {
            double n=0;for(int i=0;i<ps.Count;i++)n+=Dist(ps[i],ps[(i+1)%ps.Count]);return n;
        }
        private static double Dist(double[] a,double[] b)
        {double x=a[0]-b[0],y=a[1]-b[1];return Math.Sqrt(x*x+y*y);}
        private static double Cross(double[] a,double[] b,double[] c)=>(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]);
        private static bool On(double[] a,double[] b,double[] c)=>Math.Abs(Cross(a,b,c))<=1e-9&&
            c[0]>=Math.Min(a[0],b[0])-1e-9&&c[0]<=Math.Max(a[0],b[0])+1e-9&&c[1]>=Math.Min(a[1],b[1])-1e-9&&c[1]<=Math.Max(a[1],b[1])+1e-9;
        private static bool Wing(string raw,double length,out List<double[]> pts)
        {
            pts=new List<double[]>();
            foreach(var row in raw.Split(';'))
            {
                if(!Parse(row,2,out var q))return false;
                pts.Add(q);
            }
            if(pts.Count<3||pts.Count>48||pts[0][0]!=0||pts[0][1]!=0||
                pts[1][0]!=length||pts[1][1]!=0)return false;
            for(int i=2;i<pts.Count;i++)if(pts[i][0]<0||pts[i][0]>length||pts[i][1]<.1)return false;
            for(int i=0;i<pts.Count;i++)
            {
                var a=pts[i];var b=pts[(i+1)%pts.Count];var c0=pts[(i+2)%pts.Count];
                if(Dist(a,b)<.1||Math.Abs(Cross(a,b,c0))<=1e-9)return false;
                for(int j=i+2;j<pts.Count;j++)
                {
                    if(i==0&&j==pts.Count-1)continue;
                    var c=pts[j];var d=pts[(j+1)%pts.Count];
                    if((Cross(a,b,c)*Cross(a,b,d)<0&&Cross(c,d,a)*Cross(c,d,b)<0)||
                        On(a,b,c)||On(a,b,d)||On(c,d,a)||On(c,d,b))return false;
                }
            }
            return Area(pts)>.01;
        }
        internal static bool TryParse(string raw,double thickness,double length,out FoldedPlate90Geometry p)
        {
            p=null;
            if(!IsFold(raw)||raw.Length>250||!Finite(thickness)||thickness<2||thickness>1e4||
                !Finite(length)||length<10||length>1e6)return false;
            var reg=raw.Split('|');
            if(reg.Length<3||reg.Length>5||!Parse(reg[0].Substring(4),4,out var head)||
                head[0]<.1||head[0]+thickness>1e5||Math.Abs(head[1])>360||Math.Abs(head[2])>360||Math.Abs(head[3])>360||
                !reg[1].StartsWith("A:",StringComparison.Ordinal)||!reg[2].StartsWith("B:",StringComparison.Ordinal)||
                !Wing(reg[1].Substring(2),length,out var a)||!Wing(reg[2].Substring(2),length,out var b))return false;
            var ha=new List<double[]>();var hb=new List<double[]>();bool seenA=false,seenB=false;
            for(int i=3;i<reg.Length;i++)
            {
                bool aa=reg[i].StartsWith("HA:",StringComparison.Ordinal);
                if((!aa&&!reg[i].StartsWith("HB:",StringComparison.Ordinal))||(aa?seenA:seenB))return false;
                if(!PlateContourHoles.TryRead((aa?reg[1]:reg[2]).Substring(2)+"|C:"+reg[i].Substring(3),out var holes)||
                    holes.Any(h=>h[2]<.1))return false;
                if(aa){ha=holes;seenA=true;}else{hb=holes;seenB=true;}
            }
            p=new FoldedPlate90Geometry{Radius=head[0],Thickness=thickness,AxisLength=length,Rx=head[1],Ry=head[2],Rz=head[3],A=a,B=b,HolesA=ha,HolesB=hb};
            return p.AreaA>0&&p.AreaB>0&&Finite(p.Volume)&&p.Volume>0&&Finite(p.SurfaceArea)&&p.SurfaceArea>0;
        }
        internal static bool TryParseDefinition(string raw,double thickness,out FoldedPlate90Geometry f)
        {
            f=null;
            if(!IsFold(raw))return false;
            var pieces=raw.Split('|');
            if(pieces.Length<3||!pieces[1].StartsWith("A:",StringComparison.Ordinal))return false;
            var pts=pieces[1].Substring(2).Split(';');
            return pts.Length>=3&&Parse(pts[1],2,out var p)&&TryParse(raw,thickness,p[0],out f);
        }
        internal List<PlateContourHoles.PathEdge> BendEdges()
        {
            double ri=Radius,ro=OuterRadius;var z=new[]{0.0,0.0};
            var a=new[]{0.0,ro};var b=new[]{-ro,0.0};var c=new[]{-ri,0.0};var d=new[]{0.0,ri};
            return new List<PlateContourHoles.PathEdge>{new PlateContourHoles.PathEdge(a,b,z,Math.PI/2),
                new PlateContourHoles.PathEdge(b,c),new PlateContourHoles.PathEdge(c,d,z,-Math.PI/2),new PlateContourHoles.PathEdge(d,a)};
        }
        // Right-handed active Rx then Ry then Rz about the local bend centre.
        internal double[] Rotate(double x,double y,double z)
        {
            double a=Rx*Math.PI/180,b=Ry*Math.PI/180,c=Rz*Math.PI/180;
            double yy=y*Math.Cos(a)-z*Math.Sin(a),zz=y*Math.Sin(a)+z*Math.Cos(a);
            double xx=x*Math.Cos(b)+zz*Math.Sin(b);z=-x*Math.Sin(b)+zz*Math.Cos(b);
            return new[]{xx*Math.Cos(c)-yy*Math.Sin(c),xx*Math.Sin(c)+yy*Math.Cos(c),z};
        }
        internal double[] WingPoint(bool a,double[] uv,double radius)=>a?Rotate(-radius,uv[0],-uv[1]):Rotate(uv[1],uv[0],radius);
        // Display-only samples; never used for the ACIS manufactured body.
        internal IEnumerable<Tuple<double[],double[]>> WireSegments()
        {
            foreach(bool a in new[]{true,false})
            {
                var ws=a?A:B;var hs=a?HolesA:HolesB;
                for(int i=0;i<ws.Count;i++)
                {
                    var u=ws[i];var v=ws[(i+1)%ws.Count];
                    foreach(double r in new[]{Radius,OuterRadius})yield return Tuple.Create(WingPoint(a,u,r),WingPoint(a,v,r));
                    yield return Tuple.Create(WingPoint(a,u,Radius),WingPoint(a,u,OuterRadius));
                }
                foreach(var h in hs)
                    foreach(double r in new[]{Radius,OuterRadius})
                    {
                        int n=Math.Max(32,(int)Math.Ceiling(Math.PI/Math.Acos(1-Math.Min(.05,h[2]/4)/(h[2]/2))));
                        for(int i=0;i<n;i++)
                        {
                            double x=2*Math.PI*i/n,y=2*Math.PI*(i+1)/n;
                            yield return Tuple.Create(WingPoint(a,new[]{h[0]+h[2]/2*Math.Cos(x),h[1]+h[2]/2*Math.Sin(x)},r),
                                WingPoint(a,new[]{h[0]+h[2]/2*Math.Cos(y),h[1]+h[2]/2*Math.Sin(y)},r));
                        }
                    }
            }
            foreach(double u in new[]{0.0,AxisLength})
                foreach(double r in new[]{Radius,OuterRadius})
                {
                    int n=Math.Max(16,(int)Math.Ceiling(Math.PI/4/Math.Acos(1-Math.Min(.05,r/2)/r)));
                    for(int i=0;i<n;i++)
                    {double x=Math.PI/2+Math.PI*i/(2*n),y=Math.PI/2+Math.PI*(i+1)/(2*n);
                        yield return Tuple.Create(Rotate(r*Math.Cos(x),u,r*Math.Sin(x)),Rotate(r*Math.Cos(y),u,r*Math.Sin(y)));}
                }
        }

        internal string DisplayName => FormattableString.Invariant($"PL{Thickness:0.###} R{Radius:0.###} 90° bend L{AxisLength:0.###}");
    }
}
