using System.Globalization;
using System.Linq;
using System.Windows;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Views
{
    public enum BracePattern
    {
        SingleForward = 0,
        SingleBackward = 1,
        ChevronUp = 2,
        ChevronDown = 3,
        CrossX = 4,
        KneeBraces = 5
    }

    public partial class BracePlacementWindow : Window
    {
        public bool UseColumnSelection => RbByColumns.IsChecked == true;
        public BracePattern SelectedPattern
        {
            get
            {
                if (RbPatBackward.IsChecked == true) return BracePattern.SingleBackward;
                if (RbPatChevronUp.IsChecked == true) return BracePattern.ChevronUp;
                if (RbPatChevronDown.IsChecked == true) return BracePattern.ChevronDown;
                if (RbPatCrossX.IsChecked == true) return BracePattern.CrossX;
                if (RbPatKnee.IsChecked == true) return BracePattern.KneeBraces;
                return BracePattern.SingleForward;
            }
        }
        public double BottomOffsetMm { get; private set; } = 150.0;
        public double TopOffsetMm { get; private set; } = 150.0;
        public bool AutoTrimToColumns => ChkAutoTrim.IsChecked == true;
        public bool AutoGroupAssembly => ChkAutoGroup.IsChecked == true;
        public string SectionName { get; private set; } = "L75x6";
        public string MaterialName { get; private set; } = "Q235B";

        public BracePlacementWindow()
        {
            InitializeComponent();
            var sections = SectionCatalogService.GetAllNames();
            CmbSection.ItemsSource = sections;
            string preferred = sections.FirstOrDefault(n => n == "L75x6")
                            ?? sections.FirstOrDefault(n => n.StartsWith("L"))
                            ?? sections.FirstOrDefault();
            if (!string.IsNullOrEmpty(preferred))
                CmbSection.SelectedItem = preferred;
        }

        private void OnModeChanged(object sender, RoutedEventArgs e)
        {
            if (GrpColumnMode == null) return;
            GrpColumnMode.IsEnabled = RbByColumns.IsChecked == true;
            GrpColumnMode.Opacity = RbByColumns.IsChecked == true ? 1.0 : 0.55;
        }

        private void OnOkClick(object sender, RoutedEventArgs e)
        {
            if (UseColumnSelection)
            {
                if (!double.TryParse(TxtBottomOffset.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double bot) || bot < 0)
                {
                    MessageBox.Show("下端偏移请输入非负数值 (mm)。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (!double.TryParse(TxtTopOffset.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double top) || top < 0)
                {
                    MessageBox.Show("上端偏移请输入非负数值 (mm)。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                BottomOffsetMm = bot;
                TopOffsetMm = top;
            }

            SectionName = CmbSection.SelectedItem as string ?? "L75x6";
            if (RbMatQ355B.IsChecked == true) MaterialName = "Q355B";
            else if (RbMat304.IsChecked == true) MaterialName = "304";
            else if (RbMat316L.IsChecked == true) MaterialName = "316L";
            else MaterialName = "Q235B";

            DialogResult = true;
            Close();
        }
    }
}
