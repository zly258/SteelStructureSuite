using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    public partial class LineToSteelWindow : Window
    {
        public string ColumnSection { get; private set; } = "HW200x200x8x12";
        public string BeamSection { get; private set; } = "HN200x100x5.5x8";
        public string BraceSection { get; private set; } = "L100x100x8";
        public string Material { get; private set; } = "Q355B";
        public SectionAlignment SectionAlign { get; private set; } = SectionAlignment.Center;
        public SectionPlacementOrientation SectionOrientation { get; private set; } = SectionPlacementOrientation.Vertical;
        public PlanBaselineAlignment PlanAlign { get; private set; } = PlanBaselineAlignment.Center;
        public bool AutoGroupAsAssembly { get; private set; } = true;
        public bool DeleteSourceLines { get; private set; }

        public LineToSteelWindow(int totalSegments, int columnCount, int beamCount, int braceCount, int arcCount = 0)
        {
            InitializeComponent();
            string arcNote = arcCount > 0 ? $"，弧线/圆 {arcCount} 段" : string.Empty;
            TxtSummary.Text =
                $"共识别 {totalSegments + arcCount} 条有效图元：竖向立柱 {columnCount} 根，水平横杆 {beamCount} 根，斜向支撑 {braceCount} 根{arcNote}。";

            List<string> sections = SectionCatalogService.GetAllNames();
            foreach (string s in sections)
            {
                CmbColSection.Items.Add(s);
                CmbBeamSection.Items.Add(s);
                CmbBraceSection.Items.Add(s);
            }

            foreach (string mat in new[] { "Q355B", "Q235B", "Q345B", "Q390B", "304", "316L" })
                CmbMaterial.Items.Add(mat);

            CmbAlign.Items.Add("中心对齐（中心线与辅助线重合）");
            CmbAlign.Items.Add("顶面对齐（梁顶与辅助线重合）");
            CmbAlign.Items.Add("底面对齐（梁底与辅助线重合）");

            CmbOrientation.Items.Add("侧立（默认，腹板竖直）");
            CmbOrientation.Items.Add("平放 90°");
            CmbOrientation.Items.Add("侧立翻转 180°");
            CmbOrientation.Items.Add("平放 270°");

            CmbPlanAlign.Items.Add("中心对齐（型钢中心线与基线重合）");
            CmbPlanAlign.Items.Add("左侧对齐（基线贴合型钢左侧面）");
            CmbPlanAlign.Items.Add("右侧对齐（基线贴合型钢右侧面）");

            RestoreSettings();
            UpdateUniformState();
            if (beamCount + braceCount == 0)
            {
                CmbAlign.IsEnabled = false;
                CmbPlanAlign.IsEnabled = false;
                CmbAlign.ToolTip = "当前仅选中竖向立柱，标高对齐仅适用于横杆/斜撑";
                CmbPlanAlign.ToolTip = "当前仅选中竖向立柱，平面基线对齐仅适用于横杆/斜撑";
            }

            UserSettings.RestoreWindowState(this, "LineToSteelWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "LineToSteelWindow");
        }

        private void RestoreSettings()
        {
            ChkUniformSection.IsChecked = UserSettings.GetBool("Line2Steel.Uniform", false);
            CmbColSection.Text = UserSettings.GetString("Line2Steel.ColSection", "HW200x200x8x12");
            CmbBeamSection.Text = UserSettings.GetString("Line2Steel.BeamSection", "HN200x100x5.5x8");
            CmbBraceSection.Text = UserSettings.GetString("Line2Steel.BraceSection", "L100x100x8");
            CmbMaterial.Text = UserSettings.GetString("Line2Steel.Material", "Q355B");
            int alignIdx = UserSettings.GetInt("Line2Steel.Align", 0);
            CmbAlign.SelectedIndex = Math.Max(0, Math.Min(2, alignIdx));
            int orientIdx = UserSettings.GetInt("Line2Steel.Orientation", 0);
            CmbOrientation.SelectedIndex = Math.Max(0, Math.Min(3, orientIdx));
            int planAlignIdx = UserSettings.GetInt("Line2Steel.PlanAlign", 0);
            CmbPlanAlign.SelectedIndex = Math.Max(0, Math.Min(2, planAlignIdx));
            ChkAutoGroup.IsChecked = UserSettings.GetBool("Line2Steel.AutoGroup", true);
            ChkDeleteSourceLines.IsChecked = UserSettings.GetBool("Line2Steel.DeleteSource", false);
        }

        private void SaveSettings()
        {
            UserSettings.SetBool("Line2Steel.Uniform", ChkUniformSection.IsChecked == true);
            UserSettings.SetString("Line2Steel.ColSection", ColumnSection);
            UserSettings.SetString("Line2Steel.BeamSection", BeamSection);
            UserSettings.SetString("Line2Steel.BraceSection", BraceSection);
            UserSettings.SetString("Line2Steel.Material", Material);
            UserSettings.SetInt("Line2Steel.Align", CmbAlign.SelectedIndex);
            UserSettings.SetInt("Line2Steel.Orientation", CmbOrientation.SelectedIndex);
            UserSettings.SetInt("Line2Steel.PlanAlign", CmbPlanAlign.SelectedIndex);
            UserSettings.SetBool("Line2Steel.AutoGroup", AutoGroupAsAssembly);
            UserSettings.SetBool("Line2Steel.DeleteSource", DeleteSourceLines);
            UserSettings.Save();
        }

        private void OnUniformChanged(object sender, RoutedEventArgs e)
        {
            UpdateUniformState();
        }

        private void OnColSectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ChkUniformSection.IsChecked == true && CmbColSection.SelectedItem != null)
            {
                string sel = CmbColSection.SelectedItem.ToString();
                CmbBeamSection.Text = sel;
                CmbBraceSection.Text = sel;
            }
        }

        private void UpdateUniformState()
        {
            if (CmbBeamSection == null || CmbBraceSection == null) return;
            bool uniform = ChkUniformSection.IsChecked == true;
            CmbBeamSection.IsEnabled = !uniform;
            CmbBraceSection.IsEnabled = !uniform;
            if (uniform)
            {
                CmbBeamSection.Text = CmbColSection.Text;
                CmbBraceSection.Text = CmbColSection.Text;
            }
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            ColumnSection = string.IsNullOrWhiteSpace(CmbColSection.Text) ? "HW200x200x8x12" : CmbColSection.Text.Trim();
            if (ChkUniformSection.IsChecked == true)
            {
                BeamSection = ColumnSection;
                BraceSection = ColumnSection;
            }
            else
            {
                BeamSection = string.IsNullOrWhiteSpace(CmbBeamSection.Text) ? ColumnSection : CmbBeamSection.Text.Trim();
                BraceSection = string.IsNullOrWhiteSpace(CmbBraceSection.Text) ? ColumnSection : CmbBraceSection.Text.Trim();
            }

            Material = string.IsNullOrWhiteSpace(CmbMaterial.Text) ? "Q355B" : CmbMaterial.Text.Trim();
            switch (CmbAlign.SelectedIndex)
            {
                case 1: SectionAlign = SectionAlignment.Top; break;
                case 2: SectionAlign = SectionAlignment.Bottom; break;
                default: SectionAlign = SectionAlignment.Center; break;
            }
            SectionOrientation = (SectionPlacementOrientation)Math.Max(0, Math.Min(3, CmbOrientation.SelectedIndex));
            switch (CmbPlanAlign.SelectedIndex)
            {
                case 1: PlanAlign = PlanBaselineAlignment.Left; break;
                case 2: PlanAlign = PlanBaselineAlignment.Right; break;
                default: PlanAlign = PlanBaselineAlignment.Center; break;
            }
            AutoGroupAsAssembly = ChkAutoGroup.IsChecked == true;
            DeleteSourceLines = ChkDeleteSourceLines.IsChecked == true;

            SaveSettings();
            DialogResult = true;
            Close();
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
