# SPDX-License-Identifier: GPL-3.0-only
"""True ellipsoidal head shell (2:1 / shallow / straight flange) built from explicit meridian.

Parity with C# Services/Dsl/DslEllipsoidalHead.cs + DslEllipsoidalHeadCad.cs.
"""
import math
import numpy as np
from functools import lru_cache
from .geometry import Model, Part, frame, checked, transformed, poly
from .profile_extrusion import _vec

KEY = 'EllipsoidalHead'


def number(x):
    return isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x)


def validate(node):
    if (not isinstance(node, dict)
            or set(node) - {'id', 'tag', 'structureType', 'material', 'placement', 'ellipsoidalHead', 'trimToHost', 'hostConstraint', 'pattern'}
            or node.get('structureType') != KEY):
        raise ValueError('EllipsoidalHead requires explicit source shape only')
    p = node.get('placement', {})
    s = node.get('ellipsoidalHead', {})
    if p.get('mode') != 'world' or p.get('rotationDeg', 0) != 0 or set(p) - {'mode', 'origin', 'rotationDeg'}:
        raise ValueError('Explicit world base plane center')
    required = {'outerDiameterMm', 'riseMm', 'wallThicknessMm', 'axis', 'role'}
    allowed = required | {'straightFlangeMm', 'sourceId'}
    if not isinstance(s, dict) or not required.issubset(s) or set(s) - allowed:
        raise ValueError('Explicit ellipsoidal head OD, rise, wall, axis and role')
    if 'sourceId' in s and (not isinstance(s['sourceId'], str)):
        raise ValueError('Invalid ellipsoidalHead.sourceId')
    d = s['outerDiameterMm']; rise = s['riseMm']; t = s['wallThicknessMm']; h1 = s.get('straightFlangeMm', 0.0)
    if (not all(number(x) for x in (d, rise, t, h1))
            or not 10.0 <= d <= 20000.0 or not 1.0 <= rise <= 10000.0
            or not 0.0 <= h1 <= 5000.0):
        raise ValueError('Ellipsoidal head dimensions out of range')
    o = _vec(p.get('origin'), 3, 1e8)
    a = _vec(s['axis'], 3, 1.00000001)
    if abs(a @ a - 1) > 1e-9:
        raise ValueError('Unit cap axis required')
    if not isinstance(node.get('material'), str) or not node['material'].strip():
        raise ValueError('Explicit material required')
    if not isinstance(s.get('role'), str) or not s['role'].strip():
        raise ValueError('Explicit role required')
    ao = d * 0.5
    bo = rise
    if not (.2 <= t <= min(ao, bo) - .2):
        raise ValueError('Wall thickness out of range')
    ai = ao - t
    bi = bo - t
    vol = (2.0 / 3.0) * math.pi * (ao * ao * bo - ai * ai * bi) + math.pi * (ao * ao - ai * ai) * h1
    if not math.isfinite(vol) or vol <= 0.001:
        raise ValueError('Invalid ellipsoidal shell volume')

    def support(un):
        up = math.sqrt(max(0.0, 1.0 - un * un))
        ellip = math.sqrt(ao * ao * up * up + bo * bo * un * un) if un >= 0.0 else ao * up
        rim = -h1 * un + ao * up
        return max(ellip, rim)

    bounds = np.r_[[o[i] - support(-a[i]) for i in range(3)],
                   [o[i] + support(a[i]) for i in range(3)]]
    return dict(Node=node, Origin=o, Axis=a, OuterRadiusMm=ao, OuterRiseMm=bo,
                InnerRadiusMm=ai, InnerRiseMm=bi, StraightFlangeMm=h1,
                Volume=vol, Bounds=bounds)


@lru_cache(maxsize=32)
def _local(d, rise, t, h1):
    ao = d * 0.5; bo = rise; ai = ao - t; bi = bo - t

    def count_for(radius):
        return max(32, min(192, math.ceil((math.pi / 2) / (2 * math.acos(1 - min(max(0.02, radius * 5e-5), radius / 2) / radius)))))

    no = count_for(max(ao, bo))
    pts = []
    # outer ellipse quarter: (ao, 0) -> (0, bo)
    for i in range(no + 1):
        th = (math.pi / 2) * i / no
        pts.append([ao * math.cos(th), bo * math.sin(th)])
    # top thickness line handled implicitly by next point (0, bi)
    pts.append([0.0, bi])
    # inner ellipse quarter reversed: (0, bi) -> (ai, 0)
    ni = count_for(max(ai, bi))
    for i in range(ni + 1):
        th = (math.pi / 2) * (1.0 - i / ni)
        pts.append([ai * math.cos(th), bi * math.sin(th)])
    if h1 > 1e-6:
        pts.append([ai, -h1])
        pts.append([ao, -h1])
    # close back to (ao, 0)
    rmax = max(ao, 1.0)
    n = 4 * math.ceil(min(512, max(128, math.pi / math.acos(1 - min(max(0.02, rmax * 5e-5), rmax / 2) / rmax))) / 4)
    if n > 4096:
        raise ValueError('Head radial sampling budget')
    return checked(poly(pts).revolve(n), 'actual ellipsoidal head shell')


def build(plan):
    node = plan['Node']; s = node['ellipsoidalHead']
    local = _local(s['outerDiameterMm'], s['riseMm'], s['wallThicknessMm'], s.get('straightFlangeMm', 0.0))
    if len(local.decompose()) != 1:
        raise ValueError('Ellipsoidal head must be a single connected solid')
    x, y, z = frame([0, 0, 0], plan['Axis'])
    sld = checked(transformed(local, plan['Origin'], x, y, z), node['id'])
    vol = plan['Volume']
    if abs(sld.volume() - vol) > max(0.05, vol * 5e-4):
        raise ValueError('Actual ellipsoidal head volume disagrees with analytic value')
    if np.max(np.abs(np.array(sld.bounding_box()) - plan['Bounds'])) > 0.25:
        raise ValueError('Actual ellipsoidal head bounds disagree with analytic support')
    return Model(KEY, plan, [Part(node['id'], s['role'], node['material'], sld, (.72, .77, .80))], [])
