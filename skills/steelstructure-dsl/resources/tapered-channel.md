# Tapered hot-rolled channels / 斜翼缘热轧槽钢

In DSL use the actual section catalogue name: e.g. `"sections":{"columnSection":"ISMC125"}`. Do not substitute another channel or encode a rectangular block.

The catalogue stores H, B, Tw, Tf plus **FlangeSlopeDeg, RootRadiusMm, ToeRadiusMm, FlangeThicknessGaugeMm**. The last field is the distance from the outside/back of the web to the line where Tf is measured. Four zero values select the unchanged legacy geometry; otherwise all four must be finite positive, Tw < gauge < B, 0 < slope < 30°, and all tangent fillets fit. Angle denotes the difference between inside and outside flange surfaces. The inside flange/web included angle is 90°+slope. Web and outer envelope use legacy orientation (H=X, B=Y). The native profile is a bulged polyline and analytic ACIS region; Manifold samples the four tangent arcs at ≤0.001 mm chord sagitta. A failed native region/solid aborts generation; do not substitute geometry. Preserve the published catalogue weight separately from actual modeled area.

Source for the nominal two IS dimensions: IS 808:1989, Table 4.1 Medium Weight Channels (MC), figure and table on PDF page 11, https://law.resource.org/pub/in/bis/S03/is.808.1989.pdf#page=11 . The figure gives the thickness measurement at the middle of the exposed flange (gauge=(B+Tw)/2), 96° angle, root and toe radii. Historical nominal dimensions, not claim of current mill tolerances:
- ISMC125: H125 B65 Tw5.3 Tf8.2 slope6° R9.5 r2.4 gauge35.15; handbook area16.7 cm², weight13.1 kg/m.
- ISMC150: H150 B75 Tw5.7 Tf9 slope6° R10 r2.4 gauge40.35; handbook area21.3 cm², weight16.8 kg/m.
- ASTM A6 tapered C channels require their own independently sourced slope, thickness reference, actual root and toe radii. AISC kdes is not a root radius. Do not infer radii from average thickness, mass or an approximate photograph. No exact ASTM C designation was added without these data.

Straight stock and explicit member end miters use this contour. Outer envelope corners are truly present, so axial cut-support bounds remain exact. Flange/web machining and mating hardware assuming constant thickness/planar leaf contact are blocked for tapered profiles until a dedicated face contract is implemented. This is section geometry, not weld/bolt/engineering certification. Check actual mating surfaces, not only AABB contact.

Unsupported routes deliberately reject tapered profiles rather than silently approximating: curved/continuous sweeps; face machining and connection engineering/linkage; DSTV fabrication export; schematic HLR side/oblique drawings (true end profile is available; use a validated solid-based HLR for full drawings). Native precision contour previews and true straight/mitered stock are supported.
