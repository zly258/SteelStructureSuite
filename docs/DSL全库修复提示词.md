# SteelStructureSuite 全库 386 份 DSL 修复任务（可直接交给执行 Agent / Gemini）

> 用法：把本文件全文作为提示词交给具备文件读写与命令执行能力的 Agent（建议在仓库根目录运行）。
> 本文件由本地 Agent 依据实测数据整理，基线提交 `a015cda`。

---

## 0. 任务目标

仓库：`D:\workspace\inventor\SteelStructureSuite`（分支 `main`，基线 `a015cda`）

修复 `dsl/` 下全部 386 份 DSL，使每一份都通过严格门禁：

```
validate_dsl_file == 0 issues
build_file 不抛异常
compute_model_connectivity: interference == 0 且 isolated_count == 0 且 components == 1
```

不允许通过放宽容差、删构件、改门禁代码来"通过"。

## 1. 现状（基线 a015cda 实测，6 并发 25s 单件上限）

| 目录 | 总数 | built | exception | timeout | intf>0 | 严格 pass |
|---|---|---|---|---|---|---|
| 国标图集 | 94 | 91 | 0 | 3 | 0 | 78 |
| 通用工程钢构 | 180 | 91 | **89** | 0 | 0 | 71 |
| 其他 | 110 | 97 | 0 | 13 | **28** | 7 |
| industrial_access | 2 | 2 | 0 | 0 | 0 | 1 |

- C51 / C52 已在本基线修复（comps=1 / iso=0 / intf=0 / pass=True），**不要再改这两份**。
- C53 仍 comps=6 / iso=3 / maxgap 393 mm（可修）。
- 全库 0 份存在"声明接触对"以外的门禁错误；exception 全部来自 89 份 B/C 系列。

## 2. 门禁命令（必须真实执行）

```bash
# 单文件快速判定
python tools/scan_dsl_connectivity.py "dsl/路径/文件.dsl.json" --json-stdout

# 全库扫描（单进程，较慢；建议按目录分批）
python tools/scan_dsl_connectivity.py dsl/通用工程钢构 --json audit/scan_general.json
python tools/scan_dsl_connectivity.py dsl/其他 --json audit/scan_other.json
python tools/scan_dsl_connectivity.py dsl/国标图集 --json audit/scan_gb.json

# 单份详细诊断（推荐写临时脚本，monkeypatch 两个钩子拿到明细）
#   workbench.engine.inspect_model(model, overlap_tol=0.001) -> interferences / issues / parts
#   workbench.engine.inspect_expected_connections(model, expected) -> unconnected_pairs / isolated_aabb_parts
# build_file 在两者任一失败时抛 ValueError，故需先 monkeypatch 捕获再判定。

# 校验
python skills/steelstructure-dsl/tools/dsl_validate.py "dsl/路径/文件.dsl.json"

# 预览图（改完几何必须重出；带 --overwrite）
python skills/steelstructure-dsl/tools/render_preview.py "dsl/路径/文件.dsl.json" --overwrite
```

Python 环境：直接用系统 `python`，`workbench` 与 `skills/steelstructure-dsl/tools` 需加入 `sys.path`（`tools/scan_dsl_connectivity.py` 已自带）。

## 3. 硬性约束（违反即返工）

1. **不得放宽任何容差**：`overlap_tol=0.001`、接触容差 0.05 mm、连通阈值 1.0 mm 都不可改。
2. **不得删除构件**，不得把装配体拆成单个零件；"通过"必须靠真实几何接触。
3. **不得伪造接触**：不能把构件挪成"假贴合"（例如把梁插到别处、让不相关构件相交/贴边来凑 comps=1）。
4. 修改 DSL 后必须同步：
   - `.parameters.json` 的 `sourceSha256` = 新 `.dsl.json` 字节 SHA-256（**注意写文件用 LF 换行**，`newline=''`，否则哈希与 `resolve()` 不一致）；
   - 若该节点某坐标由 sidecar 绑定驱动（`bindings[].nodeId/target`），**必须同时改绑定常量与 DSL 源坐标**，否则报 `ValueError: default does not reproduce source coordinate`。
5. 只改 `dsl/` 下的数据文件；不改 C#、不改 `workbench/`、不改 `skills/` 代码。如确有必要改工具代码，先停下来说明理由。
6. 预览图用 `render_preview.py --overwrite` 重新生成；`.render.json` 不入库（含本机绝对路径）。
7. **不要提交/推送**，除非任务明确要求；提交前确认 `git status` 只有预期的 DSL/PNG 改动。
8. 遵守仓库 `AGENTS.md`（删除红线：不得批量删除任何文件）。

## 4. 三组问题的性质与修法

### 4.1 89 份 exception（`dsl/通用工程钢构/` 下 B01–B50、C01–C50）

性质：**构件实体互相穿入**，不是 0.1–0.3 mm 的缝。典型（C01_Crane_Runway_EndStop）：

- `rail_L`（QU80）z 395–525，压在 `girder_L`（HN400，z 20–420）顶面之下 25 mm，且在 x 960–1020 段穿过 `stop_post_L`（2.9 m³ + 108 L 干涉）
- `tie_mid` / `tie_end` 跨距 1200（y -600…+600），两端各插入主梁腹板 100 mm（主梁 y -700…-500 / 500…700）
- `bumper_bar` 穿过两根立柱；`kick_L` 斜撑下端插进主梁顶 47 mm
- `buf_plate_L` 与立柱重叠 14 mm

修法（逐份人工核对，不要套用统一脚本）：

1. 先 dump 该文件所有结构的 `id / structureType / placement.origin / rotationDeg / geometry / sections / options`，并跑一次 build 拿到每个 part 的 `bounds_mm` 与 `interferences` 明细。
2. 用截面尺寸算出各构件的真实占用区间（**`LinearSteelMember` / `SteelColumn` 的 origin 是截面底部中心，span 沿局部 +X（rot 后旋转），`endPointOffsetZ` 表示端部 Z 抬升**）。
3. 逐个干涉对决定"移谁"：
   - 支承类（轨、梁、柱）：移到父构件顶面/侧面刚好贴合（0 缝、0 重叠）；
   - 跨越类（横撑、拉杆、系杆）：缩短 `span` 并把 `origin` 移到被跨越构件的内侧面，保持两端贴合；
   - 斜撑：同时改 `origin.z` 与 `span`（保持斜率 `endPointOffsetZ/span` 不变或按节点重算），让两端落在支承面；
   - 板件：按相邻构件表面重算 `origin` / `span` / `length`。
4. 每改一处立刻重建，确认没有引入新的干涉/孤立件；全部清零后再跑一次完整门禁 + `validate` + `render_preview --overwrite`。
5. 参数化文件（有 `.parameters.json` 且节点坐标被绑定的，如 C51/C52/C53、部分 A 系列）要同时改绑定常量与源坐标。

### 4.2 28 份 `intf>0`（`dsl/其他/`）

清单见 §5.3。前 8 份是整体装配体（1260/1075/870/501/329/324/316/276 处），属于"整体装配里大量构件互穿"，工作量最大，建议放最后；`009/010/011` 三份斜梯是 6 处小干涉，可先修。

同样方法：先出干涉明细，再按构件重定位/裁长度。

### 4.3 16 份 timeout（>25 s）

清单见 §5.4。多为桁架/管桥/螺旋梯（单件 30–82 s），属于**性能问题**，不是几何错误：单线程跑可以 build 成功（例如 02/03/04 螺旋梯单线程 30–82 s）。若目标是"全库无 timeout"，需要另做性能优化（不在本任务几何修复范围内），可在提示词中标注"跳过，仅记录"。

## 5. 文件清单

### 5.1 exception（89 份，均在 `dsl/通用工程钢构/`）

B 系列（`01_节点连接与柱脚` 之外的 `02_大跨桁架与桥梁` 等，以实际路径为准）：
B01 B02 B03 B04 B05 B06 B07 B08 B09 B10 B12 B13 B14 B15 B16 B17 B18 B19 B20 B22 B23 B24 B25 B26 B27 B29 B30 B31 B32 B33 B34 B36 B37 B38 B39 B40 B41 B42 B43 B44 B45 B46 B47 B48 B49 B50

C 系列（`03_工业设备与管廊`）：
C01 C02 C03 C04 C05 C06 C09 C10 C11 C12 C13 C14 C15 C16 C17 C18 C19 C20 C21 C22 C23 C24 C26 C27 C28 C29 C30 C31 C32 C33 C34 C35 C36 C37 C38 C40 C41 C42 C43 C44 C45 C47 C50

（完整相对路径见 `audit/gb94_after_15j401_fix.json` 同类结构；或运行
`python tools/scan_dsl_connectivity.py dsl/通用工程钢构 --json audit/scan_general.json` 得到。）

### 5.2 C53（可修）

`dsl/通用工程钢构/03_工业设备与管廊/C53_Dome_Roof_Steel_Storage_Tank_60_10000m3.dsl.json`
当前 comps=6 / iso=3 / maxgap 393 mm（默认）；`DomeRiseMm=1100` 时 comps=6 / iso=4。

### 5.3 `intf>0`（28 份，`dsl/其他/`）

```
Full_Plant_Zone_Complex.dsl.json                          intf=1260
103_MainPipeRack_CrossHub_Assembly.dsl.json               intf=1075
105_BulkTransfer_Station_Assembly.dsl.json                intf=870
102_LoadingRack_Terminal_Assembly.dsl.json                intf=501
090_Flare_Stack_Lattice_Tower.dsl.json                    intf=329
091_Lighting_Telecom_Lattice_Tower.dsl.json               intf=324
104_PumpHouse_Manifold_Zone_Assembly.dsl.json             intf=316
100_Equipment_Enclosure_Truss_WallBrace.dsl.json          intf=276
092_Silo_Hopper_FourLeg_BracedFrame.dsl.json              intf=256
089_Cooling_Tower_Steel_Frame.dsl.json                    intf=203
093_Baghouse_DustCollector_Frame.dsl.json                 intf=196
098_MultiTier_Modular_HeavyFrame.dsl.json                 intf=154
085_Cantilever_Loading_Canopy.dsl.json                    intf=150
082_TwoSpan_Industrial_PortalFrame.dsl.json               intf=98
099_Substation_Steel_Gantry_Frame.dsl.json                intf=97
083_Crane_PortalFrame_With_Corbel.dsl.json                intf=72
081_SingleSpan_PortalFrame_Workshop.dsl.json              intf=65
097_Equipment_Maintenance_Gantry.dsl.json                 intf=64
087_Heat_Exchanger_Elevated_Frame.dsl.json                intf=60
088_Horizontal_Pump_Skid_Canopy.dsl.json                  intf=49
094_Compressor_Shelter_PortalFrame.dsl.json               intf=48
086_Vertical_Vessel_Skirt_Support.dsl.json                intf=45
096_Mobile_Hoist_Cantilever_Gantry.dsl.json               intf=33
095_AFrame_Gantry_Monorail_Beam.dsl.json                  intf=16
084_Open_Chemical_Canopy.dsl.json                         intf=10
009_Inclined_60Deg_Industrial_Ladder.dsl.json             intf=6
010_Inclined_70Deg_Ship_Ladder.dsl.json                   intf=6
011_Mini_Pipe_Crossover_Step_Ladder.dsl.json              intf=6
```

### 5.4 timeout（16 份，单线程可 build，属性能问题）

```
066_A_Frame_Portal_Pipe_Rack.dsl.json
069_Warren_Through_Truss_Bridge.dsl.json
070_Pratt_Deck_Truss_Bridge.dsl.json
071_Howe_Pony_Truss_Bridge.dsl.json
072_Triangular_Space_Pipe_Truss_Bridge.dsl.json
073_Through_Tied_Arch_Steel_Bridge.dsl.json
074_Enclosed_Conveyor_Gallery_Truss.dsl.json
075_Double_Chord_Heavy_Pipe_Bridge.dsl.json
076_Modular_Bolted_Pipe_Bridge.dsl.json
080_Box_Section_Long_Span_Pipe_Truss_Bridge.dsl.json
049_conveyor_side_walkway.dsl.json
032_Tank_Arc_Inspection_Stair.dsl.json
101_TankFarm_Cluster_Assembly.dsl.json
02_中柱式螺旋钢梯_360度.dsl.json
03_中柱式螺旋钢梯_带顶部出口平台.dsl.json
04_双柱加固螺旋钢梯_工业型.dsl.json
```

## 6. 执行流程与提交策略

1. 按批次推进，建议顺序：**C 系列小件（≤16 件）→ C 系列大件 → B 系列 → `其他` 的 009/010/011 → `其他` 其余**。timeout 组跳过。
2. 每批完成后：
   - 逐份跑 `validate` + build + connectivity，记录 `parts/comps/iso/intf/pass`；
   - 重出该批预览图；
   - 把该批结果汇总进 `audit/` 下的 JSON（沿用现有格式）；
   - `git add` 仅本批 DSL/PNG/sidecar，提交信息格式：`fix(dsl): 修复 <批次> 构件定位，严格门禁通过`；
   - **不要 push**。
3. 每完成 1 份就写一行进度到 `audit/` 之外的临时文件（如 `.tmp/progress.txt`），避免中途丢状态。
4. 遇到无法在不改代码的前提下解决的（例如需要新的裁剪原语），记录下来，不要硬改门禁或伪造接触。

## 7. 验收标准（最终报告必须给出）

- 全库 386 份：`validate == 0` 全部通过；`build_file` 全部成功（或明确列出仍失败的编号与原因）；
- `interference == 0` 全部通过；`isolated == 0` 全部通过；
- `components == 1` 的份数（目标 386，若达不到需逐份说明原因）；
- 每份改动都附 `git diff --stat` 级别的摘要与门禁输出证据；
- 预览图全部与新 DSL 的 `sourceSha256` 对齐（`.render.json` 校验，但回执不入库）。

## 8. 常见坑（踩过的）

- **LF 换行**：写 JSON 用 `open(..., 'w', encoding='utf-8', newline='')` + `json.dumps(..., indent=2) + '\n'`，否则 `sourceSha256` 与 `resolve()` 的 `read_text()` 结果不一致。
- **sidecar 绑定**：`bindings[].constant` 改了之后源坐标也要改；若某坐标没有绑定，只改 DSL 源值即可。
- **`build_file` 的报错会掩盖后续检查**：它会先在干涉检查处抛错、再到声明接触处抛错，要 monkeypatch 两个钩子才能拿到全量诊断。
- **`LinearSteelMember` 没有端部裁剪原语**（`memberMachining` 在已通过样本中未使用）；只能用 `origin + span (+ endPointOffsetZ)` 表达长度与斜度，不能靠"削掉一头"。
- **旋转**：`rotationDeg` 绕 Z 旋转，`span` 沿旋转后的 +X；rot=90 时 span 沿 +Y。
- **不要在 `dsl/` 下留 `.render.json` 回执到 git**（含本机绝对路径）。
- 工作区有 `.tmp/` 临时目录可用，不要提交其中内容。
