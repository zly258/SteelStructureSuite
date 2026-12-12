using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Drawing;

namespace SteelStructureSuite.Domain.Engineering
{
    /// <summary>
    /// 工业管道支吊架工程计算与深化设计输入参数
    /// 适用规范：HG/T 21629-2021、GB/T 17116.1~3-2018、SH/T 3073-2016、NB/T 47039、25S402
    /// </summary>
    public sealed class PipeSupportDesignInput
    {
        // --- 1. 工程与支吊架标识 ---
        /// <summary>支吊架编号（如 PS-01、H-101、G-205）</summary>
        public string SupportId { get; set; } = "PS-01";

        /// <summary>支吊架名称 / 部位说明（为空时按 SupportType 自动生成）</summary>
        public string SupportLabel { get; set; } = string.Empty;

        /// <summary>所属工程名称</summary>
        public string ProjectName { get; set; } = "工业装置工艺管道支吊架工程";

        /// <summary>管线位号（如 P-101-200-A1A）</summary>
        public string PipeLineNumber { get; set; } = "P-101-200-A1A";

        /// <summary>设计人</summary>
        public string Designer { get; set; } = "SteelStructureSuite";

        /// <summary>复核人</summary>
        public string Reviewer { get; set; } = "规范复核引擎";

        /// <summary>支吊架类型（对应 ParametricStructureType 44~51）</summary>
        public ParametricStructureType SupportType { get; set; } = ParametricStructureType.PipeSpringHanger;

        // --- 2. 管道工艺与绝热参数 ---
        /// <summary>公称直径 DN (mm)</summary>
        public double PipeDnMm { get; set; } = 200.0;

        /// <summary>管道外径 Do (mm；若 <= 0 则按 HG/T 20553 对应 DN 自动查表)</summary>
        public double PipeOuterDiaMm { get; set; } = 219.1;

        /// <summary>保温 / 保冷层厚度 (mm)</summary>
        public double InsulationThicknessMm { get; set; } = 80.0;

        /// <summary>介质工作温度 (°C；深冷/保冷管道为负值，如 -104°C、-162°C)</summary>
        public double OperatingTempC { get; set; } = 180.0;

        /// <summary>环境设计温度 (°C，用于保冷防结露最小厚度校验)</summary>
        public double AmbientTempC { get; set; } = 30.0;

        /// <summary>环境设计相对湿度 (%)，用于保冷防结露露点计算</summary>
        public double RelativeHumidityPercent { get; set; } = 80.0;

        // --- 3. 作用荷载与三维热位移 ---
        /// <summary>垂直工作荷载 Fv / Fw (kN，向下为正)</summary>
        public double VerticalLoadKn { get; set; } = 25.0;

        /// <summary>沿管道轴向推力 Fx / Fa (kN，盲板推力/热胀推力/限位力)</summary>
        public double AxialForceKn { get; set; } = 8.0;

        /// <summary>垂直于管道轴线的侧向推力 Fy / Fl (kN，风载/地震/导向力)</summary>
        public double LateralForceKn { get; set; } = 6.0;

        /// <summary>作用弯矩 M (kN·m，固定管架/限位架/立管附着弯矩)</summary>
        public double MomentKnM { get; set; } = 2.5;

        /// <summary>沿管轴向热位移 ΔX (mm)</summary>
        public double ThermalDispXMm { get; set; } = 35.0;

        /// <summary>侧向水平热位移 ΔY (mm)</summary>
        public double ThermalDispYMm { get; set; } = 10.0;

        /// <summary>竖向热位移 ΔZ (mm，向上为正，向下为负)</summary>
        public double ThermalDispZMm { get; set; } = -22.0;

        // --- 4. 材料与部件特征参数 ---
        /// <summary>型钢 / 钢板钢号（GB 50017 表 4.4.1）</summary>
        public SteelGrade SteelGrade { get; set; } = SteelGrade.Q355;

        /// <summary>吊杆 / 拉杆钢材牌号</summary>
        public SteelGrade RodSteelGrade { get; set; } = SteelGrade.Q355;

        /// <summary>焊条型号（GB 50017 表 4.4.5）</summary>
        public WeldElectrode WeldElectrode { get; set; } = WeldElectrode.E50;

        /// <summary>吊杆公称直径 d (mm，如 M12/M16/M20/M24/M30/M36)</summary>
        public double RodDiameterMm { get; set; } = 20.0;

        /// <summary>弹簧刚度 k (N/mm；若 <= 0 则按工作荷载与竖向位移自动从 NB/T 47039 系列选型)</summary>
        public double SpringRateNPerMm { get; set; } = 120.0;

        /// <summary>摩擦系数 μ（PTFE-不锈钢镜面板常取 0.06~0.10；钢对钢滑动常取 0.30）</summary>
        public double FrictionCoeff { get; set; } = 0.08;

        /// <summary>保冷块许用抗压强度 [σ_c] (MPa，高密度 PIR 保冷块常取 0.8~1.5 MPa)</summary>
        public double CryoBlockAllowableMpa { get; set; } = 1.2;

        // --- 5. 几何构造与连接参数 (mm) ---
        /// <summary>支座 / 管托高度 H (mm，如 100/150/200/250)</summary>
        public double SupportHeightMm { get; set; } = 150.0;

        /// <summary>悬臂长度 / 支架跨距 / 吊杆长度 L (mm)</summary>
        public double SpanOrCantileverMm { get; set; } = 1200.0;

        /// <summary>管托 / 支座底板长度 L_shoe (mm)</summary>
        public double ShoeLengthMm { get; set; } = 300.0;

        /// <summary>主承力钢板厚度 t (mm，用于挡块/止推板/腹板/剪力耳板)</summary>
        public double PlateThicknessMm { get; set; } = 12.0;

        /// <summary>角焊缝焊脚尺寸 hf (mm)</summary>
        public double FilletWeldLegMm { get; set; } = 6.0;

        /// <summary>紧固 / 生根螺栓公称直径 M (mm)</summary>
        public int BoltDiameterMm { get; set; } = 16;

        /// <summary>紧固 / 生根螺栓数量 (颗)</summary>
        public int BoltCount { get; set; } = 4;

        /// <summary>螺栓性能等级</summary>
        public BoltGrade BoltGrade { get; set; } = BoltGrade.Grade8_8;

        /// <summary>导向挡块单侧间隙 c (mm，HG/T 21629 常取 2~3 mm)</summary>
        public double GuideClearanceMm { get; set; } = 3.0;

        /// <summary>刚性拉撑 / 防振阻尼器计算长度 L0 (mm)</summary>
        public double BraceLengthMm { get; set; } = 1400.0;

        /// <summary>刚性拉撑撑杆钢管外径 D_b (mm)</summary>
        public double BracePipeOdMm { get; set; } = 60.3;

        /// <summary>刚性拉撑撑杆钢管壁厚 t_b (mm)</summary>
        public double BracePipeWallMm { get; set; } = 4.0;

        /// <summary>销轴直径 d_pin (mm，用于刚性拉撑/防振阻尼器双剪耳板)</summary>
        public double PinDiameterMm { get; set; } = 22.0;

        /// <summary>结构重要性系数 γ0</summary>
        public double ImportanceFactorGamma0 { get; set; } = 1.0;
    }

    /// <summary>
    /// 管道支吊架零件与标准件 BOM 明细项
    /// </summary>
    public sealed class PipeSupportPartItem
    {
        /// <summary>件号（如 1, 2, 3...）</summary>
        public string PartNo { get; set; } = "1";

        /// <summary>零件 / 标准件名称</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>规格型号 / 几何尺寸</summary>
        public string Specification { get; set; } = string.Empty;

        /// <summary>材质（如 Q355B、304、60Si2Mn、PIR 200kg/m³、PTFE）</summary>
        public string Material { get; set; } = string.Empty;

        /// <summary>数量</summary>
        public int Quantity { get; set; } = 1;

        /// <summary>单重 (kg)</summary>
        public double UnitWeightKg { get; set; }

        /// <summary>总重 (kg)</summary>
        public double TotalWeightKg { get; set; }

        /// <summary>依据标准或图号</summary>
        public string StandardRef { get; set; } = string.Empty;

        /// <summary>备注</summary>
        public string Remark { get; set; } = string.Empty;
    }

    /// <summary>
    /// 管道支吊架完整工程计算、规范复核、BOM、二维详图及计算书成果
    /// </summary>
    public sealed class PipeSupportEngineeringResult
    {
        public PipeSupportDesignInput Input { get; set; }
        public DateTime CalculatedAtUtc { get; set; } = DateTime.UtcNow;

        /// <summary>手册选型代号（如 VS60-F-12、PH-20、J1-DN200、G1-DN200、E1-DN250 等）</summary>
        public string SelectedModelCode { get; set; } = string.Empty;

        /// <summary>支吊架中文工程名称</summary>
        public string SupportTypeName { get; set; } = string.Empty;

        /// <summary>适用规范摘要</summary>
        public string ApplicableStandardsSummary { get; set; } = string.Empty;

        /// <summary>关键工程推导参数（用于报告与图签展示）</summary>
        public Dictionary<string, string> KeyParameters { get; set; } = new Dictionary<string, string>();

        /// <summary>分步规范力学计算明细</summary>
        public List<CalculationStep> Steps { get; set; } = new List<CalculationStep>();

        /// <summary>规范复核审查总结果</summary>
        public ConnectionReviewResult Review { get; set; } = new ConnectionReviewResult();

        /// <summary>完整零件与标准件 BOM 清单</summary>
        public List<PipeSupportPartItem> Parts { get; set; } = new List<PipeSupportPartItem>();

        /// <summary>支吊架组件总重 (kg)</summary>
        public double TotalWeightKg { get; set; }

        /// <summary>全项最大应力比 / 利用率 η_max</summary>
        public double MaxUtilizationRatio { get; set; }

        /// <summary>综合安全结论（全部计算步与规范复核无 Fail）</summary>
        public bool IsSafe { get; set; }

        /// <summary>国标 A3 二维深化详图模型</summary>
        public ConnectionDrawingSheet DrawingSheet { get; set; }

        /// <summary>标准 AutoCAD 2000 (AC1015) DXF 文本内容</summary>
        public string DxfContent { get; set; } = string.Empty;

        /// <summary>Legacy 内部 Markdown 文本，仅用于兼容旧调用；用户入口统一输出 HTML + 原生 DWG。</summary>
        public string MarkdownReport { get; set; } = string.Empty;

        /// <summary>打印级 A4 工程计算书与复核报告（HTML）</summary>
        public string HtmlReport { get; set; } = string.Empty;
    }
}
