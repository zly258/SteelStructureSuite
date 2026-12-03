using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// 构件参数 PropertyGrid 模型。
    ///
    /// 它本身不决定哪些字段可见、中文标签叫什么——那些由建模窗口里既有的
    /// 按构件类型的显隐/标签逻辑计算后，通过 <see cref="FieldSpec"/> 传进来。
    /// 这样避免把那 30 种构件类型的映射规则在新旧两处各维护一份。
    ///
    /// 每个字段的读写都直接作用在窗口的 <see cref="SteelStructureParams"/> 上，
    /// PropertyGrid 改完即写入真值对象。
    /// </summary>
    public sealed class StructureParameterModel : ICustomTypeDescriptor
    {
        /// <summary>一个字段的说明：标签、分组、类型、读写委托、是否可见、编辑器类型。</summary>
        public sealed class FieldSpec
        {
            public string Label;
            public string Category;
            public Type ValueType;
            public Func<object> Get;
            public Action<object> Set;
            public bool Visible = true;
            /// <summary>截面字段：使用自定义两级截面选择编辑器。</summary>
            public bool IsSection;
            /// <summary>材质字段：使用标准值下拉。</summary>
            public bool IsMaterial;
            /// <summary>可选自定义类型转换器（用于枚举中文下拉）。</summary>
            public Type ConverterType;
            /// <summary>只读字段。</summary>
            public bool ReadOnly;
            /// <summary>说明文字。</summary>
            public string Description;
        }

        private readonly List<FieldSpec> _fields;

        public StructureParameterModel(List<FieldSpec> fields)
        {
            _fields = fields ?? new List<FieldSpec>();
        }

        public void ReplaceFields(List<FieldSpec> fields)
        {
            _fields.Clear();
            if (fields != null) _fields.AddRange(fields);
        }

        // ---------------- ICustomTypeDescriptor ----------------

        public PropertyDescriptorCollection GetProperties(Attribute[] attributes)
        {
            var props = _fields
                .Where(f => f.Visible && f.Get != null && f.Set != null)
                .Select(f => (PropertyDescriptor)new FieldDescriptor(f))
                .ToArray();
            return new PropertyDescriptorCollection(props);
        }

        public PropertyDescriptorCollection GetProperties() => GetProperties(null);

        public object GetPropertyOwner(PropertyDescriptor pd) => this;
        public string GetClassName() => "构件参数";
        public string GetComponentName() => "构件参数";
        public AttributeCollection GetAttributes() => AttributeCollection.Empty;
        public EventDescriptorCollection GetEvents(Attribute[] attributes) => EventDescriptorCollection.Empty;
        public EventDescriptorCollection GetEvents() => EventDescriptorCollection.Empty;
        public TypeConverter GetConverter() => null;
        public object GetEditor(Type editorBaseType) => null;
        public PropertyDescriptor GetDefaultProperty() => null;
        public EventDescriptor GetDefaultEvent() => null;

        // ---------------- 字段描述符 ----------------

        private sealed class FieldDescriptor : PropertyDescriptor
        {
            private readonly FieldSpec _spec;

            public FieldDescriptor(FieldSpec spec)
                : base(spec.Label, BuildAttributes(spec))
            {
                _spec = spec;
            }

            private static Attribute[] BuildAttributes(FieldSpec spec)
            {
                var attrs = new List<Attribute>
                {
                    new DisplayNameAttribute(spec.Label),
                    new CategoryAttribute(spec.Category ?? "参数"),
                    new ReadOnlyAttribute(spec.ReadOnly)
                };

                if (!string.IsNullOrEmpty(spec.Description))
                    attrs.Add(new DescriptionAttribute(spec.Description));

                if (spec.IsSection)
                    attrs.Add(new EditorAttribute(typeof(SectionSelectEditor), typeof(UITypeEditor)));
                else if (spec.IsMaterial)
                    attrs.Add(new TypeConverterAttribute(typeof(MaterialConverter)));
                else if (spec.ConverterType != null)
                    attrs.Add(new TypeConverterAttribute(spec.ConverterType));

                return attrs.ToArray();
            }

            public override string DisplayName => _spec.Label;
            public override string Category => _spec.Category ?? "参数";
            public override Type ComponentType => typeof(StructureParameterModel);
            public override Type PropertyType => _spec.ValueType;
            public override bool IsReadOnly => _spec.ReadOnly;
            public override bool CanResetValue(object component) => false;
            public override object GetValue(object component) => _spec.Get();
            public override void SetValue(object component, object value)
            {
                if (_spec.ReadOnly) return;
                _spec.Set(value);
            }
            public override void ResetValue(object component) { }
            public override bool ShouldSerializeValue(object component) => true;
        }
    }

    /// <summary>材质标准值下拉（PropertyGrid 自动渲染为下拉框）。</summary>
    public sealed class MaterialConverter : StringConverter
    {
        private static readonly string[] Materials =
            { "Q235B", "Q355B", "Q355D", "Q420B", "S30408", "15CrMoR" };

        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => false;
        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
            => new StandardValuesCollection(Materials);
    }

    /// <summary>柱脚类型中文下拉转换器。</summary>
    public sealed class ColumnBaseTypeConverter : EnumConverter
    {
        public ColumnBaseTypeConverter() : base(typeof(ColumnBaseType)) { }

        public static string ToDisplayName(ColumnBaseType t)
        {
            switch (t)
            {
                case ColumnBaseType.None: return "无基础/垫板";
                case ColumnBaseType.SimplePadPlate: return "简易钢垫板";
                case ColumnBaseType.HingedBasePlate: return "铰接柱脚(底板+螺栓)";
                case ColumnBaseType.RigidStiffenedBase: return "刚接加劲柱脚(四面肋+螺栓)";
                case ColumnBaseType.ShoeBoxBase: return "靴座式柱脚(靴板+顶压板)";
                case ColumnBaseType.ConcretePedestalBase: return "混凝土基础墩+刚接柱脚";
                default: return t.ToString();
            }
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is ColumnBaseType t)
                return ToDisplayName(t);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (ColumnBaseType t in Enum.GetValues(typeof(ColumnBaseType)))
                {
                    if (string.Equals(ToDisplayName(t), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(t.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>截面标高对齐基准中文下拉转换器。</summary>
    public sealed class SectionAlignmentConverter : EnumConverter
    {
        public SectionAlignmentConverter() : base(typeof(SectionAlignment)) { }

        public static string ToDisplayName(SectionAlignment a)
        {
            switch (a)
            {
                case SectionAlignment.Top: return "顶面对齐 (TOS)";
                case SectionAlignment.Bottom: return "底面对齐 (BOS)";
                default: return "截面中心对齐";
            }
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is SectionAlignment a)
                return ToDisplayName(a);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (SectionAlignment a in Enum.GetValues(typeof(SectionAlignment)))
                {
                    if (string.Equals(ToDisplayName(a), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return a;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>管道支吊架生根形式中文下拉转换器。</summary>
    public sealed class SupportRootTypeConverter : EnumConverter
    {
        public SupportRootTypeConverter() : base(typeof(SupportRootType)) { }

        public static string ToDisplayName(SupportRootType t)
        {
            switch (t)
            {
                case SupportRootType.WeldedToSteel: return "钢结构焊接生根(无锚板)";
                case SupportRootType.WallExpansionPlate: return "混凝土锚板+膨胀螺栓 (G2)";
                case SupportRootType.WallChemicalPlate: return "混凝土锚板+化学锚栓 (G3)";
                case SupportRootType.GroundAnchorPlate: return "地面底板+地脚螺栓 (G1)";
                case SupportRootType.EmbeddedPlate: return "预埋钢板+锚筋";
                default: return t.ToString();
            }
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is SupportRootType t)
                return ToDisplayName(t);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (SupportRootType t in Enum.GetValues(typeof(SupportRootType)))
                {
                    if (string.Equals(ToDisplayName(t), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(t.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>管道支吊架配套管卡类型中文下拉转换器。</summary>
    public sealed class PipeClampTypeConverter : EnumConverter
    {
        public PipeClampTypeConverter() : base(typeof(PipeClampType)) { }

        public static string ToDisplayName(PipeClampType t)
        {
            switch (t)
            {
                case PipeClampType.None: return "无管卡(纯型钢支架)";
                case PipeClampType.UBolt: return "U型管卡 (U-Bolt)";
                case PipeClampType.DoubleBoltClamp: return "双螺栓管夹 / 抱箍";
                case PipeClampType.GuideStop: return "导向限位块";
                default: return t.ToString();
            }
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is PipeClampType t)
                return ToDisplayName(t);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (PipeClampType t in Enum.GetValues(typeof(PipeClampType)))
                {
                    if (string.Equals(ToDisplayName(t), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(t.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }
}
