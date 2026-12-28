# Drawing-based nominal section extensions / 图纸来源截面增补

The native, Python workbench and skill capability catalogs share these exact
nominal section dimensions. New designations are added rather than substituting
nearby GB dimensions. Cross-section corner/root radii follow the existing
nominal profile modelling convention; these records are not manufacturer
material certificates or tolerances.

| Designation | Native type | Nominal H × B × thickness | Source |
| --- | --- | --- | --- |
| W8x18 | HBeam | 206.756 × 133.35; web 5.842, flange 8.382 mm | FLH 619-1/619-2 calls W8×18; [Siskin section dimension table](https://www.siskin.com/wp-content/uploads/2025/03/Siskin-Steel-Blue-Book.pdf#page=7) |
| HSS3x3x3/16 | SquareTube | 76.2 × 76.2 × 4.7625 mm | [FLH 619-1](https://highways.dot.gov/federal-lands/std-drawings/Std619-1.pdf#page=1), Type II rail cross-section |
| RHS140x80x4 | RectTube | 140 × 80 × 4 mm | Explicit nominal rectangular hollow section in the FR531 drawing's BOM |
| L80x40x6 | UnequalAngle | 80 × 40 × 6 mm | Explicit unequal-leg angle in the FR531 drawing's BOM |
| RE6_A706 | RoundBar | 19.05 mm diameter (3/4 inch) | Nominal #6 rebar body from the 149A drawing; rib geometry is intentionally not represented |

The final three designations let the user's separately supplied source-based
DSL models open without manual section imports. Only the functional nominal
dimensions are included here, not the third-party source drawings or their
assembly reconstructions. Existing precise local catalog definitions can be
retained. W8×18 and HSS entries retain the source nominal unit mass, separately
from idealized geometry volume; the three added nominal entries use the native
section formulas.

### R16001 historical bridge sections
The Ponderosa main-span reference uses six historical WFB profiles (10WF49,
10WF23, 10WF33, 10WF41, 10WF21, 16WF40), two historical American U channels
(U6×15.3, U8×18.7) and four source-dimensioned angle profiles. They are
deliberately suffixed `_HIST` to distinguish them from modern rolled shapes.
Historical nominal mass and area values come from historic AISC section
facts and the original drawing's angle designations; sharp-corner modeled
contours are retained without inventing root radii. See the [original case](parker-pony-truss-primary-steel/README.md)
and [the exact section records](parker-pony-truss-primary-steel/historic_sections.csv).
