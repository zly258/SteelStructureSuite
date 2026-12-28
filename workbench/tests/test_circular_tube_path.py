import copy,hashlib,json,pathlib,tempfile,unittest,math
from workbench import dsl,engine,tube_path,assembly_parameters
FIX=pathlib.Path(__file__).parent/'fixtures/circular_tube_path_cope.dsl.json'
class CircularTubePathTests(unittest.TestCase):
    def test_source_tangency_actual_cope_and_edit_sidecar(self):
        doc=json.loads(FIX.read_text());g=tube_path.validate(doc['structures'][0]);self.assertAlmostEqual(g['Length'],3785.8953514842265,7)
        self.assertAlmostEqual(g['Volume'],1725329.362874718,5)
        with tempfile.TemporaryDirectory() as d:
            path=pathlib.Path(d)/'cope.dsl.json';path.write_text(json.dumps(doc))
            recipe={'version':1,'sourceSha256':hashlib.sha256(path.read_bytes()).hexdigest(),
                'parameters':[{'name':'OD','type':'length','defaultValue':'48.3','min':42.4,'max':48.3}],
                'bindings':[{'nodeId':'R','target':'circularTubePath.outerDiameterMm','constant':0,'terms':[{'parameter':'OD','coefficient':1}]}],
                'constraints':[],'contacts':[['R','POST']]}
            assembly_parameters.sidecar_path(path).write_text(json.dumps(recipe))
            for val in ('48.3','42.4'):
                model=dsl.build_file(path,overrides={'OD':val})
                self.assertEqual(len(model.parts),2)
                result=engine.inspect_model(model,overlap_tol=.001)
                self.assertEqual(result['interference_count'],0)
                self.assertFalse(result['issues'])
                self.assertEqual(result['valid_count'],2)
                interfaces=engine.inspect_expected_connections(model,[['R','POST']],tolerance_mm=.05)
                self.assertFalse(interfaces['unconnected_pairs'])
                self.assertFalse(interfaces['isolated_aabb_parts'])
    def test_reject_bad_path_and_unknown_cope(self):
        source=json.loads(FIX.read_text());node=source['structures'][0]
        for key,val in [('cornerRadiiMm',[20]*4),('cornerRadiiMm',[200]*4),('startCapMm',None),('outerDiameterMm',1),('points',[[0,0],[100,0],[200,0],[250,100],[300,100],[350,100]])]:
            q=copy.deepcopy(node);q['circularTubePath'][key]=val
            with self.assertRaises(ValueError):tube_path.validate(q)
        q=copy.deepcopy(source);q['structures'].reverse()
        with self.assertRaises(ValueError):dsl._decode_nodes(q)
        q=copy.deepcopy(source);q['structures'][1]['profileExtrusion']['trimTubeOuterEnvelopeAgainst']=['NOT_HERE']
        with self.assertRaises(ValueError):dsl._decode_nodes(q)
if __name__=='__main__':unittest.main()
