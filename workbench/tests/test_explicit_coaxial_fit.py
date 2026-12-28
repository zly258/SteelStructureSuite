import math,unittest
from workbench.profile_extrusion import validate,build,_cached_local_stock
def model(id,D,AF=None,origin=None):
    r=D/2 if AF is None else AF/math.sqrt(3)
    spec=dict(profile=[[r,0],[0,r],[-r,0],[0,-r]] if AF is None else [[r*math.cos(math.pi*i/3),r*math.sin(math.pi*i/3)] for i in range(6)],axisX=[1,0,0],axisY=[0,1,0],direction=[0,0,1],lengthMm=10,role="fastener")
    if AF is None:spec["profileBulges"]=[math.tan(math.pi/8)]*4
    else:spec["holes"]=[[0,0,D]]
    return build(validate(dict(id=id,structureType="ProfileExtrusion",material="Steel",placement=dict(mode="world",origin=origin or [0,0,0]),profileExtrusion=spec))).parts[0].solid
class CoaxialFitTests(unittest.TestCase):
    def test_nominal_circle_shared_exact_lattice(self):
        for D,AF in [(12,18),(20,30)]:
            shaft=model("shaft",D);nut=model("nut",D,AF)
            for s in [shaft^nut,nut^shaft]:
                self.assertLess(0 if s.is_empty() else s.volume(),.001)
            self.assertLess(shaft.min_gap(nut,1),.001)
    def test_local_stock_reuse_preserves_id_world_bounds(self):
        _cached_local_stock.cache_clear()
        a=model("a",12);b=model("b",12,origin=[100,200,300])
        self.assertAlmostEqual(a.volume(),b.volume(),5)
        self.assertEqual(tuple(round(b.bounding_box()[i]-a.bounding_box()[i],6) for i in range(6)),(100,200,300,100,200,300))
        self.assertGreaterEqual(_cached_local_stock.cache_info().hits,1)
