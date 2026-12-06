namespace SteelStructureSuite.Domain.Connection
{
    /// <summary>钢结构深化节点类型（12 类全覆盖，参照 16G519 / GB 50017-2017 / GB 51022-2015 / JGJ 99-2015）</summary>
    public enum ConnectionType
    {
        /// <summary>1. 梁-柱外伸/平齐端板高强螺栓刚接（16G519 / GB 51022）</summary>
        BeamColumnEndPlateMoment = 0,

        /// <summary>2. 梁-柱栓焊混合刚接（翼缘全熔透焊 + 腹板高强螺栓剪力板，16G519）</summary>
        BeamColumnWeldedBoltedMoment = 1,

        /// <summary>3. 主梁-次梁剪力板高强螺栓铰接（含次梁翼缘切角，16G519）</summary>
        BeamToBeamShearPlate = 2,

        /// <summary>4. 支撑节点板高强螺栓/焊接连接（16G519 / GB 50017）</summary>
        BraceGussetPlate = 3,

        /// <summary>5. 梁现场高强螺栓拼接节点（翼缘+腹板双面拼接板，16G519）</summary>
        BeamSpliceBolted = 4,

        /// <summary>6. 外露式柱脚底板、加劲肋、抗剪键与锚栓深化节点（GB 50017 / GB 51022）</summary>
        ColumnBasePlate = 5,

        /// <summary>7. 梁-柱双角钢高强螺栓铰接节点（16G519 / GB 50017 第 11.4 节）</summary>
        BeamColumnDoubleAngleShear = 6,

        /// <summary>8. 钢柱现场高强螺栓拼接节点（含变截面填板，16G519 / GB 50017 第 12.2 节）</summary>
        ColumnSpliceBolted = 7,

        /// <summary>9. 门式刚架屋脊双坡外伸端板高强螺栓拼接节点（GB 51022-2015 第 10.2 节）</summary>
        PortalFrameRidgeEndPlate = 8,

        /// <summary>10. 钢柱悬臂牛腿/托座深化节点（GB 50017-2017 / 16G519）</summary>
        CantileverCorbelBracket = 9,

        /// <summary>11. 圆管/方管直接相贯焊接 K/T/Y 型管节点（GB 50017-2017 第 13 章）</summary>
        TubularKTJointWelded = 10,

        /// <summary>12. 埋入式/插入式钢柱脚深化节点（GB 50017-2017 第 12.7 节 / JGJ 99-2015）</summary>
        ColumnBaseEmbedded = 11
    }

    /// <summary>螺栓连接类型（GB 50017-2017 第 11.4 节）</summary>
    public enum BoltConnectionKind
    {
        HighStrengthFriction = 0,
        HighStrengthBearing = 1,
        OrdinaryBolt = 2,
        AnchorBolt = 3
    }

    /// <summary>螺栓性能等级</summary>
    public enum BoltGrade
    {
        Grade10_9S = 0,
        Grade8_8S = 1,
        Grade4_6 = 2,
        Grade4_8 = 3,
        Grade8_8 = 4,
        AnchorQ235 = 5,
        AnchorQ355 = 6
    }

    /// <summary>钢材牌号（GB 50017-2017 表 4.4.1）</summary>
    public enum SteelGrade
    {
        Q235 = 0,
        Q355 = 1,
        Q390 = 2,
        Q420 = 3,
        Q460 = 4
    }

    /// <summary>焊条型号（GB 50017-2017 表 4.4.5）</summary>
    public enum WeldElectrode
    {
        E43 = 0,
        E50 = 1,
        E55 = 2
    }

    /// <summary>摩擦面处理方式（GB 50017-2017 表 11.4.2-2）</summary>
    public enum SurfaceTreatment
    {
        Sandblasted = 0,
        SandblastedZincRich = 1,
        SandblastedRust = 2,
        WireBrushed = 3
    }

    /// <summary>焊缝质量等级（GB 50661-2011 / GB 50205-2020）</summary>
    public enum WeldQualityGrade
    {
        Grade1 = 1,
        Grade2 = 2,
        Grade3 = 3
    }

    /// <summary>复核与验算结论状态</summary>
    public enum CheckSeverity
    {
        Pass = 0,
        Warning = 1,
        Fail = 2
    }
}
