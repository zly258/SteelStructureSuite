using System;
using System.Collections.Generic;
using System.Linq;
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
        public string Material { get; private set; } = MaterialCatalogService.DefaultMaterialName;
        public SectionAlignment SectionAlign { get; private set; } = SectionAlignment.Center;
        public SectionPlacementOrientation SectionOrientation { get; private set; } = SectionPlacementOrientation.Vertical;
        public PlanBaselineAlignment PlanAlign { get; private set; } = PlanBaselineAlignment.Center;
        public bool AutoGroupAsAssembly { get; private set; } = true;
        public bool DeleteSourceLines { get; private set; }

        private readonly List<string> _sections;
        private readonly List<string> _materials;

        public LineToSteelWindow(int totalSegments, int columnCount, int beamCount, int braceCount, int arcCount = 0)
        {
            InitializeComponent();
            string arcNote = arcCount > 0 ? $"，弧线/圆 {arcCount} 段" : string.Empty;
            TxtSummary.Text =
                $"共识别 {totalSegments + arcCount} 条有效图元：竖向立柱 {columnCount} 根，水平横杆 {beamCount} 根，斜向支撑 {braceCount} 根{arcNote}。";

            _sections = SectionCatalogService.GetAllNames();
            CmbColSection.ItemsSource = _sections;
            CmbBeamSection.ItemsSource = _sections;
            CmbBraceSection.ItemsSource = _sections;

            _materials = MaterialCatalogService.GetMaterialNames();
            CmbMaterial.ItemsSource = _materials;

            RestoreSettings();
            UpdateUniformState();
            if (beamCount + braceCount == 0)
            {
                PanelAlign.IsEnabled = false;
                PanelPlanAlign.IsEnabled = false;
                PanelAlign.ToolTip = "当前仅选中竖向立柱，标高对齐仅适用于横杆/斜撑";
                PanelPlanAlign.ToolTip = "当前仅选中竖向立柱，平面基线对齐仅适用于横杆/斜撑";
            }

            UserSettings.RestoreWindowState(this, "LineToSteelWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "LineToSteelWindow");
        }

        private string ResolveItem(List<string> items, string candidate, string fallback)
        {
            if (items == null || items.Count == 0) return fallback;
            var hit = items.FirstOrDefault(x => string.Equals(x, candidate, StringComparison.OrdinalIgnoreCase));
            if (hit != null) return hit;
            var fb = items.FirstOrDefault(x => string.Equals(x, fallback, StringComparison.OrdinalIgnoreCase));
            return fb ?? items[0];
        }

        private void RestoreSettings()
        {
            ChkUniformSection.IsChecked = UserSettings.GetBool("Line2Steel.Uniform", false);
            CmbColSection.SelectedItem = ResolveItem(_sections, UserSettings.GetString("Line2Steel.ColSection", "HW200x200x8x12"), "HW200x200x8x12");
            CmbBeamSection.SelectedItem = ResolveItem(_sections, UserSettings.GetString("Line2Steel.BeamSection", "HN200x100x5.5x8"), "HN200x100x5.5x8");
            CmbBraceSection.SelectedItem = ResolveItem(_sections, UserSettings.GetString("Line2Steel.BraceSection", "L100x100x8"), "L100x100x8");

            string savedMat = MaterialCatalogService.ResolveOrDefault(UserSettings.GetString("Line2Steel.Material", MaterialCatalogService.DefaultMaterialName)).Name;
            CmbMaterial.SelectedItem = ResolveItem(_materials, savedMat, MaterialCatalogService.DefaultMaterialName);

            int alignIdx = UserSettings.GetInt("Line2Steel.Align", 0);
            if (alignIdx == 1) RbAlignTop.IsChecked = true;
            else if (alignIdx == 2) RbAlignBottom.IsChecked = true;
            else RbAlignCenter.IsChecked = true;

            int orientIdx = UserSettings.GetInt("Line2Steel.Orientation", 0);
            if (orientIdx == 1) RbOrient90.IsChecked = true;
            else if (orientIdx == 2) RbOrient180.IsChecked = true;
            else if (orientIdx == 3) RbOrient270.IsChecked = true;
            else RbOrient0.IsChecked = true;

            int planAlignIdx = UserSettings.GetInt("Line2Steel.PlanAlign", 0);
            if (planAlignIdx == 1) RbPlanLeft.IsChecked = true;
            else if (planAlignIdx == 2) RbPlanRight.IsChecked = true;
            else RbPlanCenter.IsChecked = true;

            ChkAutoGroup.IsChecked = UserSettings.GetBool("Line2Steel.AutoGroup", true);
            ChkDeleteSourceLines.IsChecked = UserSettings.GetBool("Line2Steel.DeleteSource", false);
        }

        private int GetAlignIndex() => RbAlignTop.IsChecked == true ? 1 : (RbAlignBottom.IsChecked == true ? 2 : 0);
        private int GetOrientIndex() => RbOrient90.IsChecked == true ? 1 : (RbOrient180.IsChecked == true ? 2 : (RbOrient270.IsChecked == true ? 3 : 0));
        private int GetPlanAlignIndex() => RbPlanLeft.IsChecked == true ? 1 : (RbPlanRight.IsChecked == true ? 2 : 0);

        private void SaveSettings()
        {
            UserSettings.SetBool("Line2Steel.Uniform", ChkUniformSection.IsChecked == true);
            UserSettings.SetString("Line2Steel.ColSection", ColumnSection);
            UserSettings.SetString("Line2Steel.BeamSection", BeamSection);
            UserSettings.SetString("Line2Steel.BraceSection", BraceSection);
            UserSettings.SetString("Line2Steel.Material", Material);
            UserSettings.SetInt("Line2Steel.Align", GetAlignIndex());
            UserSettings.SetInt("Line2Steel.Orientation", GetOrientIndex());
            UserSettings.SetInt("Line2Steel.PlanAlign", GetPlanAlignIndex());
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
                CmbBeamSection.SelectedItem = CmbColSection.SelectedItem;
                CmbBraceSection.SelectedItem = CmbColSection.SelectedItem;
            }
        }

        private void UpdateUniformState()
        {
            if (CmbBeamSection == null || CmbBraceSection == null) return;
            bool uniform = ChkUniformSection.IsChecked == true;
            CmbBeamSection.IsEnabled = !uniform;
            CmbBraceSection.IsEnabled = !uniform;
            if (uniform && CmbColSection.SelectedItem != null)
            {
                CmbBeamSection.SelectedItem = CmbColSection.SelectedItem;
                CmbBraceSection.SelectedItem = CmbColSection.SelectedItem;
            }
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            string colSel = CmbColSection.SelectedItem as string;
            ColumnSection = string.IsNullOrWhiteSpace(colSel) ? "HW200x200x8x12" : colSel.Trim();
            if (ChkUniformSection.IsChecked == true)
            {
                BeamSection = ColumnSection;
                BraceSection = ColumnSection;
            }
            else
            {
                string beamSel = CmbBeamSection.SelectedItem as string;
                string braceSel = CmbBraceSection.SelectedItem as string;
                BeamSection = string.IsNullOrWhiteSpace(beamSel) ? ColumnSection : beamSel.Trim();
                BraceSection = string.IsNullOrWhiteSpace(braceSel) ? ColumnSection : braceSel.Trim();
            }

            string matSel = CmbMaterial.SelectedItem as string;
            Material = MaterialCatalogService.ResolveOrDefault(matSel).Name;
            switch (GetAlignIndex())
            {
                case 1: SectionAlign = SectionAlignment.Top; break;
                case 2: SectionAlign = SectionAlignment.Bottom; break;
                default: SectionAlign = SectionAlignment.Center; break;
            }
            SectionOrientation = (SectionPlacementOrientation)GetOrientIndex();
            switch (GetPlanAlignIndex())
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
