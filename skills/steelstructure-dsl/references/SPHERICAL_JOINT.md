# Explicit bored spherical joint

Use the geometry-only `SphericalJoint` type for an actual spherical shell or solid ball with one centered through-bore. Typical application: a steel industrial tubular handrail ball. Do not reconstruct an unknown proprietary hollow shell from the outside diameter alone.

Example (all dimensions are illustrative and not a vendor's fabricated drawing):

```json
{
  "id": "rail_ball_1",
  "structureType": "SphericalJoint",
  "material": "MILD_STEEL",
  "placement": {"mode":"world","origin":[500,0,1000]},
  "sphericalJoint": {
    "outerDiameterMm": 78,
    "wallThicknessMm": 3,
    "boreDiameterMm": 44.4,
    "boreAxis": [1,0,0],
    "role": "rail_ball"
  }
}
```

- `outerDiameterMm` is actual 10–2000 mm; explicit wall 0 means a solid ball, otherwise wall must be 0.5 mm or greater and below radius. The circular bore is positive and below outside diameter minus 1 mm. Axis is a finite unit world vector. Material, role and world center are required. No automatic structural-engineering calculation or fallback.
- ACIS creates a real sphere, optionally subtracts the concentric inner sphere, and subtracts a through cylinder. The offline Manifold uses the same geometric contract and checks the analytical napkin-ring net volume, bounded chord tessellation, through-hole topology and world-axis extents. Identical local shells are reused without redoing their booleans; world placements remain independent.
- Use actual hole size and pipe OD, not overlaid solid spheres and bars. For a nominal slip fit, verify the measured gap against the documented/selected clearance and confirm the rail centerline is coaxial. For a welded post, clip against the actual shell and real rail geometry without leaving disconnected interior remnants or making the entire assembly one merged lump.
- Do not infer a missing wall thickness, bore fit, or material grade. A standard alternative can be independently selected, identified as such, and verified. Geometry-only gate is not fabrication, procurement or load-bearing approval.

## True pole fishmouth for a separate circular tube

Do not cut a stem only against the hollow shell; it can produce detached interior scraps, especially for a sloped through-rail. For a genuine manufactured concave end, explicit straight hollow circular ProfileExtrusion stock may reference at most two distinct earlier actual SphericalJoint IDs through the narrow sphereFitAgainst list. The profile must be four exact quarter circles around the origin with one concentric circular bore, true normal extrusion. Each target sphere center must lie coaxially outside a different tube terminal interval, with the entire terminal annulus strictly inside the actual outside sphere and not past its center. The true spherical **outer envelope** (not a displayed extra sphere) is subtracted to form the manufacturing pole fit. Never infer fit from visual proximity. Retain one connected stock volume; reject disconnected remnants rather than selecting the largest.
