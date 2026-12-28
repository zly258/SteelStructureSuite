# 部署 Skills

只复制本 steelstructure-dsl 目录到 Agent 支持的 skills 目录。SKILL.md 是入口；resources/ 是原生定义、目录及少量案例；references/ 是操作说明。不要把 Python 环境、运行库、GUI、验证日志、大量图片或 CAD 二进制放进 Skills。

独立 GUI 下载与安装见项目根目录 workbench/README.md。根目录 dsl/ 只收录经验证的可公开工程案例；外部真实图纸 DSL 可以作为单独资源提供给 Agent。

支持 Skills 的 Agent 使用其实际配置目录（安装路径因客户端而异）。网页任务模式或不支持自动安装的 Agent 可上传完整目录、SKILL.md 和所有 resources/references 作为任务上下文。能否执行 Python 和下载产物取决于 Agent 的工具能力。不要只上传入口文件，否则缺少真实类型、截面和 schema。具体提示词、安装与验证步骤见仓库 docs/AI-MODELING.md / docs/AI-MODELING.en.md。
