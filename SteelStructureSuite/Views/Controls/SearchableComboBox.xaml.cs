using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// 可搜索下拉框控件（用于替代项数较多的普通 ComboBox，避免长列表难找）。
    /// 支持 ItemsSource / SelectedItem / DisplayMemberPath / SelectionChanged。
    /// </summary>
    public partial class SearchableComboBox : UserControl
    {
        private bool _suppressSelectionEvent;
        private readonly List<object> _allItems = new List<object>();

        public static readonly DependencyProperty ItemsSourceProperty =
            DependencyProperty.Register(nameof(ItemsSource), typeof(IEnumerable), typeof(SearchableComboBox),
                new PropertyMetadata(null, OnItemsSourceChanged));

        public static readonly DependencyProperty SelectedItemProperty =
            DependencyProperty.Register(nameof(SelectedItem), typeof(object), typeof(SearchableComboBox),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedItemChanged));

        public static readonly DependencyProperty DisplayMemberPathProperty =
            DependencyProperty.Register(nameof(DisplayMemberPath), typeof(string), typeof(SearchableComboBox),
                new PropertyMetadata(string.Empty, OnDisplayMemberPathChanged));

        public static readonly DependencyProperty IsDropDownOpenProperty =
            DependencyProperty.Register(nameof(IsDropDownOpen), typeof(bool), typeof(SearchableComboBox),
                new PropertyMetadata(false, OnIsDropDownOpenChanged));

        public event SelectionChangedEventHandler SelectionChanged;

        public IEnumerable ItemsSource
        {
            get => (IEnumerable)GetValue(ItemsSourceProperty);
            set => SetValue(ItemsSourceProperty, value);
        }

        public object SelectedItem
        {
            get => GetValue(SelectedItemProperty);
            set => SetValue(SelectedItemProperty, value);
        }

        public string DisplayMemberPath
        {
            get => (string)GetValue(DisplayMemberPathProperty);
            set => SetValue(DisplayMemberPathProperty, value);
        }

        public bool IsDropDownOpen
        {
            get => (bool)GetValue(IsDropDownOpenProperty);
            set => SetValue(IsDropDownOpenProperty, value);
        }

        public SearchableComboBox()
        {
            InitializeComponent();
        }

        private static void OnItemsSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SearchableComboBox ctrl) ctrl.RebuildItems();
        }

        private static void OnSelectedItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SearchableComboBox ctrl) ctrl.SyncSelectedFromProperty(e.OldValue, e.NewValue);
        }

        private static void OnDisplayMemberPathChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SearchableComboBox ctrl)
            {
                ctrl.LstItems.DisplayMemberPath = ctrl.DisplayMemberPath;
                ctrl.UpdateDisplayText();
            }
        }

        private static void OnIsDropDownOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SearchableComboBox ctrl && e.NewValue is bool open && open)
            {
                ctrl.TxtSearch.Text = string.Empty;
                ctrl.ApplyFilter(string.Empty);
                ctrl.Dispatcher.BeginInvoke(new Action(() =>
                {
                    ctrl.TxtSearch.Focus();
                    ctrl.TxtSearch.SelectAll();
                }));
            }
        }

        private void RebuildItems()
        {
            _allItems.Clear();
            if (ItemsSource != null)
            {
                foreach (object item in ItemsSource)
                {
                    if (item != null) _allItems.Add(item);
                }
            }
            LstItems.DisplayMemberPath = DisplayMemberPath;
            ApplyFilter(TxtSearch?.Text);
            UpdateDisplayText();
        }

        private void ApplyFilter(string keyword)
        {
            string q = (keyword ?? string.Empty).Trim();
            IEnumerable<object> filtered = string.IsNullOrEmpty(q)
                ? _allItems
                : _allItems.Where(item => GetItemText(item).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);

            _suppressSelectionEvent = true;
            LstItems.ItemsSource = filtered.ToList();
            if (SelectedItem != null)
            {
                LstItems.SelectedItem = SelectedItem;
            }
            _suppressSelectionEvent = false;
        }

        private void SyncSelectedFromProperty(object oldValue, object newValue)
        {
            _suppressSelectionEvent = true;
            LstItems.SelectedItem = newValue;
            _suppressSelectionEvent = false;
            UpdateDisplayText();

            if (!Equals(oldValue, newValue))
            {
                var args = new SelectionChangedEventArgs(
                    Selector.SelectionChangedEvent,
                    oldValue == null ? Array.Empty<object>() : new[] { oldValue },
                    newValue == null ? Array.Empty<object>() : new[] { newValue });
                SelectionChanged?.Invoke(this, args);
            }
        }

        private void UpdateDisplayText()
        {
            TxtSelectedDisplay.Text = SelectedItem == null ? "请选择..." : GetItemText(SelectedItem);
        }

        private string GetItemText(object item)
        {
            if (item == null) return string.Empty;
            if (!string.IsNullOrWhiteSpace(DisplayMemberPath))
            {
                PropertyInfo pi = item.GetType().GetProperty(DisplayMemberPath);
                if (pi != null)
                {
                    object val = pi.GetValue(item, null);
                    return val?.ToString() ?? string.Empty;
                }
            }
            return item.ToString() ?? string.Empty;
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter(TxtSearch.Text);
        }

        private void OnSearchPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Down && LstItems.Items.Count > 0)
            {
                LstItems.SelectedIndex = 0;
                LstItems.Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && LstItems.Items.Count > 0)
            {
                if (LstItems.SelectedItem == null) LstItems.SelectedIndex = 0;
                CommitListSelection();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                IsDropDownOpen = false;
                e.Handled = true;
            }
        }

        private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressSelectionEvent) return;
            CommitListSelection();
        }

        private void OnListMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (LstItems.SelectedItem != null)
            {
                IsDropDownOpen = false;
            }
        }

        private void CommitListSelection()
        {
            if (LstItems.SelectedItem == null) return;
            object chosen = LstItems.SelectedItem;
            IsDropDownOpen = false;
            SelectedItem = chosen;
        }
    }
}
