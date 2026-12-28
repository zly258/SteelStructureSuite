import copy,hashlib,json,unittest,math
from workbench import assembly_parameters as ap,profile_extrusion as pe
class WorldBindingTests(unittest.TestCase):
    def test_explicit_clip_and_bore_shift(self):
        spec={'role':'plate','axisX':[1,0,0],'axisY':[0,1,0],'direction':[0,0,1],'profile':[[0,0],[20,0],[20,100],[0,100]],'lengthMm':100,'clipPlanes':[{'point':[10,0,0],'normal':[1,0,0]}],'transverseBores':[{'center':[15,50,50],'axis':[1,0,0],'diameterMm':12,'depthMm':10,'expectedRemovedVolumeMm3':math.pi*36*10}]}
        source=json.dumps({'dslVersion':'1.0.0','structures':[{'id':'P','structureType':'ProfileExtrusion','material':'UNSPECIFIED','placement':{'mode':'world','origin':[0,0,0]},'profileExtrusion':spec}]})
        recipe={'version':1,'sourceSha256':hashlib.sha256(source.encode()).hexdigest(),'parameters':[{'name':'Shift','type':'length','defaultValue':'0','min':0,'max':20}],'bindings':[{'nodeId':'P','target':k,'constant':v,'terms':[{'parameter':'Shift','coefficient':1}]} for k,v in [('originX',0),('profileExtrusion.clipPlanes[0].point[0]',10),('profileExtrusion.transverseBores[0].center[0]',15)]],'constraints':[],'contacts':[]}
        for shift in ('0','20'):
            q=ap.resolve(source,json.dumps(recipe),{'Shift':shift})['structures'][0];p=pe.build(pe.validate(q)).parts[0]
            self.assertAlmostEqual(p.solid.bounding_box()[0],10+float(shift),7);self.assertAlmostEqual(p.solid.volume(),100000-math.pi*36*10,delta=.3)
        for i in (1,2):
            bad=copy.deepcopy(recipe);bad['bindings'].pop(i)
            with self.assertRaises(ValueError):ap.resolve(source,json.dumps(bad),{'Shift':'20'})
        bad=copy.deepcopy(recipe);bad['bindings'][1]['target']='profileExtrusion.clipPlanes[0].normal[0]'
        with self.assertRaises(ValueError):ap.resolve(source,json.dumps(bad))
if __name__=='__main__':unittest.main()
