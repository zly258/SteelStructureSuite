using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Templates
{
    /// <summary>
    /// 一条参数模板：完整保存一个参数化构件的全部可编辑参数（含截面类型 + 截面代号），
    /// 可在建模窗口里一键套用，也可跨构件类型作为「通用模板」使用。
    /// </summary>
    public sealed class StructureTemplate
    {
        /// <summary>稳定唯一标识，用于重命名/覆盖时定位。</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>模板名称（用户可见，同一构件类型内唯一）。</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>备注说明。</summary>
        public string Note { get; set; } = string.Empty;

        /// <summary>所属构件类型。为 null 表示「通用模板」，可在任意类型下套用。</summary>
        public ParametricStructureType? StructureType { get; set; }

        /// <summary>是否为内置预设模板（自带的三种预设，只读，不随用户模板文件删除）。</summary>
        public bool IsBuiltIn { get; set; }

        /// <summary>创建时间。</summary>
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>最后修改时间。</summary>
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        /// <summary>立柱/主材截面类型（与 Parameters.ColumnSection 成对保存）。</summary>
        public SectionShapeType? ColumnSectionType { get; set; }

        /// <summary>主梁截面类型（与 Parameters.BeamSection 成对保存）。</summary>
        public SectionShapeType? BeamSectionType { get; set; }

        /// <summary>斜撑/次梁截面类型（与 Parameters.BraceSection 成对保存）。</summary>
        public SectionShapeType? BraceSectionType { get; set; }

        /// <summary>参数快照（只保存与几何/材料相关的字段）。</summary>
        public SteelStructureParams Parameters { get; set; } = new SteelStructureParams();

        /// <summary>是否通用模板（不限构件类型）。</summary>
        public bool IsGeneric => !StructureType.HasValue;

        public StructureTemplate Clone()
        {
            return new StructureTemplate
            {
                Id = Id,
                Name = Name,
                Note = Note,
                StructureType = StructureType,
                IsBuiltIn = IsBuiltIn,
                CreatedAt = CreatedAt,
                UpdatedAt = UpdatedAt,
                ColumnSectionType = ColumnSectionType,
                BeamSectionType = BeamSectionType,
                BraceSectionType = BraceSectionType,
                Parameters = Parameters?.Clone() ?? new SteelStructureParams()
            };
        }

        /// <summary>从当前构件参数生成一条模板（自动记录各截面的类型 + 名称）。</summary>
        public static StructureTemplate FromParams(SteelStructureParams source, string name, string note, bool generic = false)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            SteelStructureParams snapshot = source.Clone();
            // 模板不应携带位号与插入点，套用后由使用者重新决定
            snapshot.Tag = string.Empty;
            snapshot.Origin = Autodesk.AutoCAD.Geometry.Point3d.Origin;
            snapshot.RotationRad = 0.0;
            snapshot.UseCurveFrame = false;

            return new StructureTemplate
            {
                Name = name?.Trim() ?? string.Empty,
                Note = note?.Trim() ?? string.Empty,
                StructureType = generic ? (ParametricStructureType?)null : source.StructureType,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                ColumnSectionType = ResolveShapeType(snapshot.ColumnSection),
                BeamSectionType = ResolveShapeType(snapshot.BeamSection),
                BraceSectionType = ResolveShapeType(snapshot.BraceSection),
                Parameters = snapshot
            };
        }

        private static SectionShapeType? ResolveShapeType(string sectionName)
        {
            var prof = SectionCatalogService.TryFindByName(sectionName);
            return prof?.Shape;
        }

        /// <summary>把模板套用到目标参数对象（保留目标原有位号、插入点；通用模板保留原结构类型）。</summary>
        public void ApplyTo(SteelStructureParams target)
        {
            if (target == null || Parameters == null) return;

            string keepTag = target.Tag;
            ParametricStructureType keepType = target.StructureType;
            var keepOrigin = target.Origin;
            double keepRotation = target.RotationRad;
            bool keepCurveFrame = target.UseCurveFrame;
            var keepFrameX = target.FrameX;
            var keepFrameZ = target.FrameZ;

            // 若模板本身未配置柱脚而目标柱已有柱脚，则保留目标柱的柱脚配置，避免修改/套模板导致柱脚丢失
            bool preserveBase = Parameters.BaseType == ColumnBaseType.None && target.BaseType != ColumnBaseType.None;
            ColumnBaseType keepBaseType = target.BaseType;
            double keepPlateT = target.BasePlateThickness;
            double keepPlateM = target.BasePlateMargin;
            double keepStiffH = target.BaseStiffenerHeight;
            double keepBoltD = target.AnchorBoltDia;
            int keepBoltN = target.AnchorBoltCount;
            double keepPedW = target.PedestalWidth;
            double keepPedL = target.PedestalLength;
            double keepPedD = target.PedestalDepth;

            target.CopyFrom(Parameters);

            target.Tag = keepTag;
            if (IsGeneric) target.StructureType = keepType;
            target.Origin = keepOrigin;
            target.RotationRad = keepRotation;
            target.UseCurveFrame = keepCurveFrame;
            target.FrameX = keepFrameX;
            target.FrameZ = keepFrameZ;

            if (preserveBase)
            {
                target.BaseType = keepBaseType;
                target.BasePlateThickness = keepPlateT;
                target.BasePlateMargin = keepPlateM;
                target.BaseStiffenerHeight = keepStiffH;
                target.AnchorBoltDia = keepBoltD;
                target.AnchorBoltCount = keepBoltN;
                target.PedestalWidth = keepPedW;
                target.PedestalLength = keepPedL;
                target.PedestalDepth = keepPedD;
            }
        }

        public override string ToString()
        {
            return string.IsNullOrEmpty(Name) ? "(未命名模板)" : Name;
        }
    }
}
