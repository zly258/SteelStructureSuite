# Explicit continuous planar bent circular tube (geometry-only)
Use `CircularTubePath` only for an actual source circular tube whose centerline can be
expressed by straight segments and tangent circular bends in a single declared plane.
Do not cut a continuous bent tube into fictitious separately counted members.
- placement.world origin is explicit mm, rotationDeg=0; axisX and axisY are orthonormal
  world vectors defining the path plane. points are 2..64 [u,v] local mm sharp centerline
  intersections, **not** arbitrary sampled mesh vertices.
- cornerRadiiMm contains exactly one real centerline radius for every internal vertex.
  Every radius must exceed OD/2 by >0.1 mm. Each tangent trim is R*tan(theta/2).
  Overlapping trim/cap zones, collinear/reversing points, ambiguous close remote tube
  portions and budget >4096 bounded centerline samples are rejected.
- Explicit outerDiameterMm, wallThicknessMm, startCapMm, endCapMm. Set cap length to 0
  for an open end; a positive value defines actual closed solid material within the
  first/last straight segment. No guessed plug size or cap outside clear tube.
- Source tube body = actual swept outer solid minus actual swept inner solid starting
  and ending at the cap stations. Analytic net volume = π [(ro²−ri²)L +
  ri²(capStart+capEnd)]. Native arcs are exact revolves and straight portions exact
  frustums, united only within the same continuous tube; actual native net volume,
  extents and one body are independently required. Offline uses true path
  tangent slices with bounded circular tessellation and checks actual body
  connectivity and analytic volume/extents. Native AutoCAD true-machine still separate.
- In a later independent ProfileExtrusion, `trimTubeOuterEnvelopeAgainst:["R"]`
  may name only a previously declared **actual CircularTubePath**. Derive the
  actual solid outer path solely as temporary cope tool. It is never appended
  to the drawing or counted as a second assembly part. Require genuine material
  removal >0.001mm³ and one connected valid residual. This prevents the incorrect
  cut against a hollow annulus that leaves hidden post material inside a tube.
  This is explicit source-defined fit-up, not global collision cleanup.
- Affine overall parameter bindings may adjust existing point[i][j], radius[i],
  outerDiameterMm, wallThicknessMm, startCapMm/endCapMm and origin coordinates.
  The entire path and source-dependent cope are rebuilt, and whole-assembly
  interference/declared contacts are rechecked. No axis edits or arbitrary JSON keys.

## True spatial helix (exclusive alternative)
For continuous helical handrail/tube stock use the same `CircularTubePath` type and axisX/axisY world frame. The origin is the centre of the first helical turn, not a point on the tube. AxisX defines start radial direction; axisX × axisY is positive rise direction.
Use `helixRadiusMm`, `helixRiseMm`, `helixSweepDeg` (signed) **instead of** points/cornerRadiiMm. Do not mix them. Radius is centreline, rise >0, |sweep| 18..1080°; require conservative clearance π·rise/|sweepRad| > OD+0.01 mm and centreline radius > OD/2+0.1 mm. Both cap lengths remain explicit and shorten only inner sweep, never the outer path.
Native builds a real CAD Helix and continuous circular section sweep; no segmented stock fallback. Offline uses exact parametric centre points and tangent-normal circular slices with ≤0.002mm centreline sagittal bound and independently checks actual volume, connectivity and extents. Preserve original curve in DSL, not mesh vertices. Endpoint fit-ups may use the existing prior-actual-tube `trimTubeOuterEnvelopeAgainst` cutter; no material in the tube void. Sidecar may bind the three explicit helix dimensions, tube dimensions and origin; whole geometry must be rebuilt and checked.
