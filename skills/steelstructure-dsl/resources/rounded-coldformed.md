# Manufacturer-defined rounded lipped cold-formed sections

Source: LYSAGHT Zeds and Cees User Guide for Design and Installation Professionals, printed PDF p7–8 (dimensions/profile and section properties), original manufacturer page: https://cdn.dcs.lysaght.com/download/lysaght-zeds-cees-purlins-and-girts-user-guide#page=7 . The section sketch explicitly specifies internal R5 at the web and lip bends. Geometry uses four inner arcs of radius R and four concentric outer arcs of radius R+t, with square lip ends. All sheet faces have uniform thickness t. No fillet guessed from mass.

| Section | H (D) | B (E / B) | B2 (F) | Tw=Tf (t) | Lip (L) | Root R | Manufacturer A mm² |
|---|---:|---:|---:|---:|---:|---:|---:|
| LYS-Z15019 | 152 | 65 | 61 | 1.9 | 17.5 | 5 | 561 |
| LYS-Z20019 | 203 | 79 | 74 | 1.9 | 18.5 | 5 | 713 |
| LYS-Z20024 | 203 | 79 | 73 | 2.4 | 21.5 | 5 | 907 |
| LYS-C20019 | 203 | 76 | 0 | 1.9 | 19.0 | 5 | 713 |

Use explicit RootRadiusMm>0 and zero slope/toe radius/gauge; B2 is required for rounded Z, zero for C. Do not conflate B2 with the legacy welded-H interpretation. For the rounded Z, B is the wider flange at -H and B2 is the narrower flange at +H, and the web midplane is the section reference Y=0. The flange extents are Y=-B+t/2 and +B2-t/2 respectively; total profile width is B+B2-t, not B or 2B. For C, B means envelope width, web center Y=-B/2+t/2. In either case H=X and length=Z in the stock local coordinate system. Reverse axial stock placement or specify explicit roll when needed; no mirrored substitute or altered stock thickness.

Geometry-only supports independent centered straight stock, with true Web hole/slot/enclosed rectangular cutter entirely between the rounded root transitions (flat web half-height H/2-t-R). Named flange/lip machining, nonzero miter cut, general curve sweep, automatic compound assembly offsets, connection calculations, schematic HLR side/oblique, and DSTV export remain unsupported. Use explicit coordinates and actual formed stock overlap/bolt-hole probes. Existing all-zero root stock semantics are unchanged. Any model from an engineering drawing uses the project’s actual source casing, dimensions and mass; catalog manufacturer handbook mass and actual geometry area are separate data.

The native profile uses analytic Polyline bulges → Region → ACIS extrusion with area/volume checks. Manifold uses ≤0.001mm arc chord sagitta and validates actual solids. Engineering and true native host runtime remain separate acceptance gates.
