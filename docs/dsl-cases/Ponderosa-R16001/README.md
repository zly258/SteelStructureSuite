# Ponderosa Way Bridge — 129 ft 6 in main-span nominal primary steel system

真实图纸重建几何参考（不是制造模型、结构设计校核或承载力认证）。本案例仅为1934年 USDA Forest Service Region 5 标准主跨 R16001 的主钢结构参考，不代表1935年桥梁全桥现状。几何与工程校核分离；无来源的钢材牌号、荷载、连接做法不赋值。

## Drawing provenance

Original government plan R16001, “129 ft 6 in STD THRU TRUSS,” USDA Forest Service, Region 5, September 11, 1934; revision visible July 8, 1938. Reproduced in the US Library of Congress Historic American Engineering Record (HAER) report, [PDF pp.20–22](https://tile.loc.gov/storage-services/master/pnp/habshaer/ca/ca4400/ca4492/data/ca4492data.pdf), figures 9, 9a and 9b. Original U.S. federal plan only: factual dimensions are independently reconstructed as geometry; the privately prepared HAER narrative and photos are not reproduced. [LOC HABS/HAER rights information](https://www.loc.gov/rr/print/res/114_habs.html).

Historical WFB and U profile fields: AISC historical shapes database data facts, [historic_clean.csv mirror](https://github.com/buddyd16/Structural-Engineering/blob/f8cd67e01abfd7254a46d63e22a4b986c9e60479/Steel/AISC%20Shapes%20Databases/aisc_shapes_historic_clean.csv), WFB records 10WF_B10, B10a, B10b and 16WF_B16; ASD5/ASD6 U channel records. Only numerical data are used; no wholesale redistribution. Original angles are from figure annotations; the profile geometry is nominal sharp-corner, no mill radius inferred. Nominal perimeter and angle areas/weights calculated from ideal profiles; W and U weight/area historical values. All 12 [historic section rows](historic_sections.csv) are included in the native and Workbench default catalogs and generated Skills index.

## Source-to-geometry evidence
| Evidence | Source | Reference model |
|---|---|---|
| 129′6″ bearing C-C, 7×18′6″ bays; both trusses C-C 14′ | Fig.9, A-A, B-B, C-C | 39471.6 mm nominal centerline span; 5638.8 pitch; ±2133.6 lateral axis |
| Truss diagram rise 13′, 14′11″, 16′ (mirrored) | Fig.9 B-B | panel centerline heights 0,3962.4,4546.6,4876.8 mm mirrored |
| Top WF10-49; bottom 10-23/10-41; inclined 10-23; vertical WF10-23/33; center cross 10-21 | Fig.9a–b B-B | 2 longitudinal main truss sets, 58 modeled shape segments; 90° roll for center cross per C-C |
| WF16-40 floor beams; 7-foot truss half-width | Fig.9b C-C; stations in A-A | 8 transverse beams. Floor top derived from dimensioned roadline 6′0¼″ less 2″ asphalt, 4″ decking, 16″ wood stringers = 50¼″ nominal |
| 5×3×7/16, 4×3×3/8, 3½×2½×5/16 angle lower laterals | Fig.9 A-A | All 7 cross-braced bays, nominal 21 physical geometry segments (one center diagonal and two cut segments per bay, not shop stock count) |
| Exterior bent U6-15.3 (first two ends), U8-18.7 (other), 3′6″ outstand; exterior horizontal angle | Fig.9b C-C | 12 bent channel reference shapes (2 mitered segments each), 12 exterior angle ties; outer miter surface exact 42″ outstand measured from nominal truss outer flange |
| Paired 3½×3½×5/16 inner knee angles, 5/16″ plate interspace | Fig.9b C-C | 12 pairs, 24 shapes. Plate thickness governs spacing; every angle's complete 88.9 mm leg faces the 7.9375 mm central gap; plate geometry not drawn because shop contour/holes unavailable |
| Exterior top plate 6′5″ above deck; exact centerline attachment unlabelled; inside knee floor end station unlabelled | Fig.9b C-C | approximate graphical reading: exterior top axis ~8″ below plate top; interior knee attachment ~32″ inward from truss C/L. These two derived locations are visibly labelled approximate, not source dimensions. |

## Modeling boundary
- This is one main span's **nominal primary steel**; timber deck/stringers/rail, asphalt, 3 approach spans, foundations, bearings/shoes, connection plates/gussets, pins, bolts/rivets, welds, actual drilled holes, local stiffeners, shop cambers and actual stock splices are **excluded**. Drawings stipulate shop plans must be approved before fabrication, and those detailed plans are not available. The figures also do not determine exact paired hardware for exterior angle ties or bent-channel centerline radii. These are not invented.
- 147 distinct valid Manifold solids are model representation segments, not a count of fabricated pieces or a procurement BOM. Nominal centerline/chord segments use real cross sections and profile-envelope end cuts. X crossing uses discontinuous geometry fitted to the crossing member; fabricated details may differ. source_member_geometry.json documents every axis and derived end-plane logic independently.
- Real width and overall dimensions verified against source; minor X end protrusion is from the original section envelope beyond centerline, not a change in bearing-center span.
- Native C# parser/semantic/IR geometry gate and original offline Workbench Manifold were executed. Native CAD ACIS real-machine execution and engineering review have **not** been done. Manifold interference-free and touching solids must not be interpreted as welded/bolted joints, strength or erection acceptance.


## Rebuild and review files

- [DSL](../../../dsl/bridge_steel/Ponderosa_USFS_R16001_nominal_primary_steel.dsl.json) · [Single-axis image](../../../dsl/bridge_steel/Ponderosa_USFS_R16001_nominal_primary_steel.png)
- [Reference geometry inventory](BOM.csv) (not a fabrication BOM) · [Member geometry definitions](source_member_geometry.json)
- [Manifold geometry QA](geometry_QA.json) · [Native semantic geometry gate](native_gate_report.json) · [Contact graph](contact_summary.json)
- All 147 actual modeled components valid; exhaustive 10,731 pair intersections all zero (>0.001 mm³), 306 nominal steel-to-steel contact pairs and zero isolated components. Independent 0.02/0.10 mm cross-section thin-strip measurement confirms 24/24 knee angles present the full 88.9 mm potential mating face toward the omitted central plate, not the 7.9375 mm toe. The 12 north-side knees are exact Y=0 mirrors of the matching south-side solids (symmetric-difference volume 0), including their real end planes. The prior north-side toe-only orientation could pass all gap checks and is rejected by the added regression. No central gusset or missing hardware was invented, and no actual plate contact is asserted. No engineering loads were supplied; no structural analysis performed.
