import copy,json,pathlib,tempfile,hashlib,unittest,numpy as np,math
from workbench import spherical_cap as sc,dsl,engine,assembly_parameters as ap
def source():
    return {'dslVersion':'1.0.0','structures':[{'id':'P','structureType':'CircularTubePath','material':'UNSPECIFIED','placement':{'mode':'world','origin':[0,0,0]},'circularTubePath':{'axisX':[1,0,0],'axisY':[0,0,1],'points':[[0,0],[0,124]],'cornerRadiiMm':[],'outerDiameterMm':70,'wallThicknessMm':4,'startCapMm':0,'endCapMm':0,'role':'rail'}},{'id':'C','structureType':'SphericalCap','material':'UNSPECIFIED','placement':{'mode':'world','origin':[0,0,124]},'sphericalCap':{'baseDiameterMm':70,'riseMm':16,'wallThicknessMm':3.1,'axis':[0,0,1],'role':'cap'}}]}
class SphericalCapTests(unittest.TestCase):
    def test_real_open_cap_weld_seat_and_rise_edit(self):
        src=source();q=sc.validate(src['structures'][1]);self.assertLess(q['Rb'],31)
        R=(35**2+16**2)/(2*16);ri=R-3.1;hi=16-3.1;vol=math.pi*(16**2*(R-16/3)-hi**2*(ri-hi/3))
        self.assertAlmostEqual(q['Volume'],vol,8)
        with tempfile.TemporaryDirectory() as dd:
            p=pathlib.Path(dd)/'cap.dsl.json';p.write_text(json.dumps(src))
            rec={'version':1,'sourceSha256':hashlib.sha256(p.read_bytes()).hexdigest(),'parameters':[{'name':'Rise','type':'length','defaultValue':'16','min':16,'max':18}],'bindings':[{'nodeId':'C','target':'sphericalCap.riseMm','constant':0,'terms':[{'parameter':'Rise','coefficient':1}]}],'constraints':[],'contacts':[['P','C']]}
            ap.sidecar_path(p).write_text(json.dumps(rec))
            for v in ('16','18'):
                model=dsl.build_file(p,overrides={'Rise':v});self.assertEqual(len(model.parts),2);self.assertEqual(engine.inspect_model(model)['interference_count'],0)
                report=engine.inspect_expected_connections(model,[['P','C']]);self.assertFalse(report['unconnected_pairs']);self.assertFalse(report['isolated_aabb_parts'])
    def test_tilted_actual_shell_and_rejection(self):
        q=source()['structures'][1];q['sphericalCap']['axis']=[.6,0,.8];p=sc.validate(q);s=sc.build(p).parts[0].solid
        self.assertEqual(len(s.decompose()),1);self.assertLess(np.max(abs(np.array(s.bounding_box())-p['Bounds'])),.01)
        for k,v in [('riseMm',40),('wallThicknessMm',16),('wallThicknessMm',0),('axis',[0,0,2]),('baseDiameterMm',0)]:
            bad=copy.deepcopy(q);bad['sphericalCap'][k]=v
            with self.assertRaises(ValueError):sc.validate(bad)
if __name__=='__main__':unittest.main()
