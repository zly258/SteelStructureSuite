# Tapered hot-rolled channels / 斜翼缘热轧槽钢

In DSL use the actual section catalogue name: e.g. `"sections":{"columnSection":"ISMC125"}`. Do not substitute another channel or encode a rectangular block.

The catalogue stores H, B, Tw, Tf plus **FlangeSlopeDeg, RootRadiusMm, ToeRadiusMm, FlangeThicknessGaugeMm**. The last field is the distance from the outside/back of the web to the line where Tf is measured. Four zero values select the unchanged legacy geometry; otherwise all four must be finite positive, Tw < gauge < B, 0 < slope < 30°, and all tangent fillets fit. Angle denotes the difference between inside and outside flange surfaces. The inside flange/web included angle is 90°+slope. Web and outer envelope use legacy orientation (H=X, B=Y). The native profile is a bulged polyline and analytic ACIS region; Manifold samples the four tangent arcs at ≤0.001 mm chord sagitta. A failed native region/solid aborts generation; do not substitute geometry. Preserve the published catalogue weight separately from actual modeled area.

Source for the nominal two IS dimensions: IS 808:1989, Table 4.1 Medium Weight Channels (MC), figure and table on PDF page 11, https://law.resource.org/pub/in/bis/S03/is.808.1989.pdf#page=11 . The figure gives the thickness measurement at the middle of the exposed flange (gauge=(B+Tw)/2), 96° angle, root and toe radii. Historical nominal dimensions, not claim of current mill tolerances:
- ISMC125: H125 B65 Tw5.3 Tf8.2 slope6° R9.5 r2.4 gauge35.15; handbook area16.7 cm², weight13.1 kg/m.
- ISMC150: H150 B75 Tw5.7 Tf9 slope6° R10 r2.4 gauge40.35; handbook area21.3 cm², weight16.8 kg/m.
- ASTM A6 tapered C channels require their own independently sourced slope, thickness reference, actual root and toe radii. AISC kdes is not a root radius. Do not infer radii from average thickness, mass or an approximate photograph. No exact ASTM C designation was added without these data.

Straight stock and explicit member end miters use this contour. Outer envelope corners are truly present, so axial cut-support bounds remain exact. Flange/web machining and mating hardware assuming constant thickness/planar leaf contact are blocked for tapered profiles until a dedicated face contract is implemented. This is section geometry, not weld/bolt/engineering certification. Check actual mating surfaces, not only AABB contact.

Unsupported routes deliberately reject tapered profiles rather than silently approximating: general curved/continuous sweeps (except the validated level circular subset below); face machining and connection engineering/linkage; DSTV fabrication export; schematic HLR side/oblique drawings (true end profile is available; use a validated solid-based HLR for full drawings). Native precision contour previews and true straight/mitered stock are supported.

## Level constant-radius curved channels / 水平定半径槽钢

The geometry-only gate permits the explicitly sourced tapered channel on a horizontal circular path, e.g.
```json
{"id":"Arc1","structureType":"ArcSteelMember","placement":{"mode":"world","origin":[0,0,0],"rotationDeg":25},"geometry":{"span":1500,"subHeight":75},"sections":{"columnSection":"ISMC125"},"options":{"baseType":"None","sectionAlign":"Center","planAlign":"Center","sectionOrientation":"Vertical180"}}
```
Here `span` is path radius (mm), `subHeight` is sweep in degrees (1–360), not total length or rise. The placement origin is the actual circle center at section mid-height; rotation is the starting radial direction. `Vertical` opens outward, `Vertical180` opens inward. Radius must exceed half the section width and be ≥20 mm. Do not use helical rise, inclined axis, flat roll, non-centered alignment, automatic base, machining, or undocumented nominal section dimensions. Explicit radius or angle changes rebuild the actual solid.

Native CAD revolves the analytic section about the vertical axis and verifies its volume using an exact Green's-theorem radial moment. Failure aborts, never replaces the member with short straight pieces. Manifold revolves the real profile with ≤0.02 mm outer-path chord sagitta and ≤0.001 mm section-arc sagitta. Tests verify both radial end-face areas and a closed full ring. The geometric gate is not structural design, manufacturing bend qualification, or ACIS true-machine acceptance.

## 对称斜翼缘工字钢（IBeam）

同一显式四参数约定适用 IBeam。不同之处：FlangeThicknessGaugeMm 从腹板中心线沿半翼缘宽测量（Tw/2 < gauge < B/2），内侧斜度相对外翼缘。真正实体的四根部及四趾部相切圆弧，不是平翼缘或四边矩形。IS808:1989 原版第8页表2.1 的厚 T 测量线由自由翼缘边向腹板面距离 (B-t)/4，即由腹板中心 (B+t)/4；ISMB200 与 ISMB250 采用8°偏角、根圆角11/13、趾圆角5.5/6.5mm、厚度规线26.425/32.975mm。标准名义表面积30.8/47.5cm²，重量24.2/37.3kg/m，几何解析实际3081.793733/4755.426784mm²、24.1921/37.3301kg/m。勿由质量反求不同工厂实际半径，禁止将用户输入的不全/错误数据回退到平翼缘。原生和 Manifold 共同支持直杆/立柱及真实端切，不承诺未验证的变厚翼缘加工孔、连续扫掠、DSTV 或自动连接详图。

来源： https://law.resource.org/pub/in/bis/S03/is.808.1989.pdf （IS808:1989 第8页表2.1，原页校验）
