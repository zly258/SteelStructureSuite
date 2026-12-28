import copy,hashlib,json,pathlib,tempfile,unittest
from workbench import dsl,engine,clipped_stock,assembly_parameters
FIX=pathlib.Path(__file__).parent/'fixtures/synthetic_clipped_catalog.dsl.json'
class ActualClippedStockTests(unittest.TestCase):
    def test_true_drilled_source_stock_and_edit(self):
        doc=json.loads(FIX.read_text()); nodes=doc['structures']
        for q in nodes:
            p=clipped_stock.validate(q); self.assertEqual(len(p['Features']),7)
            self.assertAlmostEqual(p['BeforeClip'],5893732.162894774,3)
            m=clipped_stock.build(p);self.assertAlmostEqual(m.parts[0].solid.volume(),5049149.689,delta=.01)
            self.assertEqual(len(m.parts[0].solid.decompose()),1)
        with tempfile.TemporaryDirectory() as d:
            path=pathlib.Path(d)/'source.dsl.json';path.write_text(json.dumps(doc))
            recipe={'version':1,'sourceSha256':hashlib.sha256(path.read_bytes()).hexdigest(),
                'parameters':[{'name':'Width','type':'length','defaultValue':'900','min':600,'max':1000}],
                'bindings':[{'nodeId':q['id'],'target':'originY','constant':0,'terms':[{'parameter':'Width','coefficient':-.5 if i==0 else .5}]} for i,q in enumerate(nodes)],
                'constraints':[],'contacts':[]}
            assembly_parameters.sidecar_path(path).write_text(json.dumps(recipe))
            for val in ('900','600'):
                materialized=assembly_parameters.materialize(path,{'Width':val});parts=[clipped_stock.build(clipped_stock.validate(q)).parts[0] for q in materialized['structures']];model=clipped_stock.Model('regression only',{},parts,[]);self.assertEqual(len(model.parts),2)
                report=engine.inspect_model(model,overlap_tol=.001);self.assertEqual(report['interference_count'],0);self.assertEqual(report['valid_count'],2)
    def test_reject_unsafe(self):
        node=json.loads(FIX.read_text())['structures'][0]
        for mutate in [
            lambda s:s['clipPlanes'].append(copy.deepcopy(s['clipPlanes'][0])),
            lambda s:s['clipPlanes'][0].update(point=[-100000,0,0]),
            lambda s:s.update(section='ISMB250'),
            lambda s:s['clipPlanes'][0].update(point=[320,0,0]),
            lambda s:s.update(memberMachining='F,Web,100,0,30')]:
            q=copy.deepcopy(node);mutate(q['clippedSteelStock'])
            with self.assertRaises(ValueError):clipped_stock.validate(q)
if __name__=='__main__':unittest.main()
