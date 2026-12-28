# SteelStructureSuite Independent DSL Workbench

独立 PySide6 + Manifold GUI。GUI 不属于 Skills，不需要 CAD、VTK、OCCT、Numba、QtWebEngine、独立 CLI 或 .NET。

## Windows
Python 3.12 x64。双击 install.bat 安装到独立虚拟环境；双击 start.bat（入口 main.py）。自动寻找 ../dsl/（6 套精选图纸几何参考，不再填充重复默认示例），支持按分类组织的多级目录，也可以选择外部 DSL 文件或目录。支持参数修改、另存、真实重建、旋转/缩放、选取、隐藏、分解、剖切、ISO/正/俯/右/四视图、批量图片和 CSV/JSON 报告；历史记录支持恢复原始快照。

图像统一着色、不透明、白底、可见几何特征边与轮廓线，2× SSAA，默认 GUI 导出1600×1200；极长薄件端部若统一比例太小，输出相应 DETAIL (FIT) 细节视图，其他视图不变。交付的批量图1000×750。Manifold 按明确弦高控制曲线离散；软件渲染采用可重复的双精度变换与 Z-buffer，交互 Qt OpenGL 可选 GPU 回退。大型软件导出采用分件分块流式 Z-buffer：相同完整Manifold网格、双精度深度、每顶点颜色插值、真实边线与2×SSAA，不复制全场展开顶点阵列，也不做减面。

原生 C# 公式复刻是近似 CAD 的离线网格检查，不是 ACIS/精确 BRep。当前 156 类单一原生构件均已具备实际 DSL 几何入口并通过离线构建检查，且已与 AutoCAD 2026 真机 `SS_DSL_BATCH_TEST` 对照包络（153/156 ≤1mm）；仅含独立世界坐标 structures 的多构件 DSL 支持只读预览/批量检查，按来源 ID 保留零件；水平/垂直矩形钢板与简单多边形板支持按原始参数精确生成。独立节点、轴网、编组、独立杆件分解、自定义逐段跨距、钢板螺栓阵列及其他板形暂不支持，对不支持的 DSL 明确报错，不替换模型。离线构建由本工作台执行，真机验证由 CAD 的 SS_DSL_BATCH_TEST 执行。

分件干涉检查先按最稀疏的空间轴筛选包围盒候选，再逐对执行 Manifold 精确求交；候选数量、正体积容差与原有检查一致。设置检查数量上限时保留原 X 轴候选顺序，未验证的候选仍明确报告。

快速上手及 AI 提示词：[中文](../docs/QUICKSTART.md) · [English](../docs/QUICKSTART.en.md) · [AI 建模指南](../docs/AI-MODELING.md)。

ThroughBolt 是显式圆孔型钢叶片与平板的几何-only 连接：支持真实双垫、六角头/杆/螺母与实际四环形座面检查，拒绝轴线、板厚、孔径、叠层不合及实际干涉。不能将测试样例作为真实工程；见 ../skills/steelstructure-dsl/references/THROUGH_BOLT.md。
