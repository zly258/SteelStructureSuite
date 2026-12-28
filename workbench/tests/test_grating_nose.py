import copy,unittest
from workbench import welded_grating as g
def node():
    return dict(id='T',structureType='WeldedGratingPanel',material='UNSPECIFIED',placement={'mode':'world','origin':[0,0,0]},weldedGratingPanel={'role':'grating','lengthMm':280,'widthMm':720,'bearingDepthMm':32,'bearingThicknessMm':3,'bearingPitchMm':31,'crossbarShape':'Flat','crossbarThicknessMm':2,'crossbarDepthMm':16,'crossbarPitchMm':37,'bandThicknessMm':4,'bearingCount':7,'crossbarCount':19,'noseProjectionMm':40,'noseThicknessMm':2.5})
class GratingNoseTests(unittest.TestCase):
    def test_exact_folded_nose(self):
        q=node();plan=g.validate(q);self.assertEqual((plan['nb'],plan['nc']),(7,19))
        expect=(2.5*720+4*720+8*(280-2.5-4))*32+7*3*712*32+19*2*16*(236-21)+37.5*712*2.5+19*2*37.5*13.5
        self.assertAlmostEqual(plan['volume'],expect,7)
        s=g.build(plan).parts[0].solid;self.assertAlmostEqual(s.volume(),expect,6);self.assertEqual(len(s.decompose()),1)
        q['weldedGratingPanel']['widthMm']=55;q['weldedGratingPanel']['crossbarCount']=1
        p=g.validate(q);self.assertEqual(p['nc'],1);self.assertEqual(len(g.build(p).parts[0].solid.decompose()),1)
    def test_invalid(self):
        for changes in ({'noseThicknessMm':20},{'noseProjectionMm':279},{'bearingCount':11},{'crossbarCount':80},{'crossbarCount':0}):
            q=node();q['weldedGratingPanel'].update(changes)
            with self.assertRaises(ValueError):g.validate(q)
        q=node();del q['weldedGratingPanel']['noseProjectionMm']
        with self.assertRaises(ValueError):g.validate(q)
if __name__=='__main__':unittest.main()
