using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AieasyPlm.SwAddin.Core.Models;
using AieasyPlm.SwAddin.Core.Services;

namespace AieasyPlm.SwAddin.Views
{
    /// <summary>批量修改属性对话框（字段排序、布局、下拉列表均与属性卡片弹窗一致）</summary>
    public partial class BatchModifyDialog : Window
    {
        private readonly List<PropNode> _selectedNodes;
        private readonly List<PdcntColumn> _columns;
        private readonly Dictionary<string, List<AdicsItem>> _dicCache;

        private readonly Dictionary<string, Control> _propertyEditors = new();
        private readonly Dictionary<string, string> _originalValues = new();

        /// <summary>用户确认后返回的修改集（FileAttr → 新值，仅包含发生变化的字段）</summary>
        public Dictionary<string, string>? Modifications { get; private set; }

        public BatchModifyDialog(
            List<PropNode> nodes,
            List<PdcntColumn> columns,
            Dictionary<string, List<AdicsItem>> dicCache,
            SwDocumentService swDoc,
            LogService log)
        {
            InitializeComponent();

            _selectedNodes = nodes;
            _columns = columns ?? new List<PdcntColumn>();
            _dicCache = dicCache ?? new Dictionary<string, List<AdicsItem>>();

            Title = $"批量修改属性 - {nodes.Count} 个组件";

            BuildPropertyEditors();
        }

        private void BuildPropertyEditors()
        {
            foreach (var col in _columns)
            {
                if (string.IsNullOrEmpty(col.FileAttr)) continue;
                PropertiesStack.Children.Add(CreatePropertyEditor(col));
            }
        }

        /// <summary>单个属性行：与 PropertyCardHelper 相同的标签宽度/控件宽度，字典字段用下拉框</summary>
        private StackPanel CreatePropertyEditor(PdcntColumn column)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };

            var label = new TextBlock
            {
                Text = string.IsNullOrEmpty(column.FileAttrName) ? column.FileAttr : column.FileAttrName,
                Width = 90,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12
            };
            row.Children.Add(label);

            var currentVal = GetCurrentValue(column);
            _originalValues[column.FileAttr] = currentVal;

            Control editCtrl;

            // PDCNT.defaultValue → ADIC 下拉框（与属性卡片一致）
            if (!string.IsNullOrEmpty(column.DefaultValue) &&
                _dicCache.TryGetValue(column.DefaultValue, out var dicItems) && dicItems.Count > 0)
            {
                var cb = new ComboBox
                {
                    Width = 280,
                    Height = 24,
                    FontSize = 12,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    DisplayMemberPath = "DicName",
                    SelectedValuePath = "DicName",
                    ItemsSource = dicItems,
                    IsEditable = true
                };
                if (!string.IsNullOrEmpty(currentVal))
                {
                    cb.SelectedValue = currentVal;
                    // SelectedValue 可能因 WPF 绑定时机问题为空，显式回退到 Text
                    if (cb.SelectedValue == null) cb.Text = currentVal;
                }
                else if (dicItems.Count > 0)
                {
                    cb.SelectedIndex = 0;
                    cb.Text = (dicItems[0] as AdicsItem)?.DicName ?? "";
                }
                editCtrl = cb;
            }
            else
            {
                editCtrl = new TextBox
                {
                    Text = currentVal,
                    Width = 280,
                    Height = 24,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    FontSize = 12
                };
            }

            row.Children.Add(editCtrl);
            _propertyEditors[column.FileAttr] = editCtrl;

            return row;
        }

        private string GetCurrentValue(PdcntColumn column)
        {
            var firstNode = _selectedNodes.FirstOrDefault();
            if (firstNode != null &&
                firstNode.DynamicProps != null &&
                firstNode.DynamicProps.TryGetValue(column.FileAttr, out var value))
            {
                return value ?? "";
            }
            return "";
        }

        /// <summary>从编辑控件（ComboBox 或 TextBox）提取文本值</summary>
        private static string GetEditValue(Control ctrl)
        {
            if (ctrl is ComboBox cb) return cb.Text ?? "";
            if (ctrl is TextBox tb) return tb.Text ?? "";
            return "";
        }

        private void UpdateModifications()
        {
            Modifications = new Dictionary<string, string>();

            foreach (var kv in _propertyEditors)
            {
                var newValue = GetEditValue(kv.Value).Trim();
                _originalValues.TryGetValue(kv.Key, out var oldValue);

                if (!string.Equals(newValue, oldValue, StringComparison.Ordinal))
                {
                    Modifications[kv.Key] = newValue;
                }
            }
        }

        private void OnApply(object sender, RoutedEventArgs e)
        {
            UpdateModifications();
            if (Modifications == null || Modifications.Count == 0)
            {
                MessageBox.Show("没有要修改的属性", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 修改前弹窗确认
            var confirm = MessageBox.Show(
                $"确定要对 {_selectedNodes.Count} 个组件批量修改 {Modifications.Count} 个属性吗？\n\n" +
                string.Join("\n", Modifications.Select(kv => $"  {kv.Key} → {kv.Value}")),
                "确认批量修改", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
                return;

            DialogResult = true;
            Close();
        }

        private void OnCancel(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
