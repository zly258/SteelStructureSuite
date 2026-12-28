import math,json,tempfile,unittest
from pathlib import Path
from workbench import curved_polygon,dsl
from workbench.geometry import circle,transformed,vec
RAW="0,0;A:80,0,20,180,-180;160,0;160,120;0,120"
HOLES="|M:35,40,12;105,65,14,36,25"
class CurvedPolygon(unittest.TestCase):
    def build(self,raw,orient):
        doc={"dslVersion":"1.0.0","structures":[{"id":"P","structureType":"SteelPlate","placement":{"mode":"world","origin":[0,0,0]},
             "geometry":{"span":160,"length":120,"height":120,"plateThicknessMm":10},
             "options":{"baseType":"None","plateShapeMode":"Polygon","plateOrientation":orient,"plateContourSerialized":raw}}]}
        with tempfile.TemporaryDirectory() as t:
            p=Path(t)/"p.dsl.json";p.write_text(json.dumps(doc))
            return dsl.build_file(p).parts[0].solid
    def test_exact_curve_and_actual_pierced_mesh(self):
        e=curved_polygon.parse(RAW)
        self.assertAlmostEqual(curved_polygon.area(e),160*120-200*math.pi,places=7)
        exact=(160*120-math.pi*(200+36+49)-14*22)*10
        for orientation in ("Horizontal","Vertical"):
            s=self.build(RAW+HOLES,orientation)
            self.assertEqual(len(s.decompose()),1);self.assertAlmostEqual(s.volume(),exact,delta=4)
            for x,y,r in ((35,40,5.8),(105,65,6.8),(115,65+10*math.tan(math.radians(25)),6.0),(80,10,3)):
                probe=circle(r,128).extrude(12).translate((x,y,-1))
                if orientation=="Vertical":probe=transformed(probe.translate((0,0,-5)),vec((0,0,0)),(1,0,0),(0,0,1),(0,-1,0))
                self.assertLess((probe^s).volume(),.001)
    def test_shared_angular_lattice_actual_cylindrical_mating_face(self):
        from workbench.geometry import Section,member,frame,circular_stock_segments
        R=70.;angle=math.degrees(math.atan2(-20,-math.sqrt(R*R-400)))%360
        raw=f"-110,-20;A:0,0,70,{angle:.12g},{90-angle:.12g};0,155;-110,90"
        doc={"dslVersion":"1.0.0","structures":[{"id":"H","structureType":"LinearSteelMember","placement":{"mode":"world","origin":[-250,0,0]},
           "geometry":{"span":500},"sections":{"columnSection":"P140x6"},"options":{"baseType":"None","sectionRollDeg":-90}},
          {"id":"P","structureType":"SteelPlate","placement":{"mode":"world","origin":[0,0,0],"rotationDeg":90},
           "geometry":{"span":110,"length":175,"height":175,"plateThicknessMm":15},
           "options":{"baseType":"None","plateShapeMode":"Polygon","plateOrientation":"Vertical","plateContourSerialized":raw}}]}
        with tempfile.TemporaryDirectory() as t:
            p=Path(t)/"full.dsl.json";p.write_text(json.dumps(doc));m=dsl.build_file(p)
        host,plate=[x.solid for x in m.parts]
        self.assertLess((host^plate).volume(),.001)
        a,b=vec((-250,0,0)),vec((250,0,0));x,y,z=frame(a,b,vec((0,1,0)));n=circular_stock_segments(R)
        areas=[]
        for eps in (.02,.01):
            rim=transformed((circle(R+eps,n)-circle(R,n)).extrude(500),a,x,y,z)
            areas.append((plate^rim).volume()/eps)
        analytic=R*math.radians(angle-90)*15
        self.assertGreater(min(areas),analytic*.98)
        self.assertAlmostEqual(areas[0],areas[1],delta=analytic*.003)
        self.assertLess(n,400)
        print("Synthetic actual contact",areas,"expected curved area",analytic,"segments",n)
    def test_circle_and_tangencies(self):
        e=curved_polygon.parse("A:0,0,60,0,180;A:0,0,60,180,180")
        self.assertAlmostEqual(curved_polygon.area(e),math.pi*3600,places=7)
        for raw in ("0,0;A:80,0,20,180,-180;160,0;160,20;0,20","0,0;A:80,0,20,180,-180;160,0;160,120;80,10;0,120","A:0,0,60,0,180;A:0,0,60,180,-180"):
            with self.assertRaises(ValueError):self.build(raw,"Horizontal")
        for holes in ("|C:80,30,20","|S:80,30,20,40,0","|C:80,10,4"):
            with self.assertRaises(ValueError):self.build(RAW+holes,"Horizontal")
