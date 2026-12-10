using System;
using System.ComponentModel;
using System.Globalization;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>轴网类型中文下拉转换器。</summary>
    public sealed class AxisGridModeConverter : EnumConverter
    {
        public AxisGridModeConverter() : base(typeof(AxisGridMode)) { }

        public static string ToDisplayName(AxisGridMode m) =>
            m == AxisGridMode.ThreeDimensional ? "三维轴网（含标高）" : "二维轴网（平面）";

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType) =>
            destinationType == typeof(string) && value is AxisGridMode m
                ? ToDisplayName(m)
                : base.ConvertTo(context, culture, value, destinationType);

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (AxisGridMode m in Enum.GetValues(typeof(AxisGridMode)))
                {
                    if (string.Equals(ToDisplayName(m), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(m.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return m;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>轴网坡度方向中文下拉转换器。</summary>
    public sealed class AxisGridSlopeDirectionConverter : EnumConverter
    {
        public AxisGridSlopeDirectionConverter() : base(typeof(AxisGridSlopeDirection)) { }

        public static string ToDisplayName(AxisGridSlopeDirection d) =>
            d == AxisGridSlopeDirection.AlongY ? "沿 Y 向起坡" : "沿 X 向起坡";

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType) =>
            destinationType == typeof(string) && value is AxisGridSlopeDirection d
                ? ToDisplayName(d)
                : base.ConvertTo(context, culture, value, destinationType);

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (AxisGridSlopeDirection d in Enum.GetValues(typeof(AxisGridSlopeDirection)))
                {
                    if (string.Equals(ToDisplayName(d), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(d.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return d;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>Y 向轴号编号方式中文下拉转换器。</summary>
    public sealed class AxisGridLabelModeConverter : EnumConverter
    {
        public AxisGridLabelModeConverter() : base(typeof(AxisGridLabelMode)) { }

        public static string ToDisplayName(AxisGridLabelMode m) =>
            m == AxisGridLabelMode.Alphabetic ? "字母轴号 (A,B,C)" : "数字轴号 (1,2,3)";

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType) =>
            destinationType == typeof(string) && value is AxisGridLabelMode m
                ? ToDisplayName(m)
                : base.ConvertTo(context, culture, value, destinationType);

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (AxisGridLabelMode m in Enum.GetValues(typeof(AxisGridLabelMode)))
                {
                    if (string.Equals(ToDisplayName(m), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(m.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return m;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>轴号编号位数（1~3）中文下拉转换器。</summary>
    public sealed class AxisGridNumberDigitsConverter : TypeConverter
    {
        private static readonly int[] Values = { 1, 2, 3 };

        public static string ToDisplayName(int digits)
        {
            switch (digits)
            {
                case 2: return "2 位";
                case 3: return "3 位";
                default: return "1 位";
            }
        }

        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => true;
        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
            => new StandardValuesCollection(Values);

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is int digits)
                return ToDisplayName(digits);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is int i) return i;
            if (value is string s)
            {
                foreach (int digits in Values)
                {
                    if (string.Equals(ToDisplayName(digits), s, StringComparison.OrdinalIgnoreCase))
                        return digits;
                }
                if (int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                    return parsed;
            }
            return base.ConvertFrom(context, culture, value);
        }
    }
}
