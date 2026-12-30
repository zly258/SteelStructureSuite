# SphericalCap — exact open-base spherical shell closure
Geometry-only actual shallow or hemispherical formed closure. Source dimensions must explicitly specify bottom outer diameter, rise, wall, base plane center and unit axis. Do not substitute a full sphere, cylinder or hidden proxy. This is not a certified pressure-vessel head or weld design.

```json
{"id":"CAP","structureType":"SphericalCap","material":"UNSPECIFIED","placement":{"mode":"world","origin":[0,0,124]},"sphericalCap":{"baseDiameterMm":70,"riseMm":16,"wallThicknessMm":3.1,"axis":[0,0,1],"role":"cap"}}
```

Outer base radius r=baseDiameterMm/2, outer sphere radius R=(r²+h²)/(2h), sphere center offset h−R along axis from base. Inner sphere radius R−wall and same center. Keep the real shell above the source annular base plane. The inner base radius is sqrt((R−wall)²−(h−R)²); open base remains connected, actual shell is a single solid. Use native exact sphere booleans; independent cap-volume formula and analytic arbitrary-axis bounds are enforced. Offline display samples the actual spherical profile and revolution with max .0005mm chord target, checks actual material volume, bounds, connectedness and a genuine empty cavity probe. Do not derive a pressure rating, material grade, forming procedure or welding approval.

The fixed assembly sidecar supports existing sphericalCap.baseDiameterMm, sphericalCap.riseMm and sphericalCap.wallThicknessMm metric values; every default must exactly match source and any edit must rebuild and pass actual geometry and declared interface checks. The axis and origin role are explicit. Valid domain shallow through hemisphere only, 4–20000 mm OD, 0.5≤rise≤r, .2≤wall≤rise−.2. A fit-up to a real cylindrical tube requires contact across the real shared base annulus and zero positive-volume overlap; do not infer a welded seal from visual proximity.
