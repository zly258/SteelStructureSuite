"""Independent original synthetic taper scenarios; no third-party geometry."""
import math,json,tempfile,unittest
from pathlib import Path
import numpy as np
from workbench import dsl,engine
from workbench.geometry import section,Section,frame,tapered_pipe_member,tapered_end_removed_volume
from manifold3d import Manifold

class TaperedPipeRegression(unittest.TestCase):
    def test_actual_hollow_sections_and_both_end_planes(self):
        sec=section('P140x6');t=sec.Tw;r0=70.;L=1900.
        for end in (86.,194.,140.):
            r1=end/2;k=(r1-r0)/L
            cuts=(17.,-11.,-23.,13.)
            s=tapered_pipe_member(sec,(0,0,0),(0,0,L),end,*cuts)
            self.assertEqual(len(s.decompose()),1)
            # Every actual vertex belongs to both requested halfspaces, and
            # both plane boundaries exist (not merely a surviving short prism).
            mesh=s.to_mesh();v=np.asarray(mesh.vert_properties)[:,:3]
            q=[(math.tan(math.radians(cuts[i+1])),math.tan(math.radians(cuts[i]))) for i in (0,2)]
            for i,(px,py) in enumerate(q):
                plane=np.array([px,py,1 if i==0 else -1])
                off=math.hypot(px,py)*(r0 if i==0 else r1)-(0 if i==0 else L)
                d=v@plane-off
                self.assertGreaterEqual(float(d.min()),-.001)
                self.assertLess(float(d.min()),.001)
                self.assertGreater(int(np.sum(abs(d)<.001)),20)
            # Actual inner/outer mesh slice radii and material area at three
            # longitudinal stations. A constant pipe would fail this.
            for f in (.2,.5,.8):
                c=s.slice(L*f);r=r0+k*L*f
                expected=math.pi*t*(2*r-t)
                self.assertAlmostEqual(c.area(),expected,delta=expected*.0002)
                b=c.bounds()
                self.assertAlmostEqual(b[2]-b[0],2*r,delta=.01)
                self.assertAlmostEqual(b[3]-b[1],2*r,delta=.01)
                # Hole is real, not just an annular volume formula.
                probe=Manifold.cylinder(1,r-t-.01,r-t-.01,256).translate((0,0,L*f-.5))
                self.assertLess((s^probe).volume(),.001)
            expected=math.pi*L*t*(r0+r1-t)-sum(tapered_end_removed_volume(r0 if i==0 else r1,t,k if i==0 else -k,math.hypot(*a)) for i,a in enumerate(q))
            self.assertAlmostEqual(s.volume(),expected,delta=expected*.00015)
    def test_world_axis_roll_edit_save_reopen(self):
        node={'id':'synthetic_taper','structureType':'LinearSteelMember','placement':{'mode':'world','origin':[15,50,-20],'rotationDeg':37},'geometry':{'span':1700},
              'sections':{'columnSection':'P140x6'},'options':{'baseType':'None','endPointOffsetZ':325,'sectionRollDeg':-30,'memberTaperEndDiameterMm':90,'startCutYawDeg':17,'startCutPitchDeg':-11,'endCutYawDeg':-23,'endCutPitchDeg':13}}
        doc={'dslVersion':'1.0.0','structures':[node]}
        with tempfile.TemporaryDirectory() as tmp:
            source=Path(tmp)/'input.dsl.json';source.write_text(json.dumps(doc));orig=source.read_bytes()
            key,p=dsl.load(source);model=dsl.build_file(source);part=model.parts[0]
            a=np.asarray(part.start);b=np.asarray(part.end);R=math.radians(37)
            M=np.array([[math.cos(R),-math.sin(R),0],[math.sin(R),math.cos(R),0],[0,0,1]])
            np.testing.assert_allclose(a,[15,50,-20],atol=1e-8)
            np.testing.assert_allclose(b,a+M@np.array([1700,0,325]),atol=1e-8)
            x0,y0,z0=frame((0,0,0),(1700,0,325));roll=math.radians(-30)
            preferred=M@(x0*math.cos(roll)+y0*math.sin(roll))
            expected=tapered_pipe_member(section('P140x6'),a,b,90,17,-11,-23,13,preferred=preferred)
            self.assertLess((part.solid-expected).volume()+(expected-part.solid).volume(),.005)
            # Actual UI-style field edits, Save As, new decode and build.
            p['MemberTaperEndDiameterMm']=110.;p['EndCutPitchDeg']=9.;p['StartCutYawDeg']=22.
            target=Path(tmp)/'edit.dsl.json';dsl.save_copy(source,p,target)
            saved=dsl.read(target)
            self.assertEqual(saved['structures'][0]['geometry'],{'span':1700})
            self.assertEqual(saved['structures'][0]['options']['memberTaperEndDiameterMm'],110)
            self.assertEqual(saved['structures'][0]['options']['endCutPitchDeg'],9)
            self.assertEqual(saved['structures'][0]['options']['startCutYawDeg'],22)
            self.assertEqual(source.read_bytes(),orig)
            new=dsl.build_file(target).parts[0].solid;ref=dsl.build_preview(key,p).parts[0].solid
            self.assertLess((new-ref).volume()+(ref-new).volume(),.005)
            p['MemberTaperEndDiameterMm']=0.
            disabled=Path(tmp)/'disabled.dsl.json';dsl.save_copy(source,p,disabled)
            self.assertNotIn('memberTaperEndDiameterMm',dsl.read(disabled)['structures'][0]['options'])
            p['MemberTaperEndDiameterMm']=9.
            bad=Path(tmp)/'bad.dsl.json'
            with self.assertRaises(ValueError):dsl.save_copy(source,p,bad)
            self.assertFalse(bad.exists())
    def test_actual_qt_editor_decimal_fields_roundtrip(self):
        from PySide6.QtWidgets import QApplication
        from workbench.gui import ParameterEditor
        app=QApplication.instance() or QApplication([])
        node={'id':'editor','structureType':'SteelColumn','placement':{'mode':'world','origin':[0,0,0]},'geometry':{'height':1800},
              'sections':{'columnSection':'P140x6'},'options':{'baseType':'None','memberTaperEndDiameterMm':90,'startCutYawDeg':17}}
        with tempfile.TemporaryDirectory() as d:
            src=Path(d)/'editor.dsl.json';src.write_text(json.dumps({'dslVersion':'1.0.0','structures':[node]}))
            key,p=dsl.load(src)
            panel=ParameterEditor();panel.load(p)
            panel._fields['MemberTaperEndDiameterMm'].setText('94.5')
            panel._fields['StartCutYawDeg'].setText('17.25')
            panel._fields['EndCutPitchDeg'].setText('-11.5')
            values=panel.values()
            self.assertEqual(values['MemberTaperEndDiameterMm'],94.5);self.assertEqual(values['StartCutYawDeg'],17.25)
            out=Path(d)/'saved.dsl.json';dsl.save_copy(src,values,out)
            _,reloaded=dsl.load(out)
            self.assertEqual(reloaded['MemberTaperEndDiameterMm'],94.5);self.assertEqual(reloaded['EndCutPitchDeg'],-11.5)
            self.assertEqual(engine.inspect_model(dsl.build_file(out))['valid_count'],1)
            panel.deleteLater()
    def test_invalid_boundary_and_unsupported_options(self):
        cases=(Section('P','PipeTube',140,140,-1,-1),Section('P','PipeTube',140,140,0,0),Section('P','PipeTube',140,141,6,6),Section('P','PipeTube',140,float('nan'),6,6))
        for s in cases:
            with self.assertRaises(ValueError):tapered_pipe_member(s,(0,0,0),(0,0,1500),90)
        s=section('P140x6')
        for length,diam,angles in ((1500,12,(0,0,0,0)),(1500,0,(0,0,0,0)),(1500,100001,(0,0,0,0)),(1500,90,(61,0,0,0)),(2,90,(30,0,30,0)),(1500,float('nan'),(0,0,0,0))):
            with self.assertRaises(ValueError):tapered_pipe_member(s,(0,0,0),(0,0,length),diam,*angles)
if __name__=='__main__':unittest.main()
