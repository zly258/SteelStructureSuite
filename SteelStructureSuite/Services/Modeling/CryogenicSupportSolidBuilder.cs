using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Engineering;

namespace SteelStructureSuite.Services.Modeling
{
    internal static class CryogenicSupportSolidBuilder
    {
        // All components originate in one local X-axis frame. The legacy library
        // adapter rotates them to its Y-axis convention, preserving existing grips/data.
        internal static List<SteelStructureBuilder.SolidMemberPart> Build(CryogenicSupportGeometry g, bool legacyYAxis)
        {
            var parts = new List<SteelStructureBuilder.SolidMemberPart>();
            var rotation = legacyYAxis
                ? Matrix3d.Rotation(Math.PI / 2, Vector3d.ZAxis, Point3d.Origin)
                : Matrix3d.Identity;
            try
            {
                void Add(Solid3d solid, string role, string section, Point3d a, Point3d b, bool plate,
                    SteelStructureBuilder.ArcCurveMeta arc = null)
                {
                    if (solid == null) throw new InvalidOperationException("保冷管托创建失败：" + role);
                    try
                    {
                        if (!(solid.MassProperties.Volume > 0.0))
                            throw new InvalidOperationException("保冷管托无有效体积：" + role);
                        solid.TransformBy(rotation);
                        if (arc != null)
                        {
                            arc.Center = arc.Center.TransformBy(rotation);
                            arc.AxisNormal = arc.AxisNormal.TransformBy(rotation);
                            arc.ZeroAngleDir = arc.ZeroAngleDir.TransformBy(rotation);
                        }
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = solid, RoleName = role, SectionName = section, IsPlate = plate,
                            StartPt = a.TransformBy(rotation), EndPt = b.TransformBy(rotation), ArcMeta = arc
                        });
                    }
                    catch { solid.Dispose(); throw; }
                }

                void HalfShell(double x, double ri, double ro, double length, bool upper, string role)
                {
                    Point3d center = new Point3d(x, 0, g.CenterZ);
                    double start = upper ? 0 : Math.PI;
                    var solid = PipeSupportBuilder.CreateRevolvedRectArcSolid(center, Vector3d.XAxis,
                        Vector3d.YAxis, ri, ro-ri, length, start, Math.PI);
                    if (solid != null)
                    {
                        double expected = g.HalfShellVolume(ri,ro,length);
                        if (Math.Abs(solid.MassProperties.Volume-expected) > Math.Max(0.01,expected*1e-5))
                        {
                            solid.Dispose();
                            throw new InvalidOperationException("保冷管托半环体积不符：" + role);
                        }
                    }
                    Add(solid, role, $"R{ri:0.0}×t{ro-ri:0.0}×L{length:0}",
                        new Point3d(x-length/2,0,g.CenterZ), new Point3d(x+length/2,0,g.CenterZ), true,
                        new SteelStructureBuilder.ArcCurveMeta
                        {
                            Center = center, AxisNormal = Vector3d.XAxis, ZeroAngleDir = Vector3d.YAxis,
                            InnerRadius = ri, OuterRadius = ro, WidthAlongAxis = length,
                            StartAngleRad = start, SweepAngleRad = Math.PI
                        });
                }

                // Actual internal bore; no extra host-pipe solid.
                foreach (bool upper in new[] { true, false })
                {
                    HalfShell(0, g.PipeRadius, g.InsulationRadius, g.Length, upper,
                        upper ? "PIR上半保冷瓦" : "PIR下半保冷瓦");
                    HalfShell(0, g.InsulationRadius, g.JacketRadius, g.Length, upper,
                        upper ? "上半外护壳" : "下半外护壳");
                }
                Add(Box(0,0,g.PlateThickness/2,g.Length,g.BaseWidth,g.PlateThickness), "管托底板",
                    $"PL{g.PlateThickness:0}x{g.BaseWidth:0}x{g.Length:0}", Point3d.Origin,
                    new Point3d(0,0,g.PlateThickness), true);

                foreach (double x in new[] { -g.BandStation, g.BandStation })
                {
                    // The web is shaped to the OUTSIDE of the lower band; an exact
                    // cylindrical notch provides a full matching bearing/weld surface.
                    double stockH = g.WebTop - g.WebBottom + 2;
                    Solid3d web = Box(x,0,g.WebBottom+stockH/2,g.PlateThickness,2*g.WebHalfWidth,stockH);
                    try { SubtractChecked(web, Cylinder(x,0,g.CenterZ,g.BandRadius,g.PlateThickness+4,true)); }
                    catch { web.Dispose(); throw; }
                    Add(web, "弧口承重立板", $"PL{g.PlateThickness:0} (弧口)",
                        new Point3d(x,0,g.WebBottom), new Point3d(x,0,g.WebTop), true);

                    foreach (bool upper in new[] { true, false })
                    {
                        HalfShell(x, g.JacketRadius, g.BandRadius, g.BandWidth, upper,
                            upper ? "上半钢管夹" : "下半钢管夹");
                        foreach (int sign in new[] { -1, 1 })
                        {
                            double dz = (upper ? 1 : -1) * g.BandThickness/2;
                            Solid3d ear = Box(x, sign*(g.EarInner+g.EarOuter)/2, g.CenterZ+dz,
                                g.BandWidth, g.EarOuter-g.EarInner, g.BandThickness);
                            try
                            {
                                // Remove the curved steel-band stock overlap and drill the through hole.
                                SubtractChecked(ear, Cylinder(x,0,g.CenterZ,g.BandRadius,g.BandWidth+4,true));
                                SubtractChecked(ear, Cylinder(x,sign*g.BoltY,g.CenterZ+dz,g.HoleRadius,g.BandThickness+4,false));
                            }
                            catch { ear.Dispose(); throw; }
                            Add(ear, "带孔紧固耳板", $"PL{g.BandThickness:0.0} (孔Φ{2*g.HoleRadius:0})",
                                new Point3d(x,sign*g.EarOuter,g.CenterZ+dz-g.BandThickness/2),
                                new Point3d(x,sign*g.EarOuter,g.CenterZ+dz+g.BandThickness/2), true);
                        }
                    }
                    foreach (int sign in new[] { -1, 1 })
                    {
                        double y = sign*g.BoltY;
                        double z0 = g.CenterZ-g.BandThickness;
                        double z1 = z0+g.BoltShankLength;
                        Point3d from = new Point3d(x,y,z0), to = new Point3d(x,y,z1);
                        Add(Cylinder(x,y,(z0+z1)/2,g.BoltDiameter/2,z1-z0,false),
                            "紧固螺栓杆", $"M{g.BoltDiameter:0}", from,to,false);
                        double hz = z0-g.HeadHeight/2;
                        Add(Hex(x,y,hz,g.NutRadius,g.HeadHeight), "六角螺栓头", $"M{g.BoltDiameter:0}",
                            new Point3d(x,y,z0-g.HeadHeight),from,false);
                        double nz = g.CenterZ+g.BandThickness+g.NutHeight/2;
                        Solid3d nut = Hex(x,y,nz,g.NutRadius,g.NutHeight);
                        try { SubtractChecked(nut,Cylinder(x,y,nz,g.BoltDiameter/2,g.NutHeight+4,false)); }
                        catch { nut.Dispose(); throw; }
                        Add(nut,"六角螺母",$"M{g.BoltDiameter:0}",
                            new Point3d(x,y,nz-g.NutHeight/2),new Point3d(x,y,nz+g.NutHeight/2),false);
                    }
                }
                return parts;
            }
            catch
            {
                foreach (var p in parts) p.Solid.Dispose();
                throw;
            }
        }

        private static Solid3d Box(double x,double y,double z,double l,double w,double h)
        {
            var solid = new Solid3d();
            try
            {
                solid.SetDatabaseDefaults();
                solid.CreateBox(l,w,h);
                solid.TransformBy(Matrix3d.Displacement(new Vector3d(x,y,z)));
                return solid;
            }
            catch { solid.Dispose(); throw; }
        }

        private static Solid3d Cylinder(double x,double y,double z,double r,double h,bool alongX)
        {
            var solid = new Solid3d();
            try
            {
                solid.SetDatabaseDefaults();
                solid.CreateFrustum(h,r,r,r);
                if (alongX) solid.TransformBy(Matrix3d.Rotation(Math.PI/2,Vector3d.YAxis,Point3d.Origin));
                solid.TransformBy(Matrix3d.Displacement(new Vector3d(x,y,z)));
                return solid;
            }
            catch { solid.Dispose(); throw; }
        }

        private static Solid3d Hex(double x,double y,double z,double r,double h)
        {
            using (var poly = new Polyline(6))
            {
                poly.SetDatabaseDefaults();
                for (int i=0;i<6;i++)
                {
                    double a=i*Math.PI/3;
                    poly.AddVertexAt(i,new Point2d(r*Math.Cos(a),r*Math.Sin(a)),0,0,0);
                }
                poly.Closed=true;
                using (var curves = new DBObjectCollection { poly })
                using (var regions = Region.CreateFromCurves(curves))
                {
                    if (regions == null || regions.Count != 1) throw new InvalidOperationException("保冷管托六角件轮廓失败。");
                    using (var region = (Region)regions[0])
                    {
                        var solid=new Solid3d();
                        try
                        {
                            solid.SetDatabaseDefaults();
                            solid.Extrude(region,h,0);
                            solid.TransformBy(Matrix3d.Displacement(new Vector3d(x,y,z-h/2)));
                            return solid;
                        }
                        catch { solid.Dispose(); throw; }
                    }
                }
            }
        }

        private static void SubtractChecked(Solid3d solid,Solid3d cutter)
        {
            using (cutter)
            {
                double before = solid.MassProperties.Volume;
                solid.BooleanOperation(BooleanOperationType.BoolSubtract,cutter);
                double after = solid.MassProperties.Volume;
                if (!(after > 0 && before-after > 0.001))
                    throw new InvalidOperationException("保冷管托切除失败或未实际去除材料。");
            }
        }
    }
}
