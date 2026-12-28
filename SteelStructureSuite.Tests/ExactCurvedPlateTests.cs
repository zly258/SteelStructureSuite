using System;
using System.Linq;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class ExactCurvedPlateTests
    {
        [Theory]
        [InlineData("241.3,-26.956582;A:0,349.25,409.575,-53.90348,287.806959;-241.3,-26.956582",409.575,287.806959)]
        [InlineData("241.3,-27.721052;A:0,349.25,358.775,-47.734551,275.469102;-241.3,-27.721052",358.775,275.469102)]
        [InlineData("419.1,708.025;A:0,349.25,358.775,90,137.734551;-241.3,-26.927302",358.775,137.734551)]
        public void Real149AHoopHasExactlyTwoArcFacesAndSixLineEdges(string path,double radius,double sweep)
        {
            Assert.True(PlateContourHoles.TryExactPathOutline(path,6.35,out var edges));
            Assert.Equal(8,edges.Count);
            var arcs=edges.Where(x=>x.Center!=null).ToArray();
            Assert.Equal(2,arcs.Length);
            Assert.Equal(radius-3.175,arcs[0].Radius,6);
            Assert.Equal(radius+3.175,arcs[1].Radius,6);
            Assert.Equal(sweep>180,Math.Abs(arcs[0].Bulge)>1);
            Assert.Equal(sweep>180,Math.Abs(arcs[1].Bulge)>1);
            Assert.True(PlateContourHoles.TryPathLength(path,out var length));
            Assert.InRange(PlateContourHoles.ExactArea(edges)/(length*6.35),.999,1.001);
            for(int i=0;i<edges.Count;i++)Assert.Equal(edges[i].End,edges[(i+1)%edges.Count].Start);
            Assert.True(PlateContourHoles.TryPathFootprint(path,6.35,out var sampled));
            double area=0;
            for(int i=0;i<sampled.Count;i++)
            {
                var a=sampled[i];var b=sampled[(i+1)%sampled.Count];
                area+=a[0]*b[1]-b[0]*a[1];
            }
            double actual=PlateContourHoles.ExactArea(edges);
            Assert.InRange(Math.Abs(Math.Abs(area)/2-actual)/actual,0,.0002);
            // Independent analytic extrema: only cardinal circle points whose
            // relative angle lies on the oriented arc can change the bounds.
            var extrema=edges.SelectMany(e=>new[]{e.Start,e.End}).ToList();
            foreach(var e in arcs)
            {
                double start=Math.Atan2(e.Start[1]-e.Center[1],e.Start[0]-e.Center[0]);
                for(int k=0;k<4;k++)
                {
                    double angle=k*Math.PI/2;
                    double d=(Math.Sign(e.Sweep)*(angle-start)+4*Math.PI)%(2*Math.PI);
                    if(d<=Math.Abs(e.Sweep))extrema.Add(new[]{e.Center[0]+e.Radius*Math.Cos(angle),e.Center[1]+e.Radius*Math.Sin(angle)});
                }
            }
            for(int k=0;k<2;k++)
            {
                Assert.InRange(Math.Abs(sampled.Min(p=>p[k])-extrema.Min(p=>p[k])),0,.06);
                Assert.InRange(Math.Abs(sampled.Max(p=>p[k])-extrema.Max(p=>p[k])),0,.06);
            }

        }
        [Theory]
        [InlineData("A:0,0,100,0,270")]
        [InlineData("A:0,0,100,0,-270")]
        public void PureMajorArcIsExactAnnularSector(string path)
        {
            Assert.True(PlateContourHoles.TryExactPathOutline(path,10,out var edges));
            Assert.Equal(4,edges.Count);
            Assert.Equal(100*10*1.5*Math.PI,PlateContourHoles.ExactArea(edges),7);
        }
        [Theory]
        [InlineData(14,14)]
        [InlineData(14,32)]
        public void ExactFaceHoleHasAnalyticArea(double width,double length)
        {
            var hole=new[]{23.0,37.0,width,length,33.0};
            var edges=PlateContourHoles.ExactHoleOutline(hole);
            Assert.Equal(4,edges.Count);
            Assert.Equal(PlateContourHoles.HoleArea(hole),PlateContourHoles.ExactArea(edges),8);
        }
        [Fact]
        public void OffsetRadiusCollapseFails()
        {
            Assert.False(PlateContourHoles.TryExactPathOutline("A:0,0,2,0,90",6,out _));
        }
    }
}
