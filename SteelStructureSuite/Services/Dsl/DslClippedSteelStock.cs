// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
namespace SteelStructureSuite.Services.Dsl
{
    public sealed class CreateClippedSteelStockOp:IModelingIrOp
    {
        public string OpId{get;set;}
        public ModelingIrOpKind Kind=>ModelingIrOpKind.CreateClippedSteelStock;
        public string SourceNodeId{get;set;}
        public IReadOnlyList<string> DependsOn{get;set;}=new List<string>();
        public DslStructureSpec Source{get;set;}
        public SectionProfile Section{get;set;}
        public double BeforeClipVolumeMm3{get;set;}
    }
    /// <summary>Actual catalogued linear stock plus source-defined machining and retained planes.
    /// The plane coordinates are before the independent world placement (local builder XYZ).</summary>
    public static class DslClippedSteelStock
    {
        public const string Type="ClippedSteelStock";
        private static bool Num(double v,double lo,double hi)=>!double.IsNaN(v)&&!double.IsInfinity(v)&&v>=lo&&v<=hi;
        private static bool Vec(List<double> v,double limit)=>v!=null&&v.Count==3&&v.All(q=>Num(q,-limit,limit));
        private static double Dot(IList<double>a,IList<double>b)=>a.Zip(b,(x,y)=>x*y).Sum();
        private static double[] Add(IList<double>a,IList<double>b)=>a.Zip(b,(x,y)=>x+y).ToArray();
        private static double[] Sub(IList<double>a,IList<double>b)=>a.Zip(b,(x,y)=>x-y).ToArray();
        private static double[] Scale(IList<double> a,double t)=>a.Select(x=>x*t).ToArray();
        private static double[] Cross(IList<double>a,IList<double>b)=>new[]{a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]};
        private static double Norm(IList<double> a)=>Math.Sqrt(Dot(a,a));
        private static double[] Unit(IList<double>a)=>Scale(a,1/Norm(a));
        public static CreateClippedSteelStockOp Plan(DslStructureSpec node)
        {
            var s=node?.ClippedSteelStock;var p=node?.Placement;
            if(node==null||node.StructureType!=Type||s==null||p==null||p.Mode!="world"||!Vec(p.Origin,1e8)||
                !Num(p.RotationDeg.GetValueOrDefault(),-360,360)||node.DecomposeToMembers==true||
                node.Geometry!=null||node.Sections!=null||node.Options!=null||node.Engineering!=null||
                node.ProfileExtrusion!=null||node.ProfileRevolution!=null||node.SphericalCap!=null||node.EllipsoidalHead!=null||node.SphericalJoint!=null||node.WeldedGratingPanel!=null||node.CircularTubePath!=null||
                string.IsNullOrWhiteSpace(node.Material)||string.IsNullOrWhiteSpace(s.Role)||string.IsNullOrWhiteSpace(s.Section))
                throw new ArgumentException("Explicit ClippedSteelStock source catalog/geometry only.");
            var section=SectionCatalogService.TryFindByName(s.Section);
            if(section==null||section.Shape!=SectionShapeType.Channel)
                throw new ArgumentException("ClippedSteelStock first scope accepts actual catalogued single Channel stock only.");
            if(!Num(s.SpanMm,50,1e6)||!s.DeltaZMm.HasValue||!Num(s.DeltaZMm.Value,-1e6,1e6)||!s.SectionRollDeg.HasValue||
                !Num(s.SectionRollDeg.Value,-360,360)||s.MemberMachining==null||s.MemberMachining.Length>16384||
                s.MemberMachining.Split(';').Any(t=>t.StartsWith("F,",StringComparison.Ordinal)||t.StartsWith("N,",StringComparison.Ordinal))||
                s.ClipPlanes==null||s.ClipPlanes.Count<1||s.ClipPlanes.Count>8)
                throw new ArgumentException("Explicit projected span/rise/roll, closed machining and 1..8 retained planes required.");
            var end=new[]{s.SpanMm,0,s.DeltaZMm.Value};double length=Norm(end);
            var z=Unit(end);var preferred=Math.Abs(z[2])>.99999?new[]{1d,0,0}:new[]{0d,0,1};
            var x0=Unit(Sub(preferred,Scale(z,Dot(preferred,z))));var y0=Cross(z,x0);
            double roll=s.SectionRollDeg.Value*Math.PI/180;
            var x=Add(Scale(x0,Math.Cos(roll)),Scale(y0,Math.Sin(roll)));var y=Cross(z,x);
            if(!MemberMachiningGeometry.TryPlan(s.MemberMachining,section,length,0,0,0,0,out var features,out var error))
                throw new ArgumentException(error);
            var seen=new List<(List<double> N,double H)>();
            for(int pi=0;pi<s.ClipPlanes.Count;pi++)
            {
                var plane=s.ClipPlanes[pi];
                if(plane==null||!Vec(plane.Point,1e7))
                    throw new DslFieldException($"clippedSteelStock.clipPlanes[{pi}].point","Finite retained plane point required.");
                plane.Normal=DslVectorMath.NormalizeUnit(plane.Normal,$"clippedSteelStock.clipPlanes[{pi}].normal");
                var n=plane.Normal;double h=Dot(n,plane.Point);
                if(seen.Any(a=>Norm(Sub(a.N,n))<1e-9&&Math.Abs(h-a.H)<1e-7))throw new ArgumentException("Duplicate retained plane.");
                seen.Add((n,h));
                // Channel sections have genuine outer rectangular corners.
                double extent=Math.Abs(Dot(n,x))*section.H/2+Math.Abs(Dot(n,y))*section.B/2;
                double axial=Dot(n,end),lo=Math.Min(0,axial)-extent,hi=Math.Max(0,axial)+extent;
                if(h<=lo+.001||h>=hi-.001)throw new ArgumentException("Retained plane cannot actually clip stock.");
                foreach(var f in features)
                {
                    var transverse=f.NormalAlongX?y:x;var leaf=f.NormalAlongX?x:y;
                    var center=Add(Add(Scale(z,f.Station),Scale(transverse,f.Offset)),Scale(leaf,f.NormalCenter));
                    double depth=f.CutterLength>0?f.CutterLength:f.Thickness+.2;
                    double margin=Dot(Sub(center,plane.Point),n)-Math.Abs(Dot(n,z))*f.AxialHalfExtent-
                        Math.Abs(Dot(n,transverse))*f.TransverseHalfExtent-Math.Abs(Dot(n,leaf))*depth/2;
                    if(margin<=.05)throw new ArgumentException("Retained plane intersects an actual machining cutter or its required clearance.");
                }
            }
            double net=section.GetAreaMm2()*length-features.Sum(f=>f.RemovedVolume);
            if(!Num(net,.001,1e18))throw new ArgumentException("Invalid analytic drilled stock volume.");
            return new CreateClippedSteelStockOp{OpId="OP-CLIPPED-STOCK-"+node.Id,SourceNodeId=node.Id,Source=node,Section=section,BeforeClipVolumeMm3=net};
        }
    }
}
