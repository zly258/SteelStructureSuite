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

        /// <summary>加载已有斜撑系统记录用于双击/SS_EDIT整体修改形式与截面。</summary>
        public void LoadForEdit(int pattern, string sectionName, string materialName, double bottomOffsetMm, double topOffsetMm, bool autoTrim, bool isDetached)
        {
            Title = isDetached ? "修改立面斜撑（原关联立柱已删除，按缓存编辑）" : "修改立面斜撑形式与截面";
            RbByColumns.IsChecked = true;
            ChkAutoGroup.IsEnabled = false;

            switch (pattern)
            {
                case 0: RbPatForward.IsChecked = true; break;
                case 1: RbPatBackward.IsChecked = true; break;
                case 2: RbPatChevronUp.IsChecked = true; break;
                case 3: RbPatChevronDown.IsChecked = true; break;
                case 4: RbPatCrossX.IsChecked = true; break;
                case 5: RbPatKnee.IsChecked = true; break;
            }

            TxtBottomOffset.Text = bottomOffsetMm.ToString("F0", CultureInfo.InvariantCulture);
            TxtTopOffset.Text = topOffsetMm.ToString("F0", CultureInfo.InvariantCulture);
            ChkAutoTrim.IsChecked = autoTrim;

            if (!string.IsNullOrWhiteSpace(sectionName))
                CmbSection.SelectedItem = sectionName;

            if (materialName == "Q355B") RbMatQ355B.IsChecked = true;
            else if (materialName == "304") RbMat304.IsChecked = true;
            else if (materialName == "316L") RbMat316L.IsChecked = true;
            else RbMatQ235B.IsChecked = true;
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
                    MessageBox.Show(this, "下端偏移请输入非负数值 (mm)。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (!double.TryParse(TxtTopOffset.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double top) || top < 0)
                {
                    MessageBox.Show(this, "上端偏移请输入非负数值 (mm)。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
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
