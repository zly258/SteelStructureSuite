import json,math,tempfile,unittest
import numpy as np
from pathlib import Path
from workbench import machining,dsl
from workbench.geometry import Section,section,member,frame,vec,circle,transformed,circular_stock_segments
from workbench.engine import inspect_model

RAW="F,Start,140,1,2,0,1,2,.4;F,End,160,0,0,800,-1,1,-.6"
class Fishmouth(unittest.TestCase):
    def test_two_true_nonparallel_end_cope_contacts(self):
        sec=Section("branch","PipeTube",60,60,4,4)
        a=vec((30,45,50));b=a+vec((480,0,640))
        x,y,z=frame(a,b);preferred=x*.8+y*.6;x,y,z=frame(a,b,preferred)
        stock=member(sec,a,b,preferred)
        fs=machining.plan(RAW,sec,800)
        machined=machining.apply(stock,fs,a,b,preferred)
        self.assertEqual(len(machined.decompose()),1)
        self.assertAlmostEqual(stock.volume()-machined.volume(),sum(f.volume for f in fs),delta=sum(f.volume for f in fs)*.004)
        self.assertLess((machined-stock).volume(),.001)
        # Unmachined central core remains exactly unchanged (OD and wall).
        center=stock.trim_by_plane(z.tolist(),float((a+z*300)@z)).trim_by_plane((-z).tolist(),float(-(a+z*500)@z))
        self.assertLess((center-machined).volume(),.001)
        for f in fs:
            cx,cy,cz=f.cutter_center;dx,dy,dz=f.cutter_axis
            c=a+x*cx+y*cy+z*cz;d=x*dx+y*dy+z*dz
            host=Section("host","PipeTube",f.diameter,f.diameter,6,6)
            h1=c-d*(f.cutter_length/2+50);h2=c+d*(f.cutter_length/2+50)
            hs=member(host,h1,h2)
            self.assertLess((hs^machined).volume(),.001)
            tx,ty,tz=frame(h1,h2)
            R=f.diameter/2
            n=circular_stock_segments(R)
            areas=[]
            for eps in (.02,.01):
                rim=circle(R+eps,n)-circle(R,n)
                probe=transformed(rim.extrude(float(np.linalg.norm(h2-h1))),h1,tx,ty,tz)
                areas.append((probe^machined).volume()/eps)
            self.assertGreater(min(areas),1)
            self.assertAlmostEqual(areas[0],areas[1],delta=max(areas)*.02)
            print(f.Face if hasattr(f,"Face") else f.face,"host_contact_mm2",areas,"overlap",(hs^machined).volume())
    def test_real_dsl_entry_local_frame_and_roundtrip(self):
        doc={"dslVersion":"1.0.0","structures":[{"id":"F","structureType":"LinearSteelMember",
              "placement":{"mode":"world","origin":[30,45,50],"rotationDeg":0},
              "geometry":{"span":480},"sections":{"columnSection":"P60x4"},
              "options":{"baseType":"None","endPointOffsetZ":640,"sectionRollDeg":math.degrees(math.atan2(.6,.8)),
                         "memberMachining":RAW}}]}
        with tempfile.TemporaryDirectory() as t:
            p=Path(t)/"test.dsl.json";p.write_text(json.dumps(doc))
            m=dsl.build_file(p)
            self.assertEqual(inspect_model(m)["valid_count"],1)
            self.assertEqual(len(m.parts[0].solid.decompose()),1)
            original=p.read_bytes();key,params=dsl.load(p)
            params["ColumnSection"]="P48x3.5"
            target=Path(t)/"edited.dsl.json";dsl.save_copy(p,params,target)
            self.assertEqual(dsl.read(target)["structures"][0]["options"]["memberMachining"],RAW)
            self.assertEqual(p.read_bytes(),original)
            actual=dsl.build_file(target).parts[0].solid;reference=dsl.build_preview(key,params).parts[0].solid
            self.assertLess((actual-reference).volume()+(reference-actual).volume(),.001)
            params["Span"]=50;params["EndPointOffsetZ"]=0
            bad=Path(t)/"invalid.dsl.json"
            with self.assertRaises(ValueError):dsl.save_copy(p,params,bad)
            self.assertFalse(bad.exists())
        # Size edit must regenerate the original annulus and still satisfy both ends.
        new=Section("branch","PipeTube",48,48,3.5,3.5)
        a=(0,0,0);b=(0,0,800)
        stock=member(new,a,b)
        fs=machining.plan(RAW,new,800)
        self.assertLess(machining.apply(stock,fs,a,b).volume(),stock.volume())
    def test_three_structure_assembly_hosts_unchanged(self):
        hosts=[{"id":"START_HOST","structureType":"LinearSteelMember","placement":{"mode":"world","origin":[-180,0,0]},
               "geometry":{"span":360},"sections":{"columnSection":"P140x6"},"options":{"baseType":"None"}},
               {"id":"END_HOST","structureType":"LinearSteelMember","placement":{"mode":"world","origin":[0,-180,800],"rotationDeg":90},
               "geometry":{"span":360},"sections":{"columnSection":"P168x6"},"options":{"baseType":"None"}}]
        branch={"id":"BRANCH","structureType":"SteelColumn","placement":{"mode":"world","origin":[0,0,0]},"geometry":{"height":800},
                "sections":{"columnSection":"P60x4"},"options":{"baseType":"None","memberMachining":"F,Start,140,0,0,0,1,0,0;F,End,168,0,0,800,0,1,0"}}
        with tempfile.TemporaryDirectory() as t:
            p=Path(t)/"assembly.dsl.json";p.write_text(json.dumps({"dslVersion":"1.0.0","structures":hosts+[branch]}))
            m=dsl.build_file(p);r=inspect_model(m,overlap_tol=.001)
            self.assertEqual((r["valid_count"],r["interference_count"]),(3,0))
            for i,node in enumerate(hosts):
                q=Path(t)/"host.dsl.json";q.write_text(json.dumps({"dslVersion":"1.0.0","structures":[node]}))
                untouched=dsl.build_file(q).parts[0].solid;actual=m.parts[i].solid
                self.assertLess((actual-untouched).volume()+(untouched-actual).volume(),.001)
    def test_rejected(self):
        sec=Section("branch","PipeTube",60,60,4,4)
        for raw in ("F,Start,140,0,0,0,0,0,1","F,Start,140,0,0,0,0,0,0",
                    "F,Start,50,0,0,0,1,0,0","F,Start,140,0,100,0,1,0,0",
                    "F,Start,140,0,40,0,1,0,0","F,Start,140,0,0,0,NaN,0,0",
                    "F,Start,140,0,0,0,1,0,0;F,Start,140,0,0,0,1,0,0",
                    "F,Start,140,0,0,0,1,0,0;H,Web,100,0,10",
                    "F,Start,900,0,0,0,1,0,0;F,End,900,0,0,800,1,0,0"):
            with self.subTest(raw=raw),self.assertRaises(ValueError):machining.plan(raw,sec,800)
        with self.assertRaises(ValueError):machining.plan(RAW,sec,100)
        with self.assertRaises(ValueError):machining.plan(RAW,sec,800,(20,0,0,0))
        with self.assertRaises(ValueError):machining.plan(RAW,Section("bad","PipeTube",60,60,29,29),800)
        with self.assertRaises(ValueError):machining.plan(RAW,Section("notpipe","HBeam",200,150,8,12),800)
