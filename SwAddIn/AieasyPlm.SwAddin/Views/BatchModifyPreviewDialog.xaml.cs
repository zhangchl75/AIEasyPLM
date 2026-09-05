using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AieasyPlm.SwAddin.Core.Models;

namespace AieasyPlm.SwAddin.Views
{
    /// <summary>批量修改预览对话框</summary>
    public partial class BatchModifyPreviewDialog : Window
    {
        private readonly List<PropNode> _nodes;
        private readonly Dictionary<string, string> _modifications;
        private readonly Dictionary<string, string> _originalValues;

        public BatchModifyPreviewDialog(List<PropNode> nodes, Dictionary<string, string> modifications, Dictionary<string, string> originalValues)
        {
            InitializeComponent();

            _nodes = nodes;
            _modifications = modifications ?? new Dictionary<string, string>();
            _originalValues = originalValues ?? new Dictionary<string, string>();

            Title = "预览修改";
            LoadPreviewData();
        }

        private void LoadPreviewData()
        {
            SummaryText.Text = $"将修改 {_nodes.Count} 个组件的 {_modifications.Count} 个属性：";

            var changesPanel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };

            foreach (var kv in _modifications)
            {
                var changeItem = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 5) };

                var propName = new TextBlock
                {
                    Text = kv.Key,
                    Width = 150,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var oldValue = new TextBlock
                {
                    Text = _originalValues.TryGetValue(kv.Key, out var ov) && !string.IsNullOrEmpty(ov) ? ov : "(空)",
                    Width = 120,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88)),
                    TextTrimming = TextTrimming.CharacterEllipsis
                };

                var arrow = new TextBlock
                {
                    Text = " → ",
                    Width = 30,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var newValue = new TextBlock
                {
                    Text = kv.Value,
                    Width = 150,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x05, 0x96, 0x69)),
                    TextTrimming = TextTrimming.CharacterEllipsis
                };

                changeItem.Children.Add(propName);
                changeItem.Children.Add(oldValue);
                changeItem.Children.Add(arrow);
                changeItem.Children.Add(newValue);
                changesPanel.Children.Add(changeItem);
            }

            ChangesContainer.Children.Add(changesPanel);

            var examples = _nodes.Take(3).Select(n => n.FileName).ToList();
            ExamplesText.Text = $"示例文件：{string.Join(", ", examples)}{(_nodes.Count > 3 ? " ..." : "")}";
        }

        private void OnCancel(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
