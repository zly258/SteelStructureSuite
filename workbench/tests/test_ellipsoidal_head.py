import copy, hashlib, json, math, pathlib, tempfile, unittest
import numpy as np
from workbench import ellipsoidal_head as eh, dsl, engine, assembly_parameters as ap


def source():
    return {
        'dslVersion': '1.0.0',
        'structures': [{
            'id': 'HEAD', 'structureType': 'EllipsoidalHead', 'material': 'Q345R',
            'placement': {'mode': 'world', 'origin': [0, 0, 0]},
            'ellipsoidalHead': {'outerDiameterMm': 2400, 'riseMm': 600, 'wallThicknessMm': 8,
                                'straightFlangeMm': 0, 'axis': [0, 0, 1], 'role': 'plate'}}]}


class EllipsoidalHeadTests(unittest.TestCase):
    def test_volume_and_bounds_match_analytic(self):
        node = source()['structures'][0]
        plan = eh.validate(node)
        ao, bo, t = 1200.0, 600.0, 8.0
        vol = (2.0 / 3.0) * math.pi * (ao * ao * bo - (ao - t) ** 2 * (bo - t))
        self.assertAlmostEqual(plan['Volume'], vol, 6)
        solid = eh.build(plan).parts[0].solid
        self.assertEqual(len(solid.decompose()), 1)
        self.assertLess(abs(solid.volume() - vol) / vol, 5e-4)
        self.assertLess(np.max(np.abs(np.array(solid.bounding_box()) - plan['Bounds'])), .25)

    def test_straight_flange_and_axis(self):
        node = source()['structures'][0]
        node['ellipsoidalHead']['straightFlangeMm'] = 120.0
        node['ellipsoidalHead']['axis'] = [0.6, 0, 0.8]
        plan = eh.validate(node)
        self.assertAlmostEqual(plan['Volume'],
                               (2.0 / 3.0) * math.pi * (1200 ** 2 * 600 - 1192 ** 2 * 592)
                               + math.pi * (1200 ** 2 - 1192 ** 2) * 120.0, 5)
        solid = eh.build(plan).parts[0].solid
        self.assertLess(np.max(np.abs(np.array(solid.bounding_box()) - plan['Bounds'])), .25)
        # base flange extends below z=0 plane
        self.assertLess(solid.bounding_box()[2], -1.0)

    def test_bad_values_rejected(self):
        node = source()['structures'][0]
        for k, v in [('outerDiameterMm', 5), ('riseMm', 0), ('wallThicknessMm', 0),
                     ('straightFlangeMm', -1), ('axis', [0, 0, 2])]:
            bad = copy.deepcopy(node)
            bad['ellipsoidalHead'][k] = v
            with self.assertRaises(ValueError):
                eh.validate(bad)

    def test_sidecar_binding_and_build(self):
        with tempfile.TemporaryDirectory() as dd:
            p = pathlib.Path(dd) / 'head.dsl.json'
            p.write_text(json.dumps(source()), encoding='utf-8')
            rec = {'version': 1, 'sourceSha256': hashlib.sha256(p.read_bytes()).hexdigest(),
                   'parameters': [{'name': 'Rise', 'type': 'length', 'defaultValue': '600',
                                   'min': 300, 'max': 1200}],
                   'bindings': [{'nodeId': 'HEAD', 'target': 'ellipsoidalHead.riseMm',
                                 'constant': 0, 'terms': [{'parameter': 'Rise', 'coefficient': 1}]}],
                   'constraints': []}
            ap.sidecar_path(p).write_text(json.dumps(rec), encoding='utf-8')
            m1 = dsl.build_file(str(p))
            m2 = dsl.build_file(str(p), overrides={'Rise': '1200'})
            self.assertAlmostEqual(m2.parts[0].solid.volume() / m1.parts[0].solid.volume(), 1.5027, 3)


if __name__ == '__main__':
    unittest.main()
