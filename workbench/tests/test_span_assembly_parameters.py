import copy,hashlib,json,math,tempfile,unittest
from pathlib import Path
from workbench import assembly_parameters as ap,dsl,engine

def model():
    """Synthetic unit-test fixture only; not a library/project case."""
    def node(id,typ,origin,geometry=None,section=None,options=None):
        d=dict(id=id,tag=id,structureType=typ,material="S355J0",placement=dict(mode="world",origin=origin,rotationDeg=0),geometry=geometry or {},options=options or dict(baseType="None",sectionAlign="Center",sectionOrientation="Vertical",planAlign="Center"))
        if section:d["sections"]={"columnSection":section}
        return d
    legL=node("L","SteelColumn",[0,0,0],{"height":600},"P42.4x3.2")
    legR=node("R","SteelColumn",[400,0,0],{"height":600},"P42.4x3.2")
    stock=node("F","LinearSteelMember",[0,0,300],{"span":400},"P42.4x3.2")
    stock["options"].update(memberMachining="F,Start,42.4,0,0,0,1,0,0;F,End,42.4,0,0,400,1,0,0",endPointOffsetZ=0)
    plate=node("P","ProfileExtrusion",[200,0,-8])
    del plate["geometry"],plate["options"]
    plate["profileExtrusion"]=dict(lengthMm=8,axisX=[1,0,0],axisY=[0,1,0],direction=[0,0,1],role="plate",profile=[[-240,-100],[240,-100],[240,100],[-240,100]],holes=[[u,v,10] for v in (-50,50) for u in (-150,-50,50,150) if not(u>=100 and v>=0)])
    source=json.dumps(dict(dslVersion="1.0.0",structures=[legL,legR,stock,plate]))
    def E(constant=0,coefficient=1):return dict(constant=constant,terms=[dict(parameter="S",coefficient=coefficient)])
    def B(nodeId,target,c=1,constant=0):return dict(nodeId=nodeId,target=target,**E(constant=constant,coefficient=c))
    recipe=dict(version=1,sourceSha256=hashlib.sha256(source.encode()).hexdigest(),parameters=[dict(name="S",type="length",defaultValue="400",min=300,max=500)],bindings=[B("R","originX"),B("F","span"),B("F","options.memberMachining[1].fishmouthEndStation"),B("P","originX",.5),*[B("P",f"profileExtrusion.profile[{i}][0]",c,40 if c>0 else -40) for i,c in enumerate((-.5,.5,.5,-.5))]],contacts=[["L","F"],["R","F"],["L","P"],["R","P"]],holeArrays=[dict(nodeId="P",diameterMm=10,pitchUMm=100,pitchVMm=100,rowCount=2,columnLengthMm=E(),exclusions=[dict(minU=E(-100,.5),maxU=E(100,.5),minV=E(0,0),maxV=E(100,0))])])
    return source,recipe
class SpanAssemblyParameterTests(unittest.TestCase):
    def test_real_holes_and_end_station_at_three_widths(self):
        source,recipe=model()
        for width,expected in ((300,5),(400,7),(500,9)):
            with self.subTest(width=width),tempfile.TemporaryDirectory() as folder:
                path=Path(folder)/"source.dsl.json";path.write_text(source);ap.sidecar_path(path).write_text(json.dumps(recipe))
                result=ap.materialize(path,{"S":str(width)})
                self.assertEqual(len(result["structures"]),4)
                self.assertEqual(len(result["structures"][3]["profileExtrusion"]["holes"]),expected)
                self.assertAlmostEqual(float(result["structures"][2]["options"]["memberMachining"].split(';')[1].split(',')[5]),width)
                model3=dsl.build_file(path,{"S":str(width)})
                report=engine.inspect_model(model3,overlap_tol=.001)
                self.assertEqual((report["valid_count"],report["interference_count"],len(report["issues"]),report["unverified_pairs"]),(4,0,0,0))
                self.assertFalse(engine.inspect_expected_connections(model3,[["L","F"],["R","F"]])["unconnected_pairs"])
                plate=next(p for p in model3.parts if p.id.startswith("P/")).solid
                self.assertEqual(len(plate.decompose()),1)
                self.assertAlmostEqual(plate.volume(),((width+80)*200-expected*math.pi*25)*8,delta=8)
                self.assertEqual(path.read_text(),source)
    def test_strict_default_pattern_and_fishmouth_ownership(self):
        source,recipe=model()
        mutations=[]
        def add(fn):
            r=copy.deepcopy(recipe);fn(r);mutations.append(r)
        add(lambda r:r["holeArrays"][0].update(pitchUMm=90))
        add(lambda r:r["holeArrays"][0].update(rowCount=128))
        add(lambda r:r["holeArrays"][0]["exclusions"][0].update(minU={"constant":10000,"terms":[{"parameter":"S","coefficient":0}]}))
        add(lambda r:r["holeArrays"].append(copy.deepcopy(r["holeArrays"][0])))
        add(lambda r:r["bindings"].append({"nodeId":"P","target":"profileExtrusion.holes[0][0]","constant":-150,"terms":[{"parameter":"S","coefficient":0}]}))
        add(lambda r:r["bindings"][2].update(target="options.memberMachining[0].fishmouthEndStation"))
        add(lambda r:r["bindings"][2].update(target="options.memberMachining[01].fishmouthEndStation"))
        add(lambda r:r["bindings"][2].update(constant=1))
        # Correct default but not same edited span; strict deferred check.
        add(lambda r:r["bindings"][2].update(constant=400,terms=[{"parameter":"S","coefficient":0}]))
        for r in mutations:
            with self.subTest(r=r),self.assertRaises(ValueError):ap.resolve(source,json.dumps(r),{"S":"300"})
        for change in ("F,Start,42.4,0,0,0,1,0,0;F,End,42.4,0,1,400,1,0,0","F,Start,42.4,0,0,0,1,0,0;F,End,42.4,0,0,400,1,0,1","F,Start,42.4,0,0,0,1,0,0;F,End,48,0,0,400,1,0,0"):
            d=json.loads(source);d["structures"][2]["options"]["memberMachining"]=change;bad=json.dumps(d);rr=copy.deepcopy(recipe);rr["sourceSha256"]=hashlib.sha256(bad.encode()).hexdigest()
            with self.assertRaises(ValueError):ap.resolve(bad,json.dumps(rr))
