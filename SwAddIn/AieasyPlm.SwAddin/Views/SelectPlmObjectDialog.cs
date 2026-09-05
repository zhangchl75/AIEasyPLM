using AieasyPlm.SwAddin.Core.Models;
using AieasyPlm.SwAddin.Core.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AieasyPlm.SwAddin.Views;

/// <summary>
/// 从 PLM 中选择对象弹窗 — 左侧 PDDIR 目录树 + 右侧 PDDFL 对象列表
/// </summary>
public class SelectPlmObjectDialog : Window
{
    private readonly PlmApiService _api;
    private readonly string _objectClass; // "PDDFL" or "PDMAT"
    private readonly List<int>? _excludeObjectIds;

    private TreeView _treeView;
    /// <summary>记住上次选择的目录 ID，下次打开自动导航</summary>
    private static int? _lastPddirId;
    private TextBox _searchBox;
    private DataGrid _dataGrid;
    private Button _okBtn;
    private List<PddirTreeNode> _treeData = new();
    private List<PdflListItem> _listData = new();
    private int? _currentPddirId;

    // 中文状态映射（PDM 状态 → 中文名）
    private static readonly Dictionary<string, string> StateNameMap = new(StringComparer.OrdinalIgnoreCase)
    {
        {"PDM_STATE1", "草稿"},
        {"PDM_STATE2", "设计中"},
        {"PDM_STATE3", "审核中"},
        {"PDM_STATE4", "已发布"},
        {"PDM_STATE5", "已归档"},
        {"PDM_STATE6", "已作废"},
    };

    // 对象类别中文映射
    private static readonly Dictionary<string, string> ObjectClassNameMap = new(StringComparer.OrdinalIgnoreCase)
    {
        {"PDDFL", "文档"},
        {"PDMAT", "零部件"},
        {"PDDIR", "目录"},
        {"PROJ", "项目"},
    };

    // 对象类型中文映射（常见 SW 文件类型 + DDTP 常用类型）
    private static readonly Dictionary<string, string> ObjectTypeNameMap = new(StringComparer.OrdinalIgnoreCase)
    {
        {"SLDASM", "装配体"},
        {"SLDPRT", "零件"},
        {"SLDDRW", "工程图"},
        {"PDF", "PDF文档"},
        {"DOCX", "Word文档"},
        {"XLSX", "Excel表格"},
        {"STEP", "STEP模型"},
        {"IGS", "IGES模型"},
        {"STP", "STEP模型"},
        {"DWG", "DWG图纸"},
        {"DXF", "DXF图纸"},
        {"JPG", "图片"},
        {"PNG", "图片"},
        {"TXT", "文本文件"},
        {"ZIP", "压缩包"},
    };

    public PdflListItem? SelectedItem { get; private set; }

    public SelectPlmObjectDialog(PlmApiService api, string objectClass = "PDDFL", List<int>? excludeObjectIds = null)
    {
        _api = api;
        _objectClass = objectClass;
        _excludeObjectIds = excludeObjectIds;

        Title = objectClass == "PDDFL" ? "选择文档对象" : "选择零部件对象";
        Width = 900;
        Height = 580;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        MinWidth = 700;
        MinHeight = 400;
        Loaded += async (_, _) => await LoadDataAsync();
    }

    private async Task LoadDataAsync()
    {
        BuildUi();
        await LoadTreeAsync();
    }

    private void BuildUi()
    {
        var mainGrid = new Grid { Margin = new Thickness(10) };
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // 搜索栏
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 内容区
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // 按钮行

        // ── Row 0: 搜索栏（靠右布局）──
        var searchPanel = new DockPanel { Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Right, LastChildFill = true };
        var searchBtn = new Button
        {
            Content = "搜索", Width = 60, Height = 26, FontSize = 12,
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x40, 0xAF)),
            Foreground = Brushes.White, BorderThickness = new Thickness(0),
        };
        _searchBox = new TextBox { Width = 220, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        searchBtn.Click += async (_, _) => await SearchAsync();
        _searchBox.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) _ = SearchAsync(); };
        DockPanel.SetDock(searchBtn, Dock.Right);
        searchPanel.Children.Add(searchBtn);
        searchPanel.Children.Add(_searchBox);
        Grid.SetRow(searchPanel, 0);
        mainGrid.Children.Add(searchPanel);

        // ── Row 1: 左右分栏（目录树 + 对象列表） ──
        var splitGrid = new Grid { Margin = new Thickness(0) };
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // 左侧目录树
        var treeBorder = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0xE4, 0xE7, 0xED)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3) };
        _treeView = new TreeView { FontSize = 12, BorderThickness = new Thickness(0), Margin = new Thickness(4) };
        _treeView.SelectedItemChanged += (_, e) =>
        {
            if (e.NewValue is TreeViewItem tvi && tvi.Tag is PddirTreeNode node)
            {
                _currentPddirId = node.Id;
                _lastPddirId = node.Id;
                _ = SearchAsync();
            }
        };
        treeBorder.Child = _treeView;
        Grid.SetColumn(treeBorder, 0);
        splitGrid.Children.Add(treeBorder);

        // 分隔条
        var splitter = new GridSplitter
        {
            Width = 6, HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent, ShowsPreview = true
        };
        Grid.SetColumn(splitter, 1);
        splitGrid.Children.Add(splitter);

        // 右侧对象列表
        _dataGrid = new DataGrid
        {
            AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single,
            FontSize = 12, BorderBrush = new SolidColorBrush(Color.FromRgb(0xE4, 0xE7, 0xED)),
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            Margin = new Thickness(6, 0, 0, 0)
        };
        _dataGrid.AddTextColumn("对象名称", nameof(PdflListItem.ObjectName), 180);
        _dataGrid.AddTextColumn("对象编号", nameof(PdflListItem.ObjectCode), 140);
        _dataGrid.AddTextColumn("对象分类", nameof(PdflListItem.ObjectType), 100);
        _dataGrid.AddTextColumn("版本", nameof(PdflListItem.ObjectVersion), 70);
        _dataGrid.AddTextColumn("状态", nameof(PdflListItem.State), 80);
        _dataGrid.AddTextColumn("创建人", nameof(PdflListItem.Creator), 80);
        _dataGrid.AddTextColumn("创建日期", nameof(PdflListItem.CreateDate), 100);
        _dataGrid.MouseDoubleClick += (_, _) => ConfirmSelection();
        Grid.SetColumn(_dataGrid, 2);
        splitGrid.Children.Add(_dataGrid);

        Grid.SetRow(splitGrid, 1);
        mainGrid.Children.Add(splitGrid);

        // ── Row 2: 按钮行 ──
        var btnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };
        var cancelBtn = new Button { Content = "取消", Width = 70, Height = 28, Margin = new Thickness(0, 0, 8, 0) };
        cancelBtn.Click += (_, _) => { DialogResult = false; Close(); };
        _okBtn = new Button
        {
            Content = "确定", Width = 70, Height = 28, IsEnabled = false,
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x40, 0xAF)),
            Foreground = Brushes.White, BorderThickness = new Thickness(0)
        };
        _okBtn.Click += (_, _) => ConfirmSelection();
        btnRow.Children.Add(cancelBtn);
        btnRow.Children.Add(_okBtn);
        Grid.SetRow(btnRow, 2);
        mainGrid.Children.Add(btnRow);

        _dataGrid.SelectionChanged += (_, _) =>
        {
            _okBtn.IsEnabled = _dataGrid.SelectedItem is PdflListItem;
        };

        Content = mainGrid;
    }

    private async Task LoadTreeAsync()
    {
        try
        {
            // 并行加载 PDDIR 树和文件夹类型名称
            var dirsTask = _api.GetPddirTreeAsync();
            var folderTypesTask = _api.GetFolderTypeNamesAsync();

            var roots = (await dirsTask) ?? new List<PddirTreeNode>();
            var folderTypeNames = (await folderTypesTask) ?? new Dictionary<string, string>();

            _treeView.Items.Clear();

            // 按 FolderType 分组根节点，与文档库页签一致
            var groups = new Dictionary<string, List<PddirTreeNode>>();
            foreach (var r in roots)
            {
                var ft = r.FolderType ?? "";
                if (!groups.ContainsKey(ft)) groups[ft] = new List<PddirTreeNode>();
                groups[ft].Add(r);
            }

            // 按 FolderType 构建分类树
            foreach (var kv in groups.OrderBy(g => g.Key))
            {
                var catName = folderTypeNames.TryGetValue(kv.Key, out var cn) ? cn
                    : (string.IsNullOrEmpty(kv.Key) ? "未分类" : kv.Key);

                var catItem = new TreeViewItem
                {
                    Header = catName,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x37, 0x41, 0x51)),
                    IsExpanded = true,
                    Tag = null  // 分类标题不可选
                };

                foreach (var dir in kv.Value.OrderBy(d => d.DirName))
                    catItem.Items.Add(CreateTreeNode(dir));

                _treeView.Items.Add(catItem);
            }

            // 自动导航到上次选择的目录
            if (_lastPddirId.HasValue)
                Dispatcher.BeginInvoke(new Action(() => SelectTreeNodeById(_lastPddirId!.Value)));
        }
        catch { }
    }

    /// <summary>在树中递归查找并选中指定 ID 的节点，同时展开所有祖先</summary>
    private void SelectTreeNodeById(int pddirId)
    {
        foreach (TreeViewItem catItem in _treeView.Items)
        {
            var found = FindAndSelectNode(catItem, pddirId);
            if (found)
            {
                catItem.IsExpanded = true;
                return;
            }
        }
    }

    private static bool FindAndSelectNode(TreeViewItem parent, int targetId)
    {
        foreach (TreeViewItem child in parent.Items)
        {
            if (child.Tag is PddirTreeNode node && node.Id == targetId)
            {
                child.IsSelected = true;
                child.BringIntoView();
                return true;
            }
            if (FindAndSelectNode(child, targetId))
            {
                child.IsExpanded = true;
                return true;
            }
        }
        return false;
    }

    private static TreeViewItem CreateTreeNode(PddirTreeNode node)
    {
        var item = new TreeViewItem
        {
            Header = node.DirName,
            Tag = node,
            FontSize = 12,
            IsExpanded = false
        };
        foreach (var child in node.Children)
            item.Items.Add(CreateTreeNode(child));
        return item;
    }

    private async Task SearchAsync()
    {
        try
        {
            var keyword = _searchBox.Text?.Trim();
            var items = await _api.GetPdflListAsync(
                string.IsNullOrEmpty(keyword) ? null : keyword,
                _currentPddirId, 1, 200);

            _listData = items ?? new List<PdflListItem>();

            // 排除已关联的对象
            if (_excludeObjectIds != null && _excludeObjectIds.Count > 0)
            {
                var excludeSet = new HashSet<int>(_excludeObjectIds);
                _listData = _listData.Where(x => !excludeSet.Contains(x.ObjectId)).ToList();
            }

            // 仅显示扩展名为 .sldasm 或 .sldprt 的文档对象
            _listData = _listData.Where(x =>
            {
                var name = x.ObjectName ?? "";
                var ext = System.IO.Path.GetExtension(name);
                return string.Equals(ext, ".sldasm", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(ext, ".sldprt", StringComparison.OrdinalIgnoreCase);
            }).ToList();

            // 转换数据为中文显示
            ConvertToChineseDisplay(_listData);

            _dataGrid.ItemsSource = _listData;
        }
        catch { _dataGrid.ItemsSource = null; }
    }

    /// <summary>将列表数据中的英文编码字段转换为中文显示名</summary>
    private static void ConvertToChineseDisplay(List<PdflListItem> items)
    {
        foreach (var item in items)
        {
            // objectClass 中文转换
            if (!string.IsNullOrEmpty(item.ObjectClass) &&
                ObjectClassNameMap.TryGetValue(item.ObjectClass, out var clsCn))
                item.ObjectClass = clsCn;

            // objectType 中文转换（先查映射表，再尝试 DDTP 后缀匹配）
            if (!string.IsNullOrEmpty(item.ObjectType))
            {
                if (ObjectTypeNameMap.TryGetValue(item.ObjectType, out var typeCn))
                    item.ObjectType = typeCn;
            }

            // state 中文转换
            if (!string.IsNullOrEmpty(item.State) &&
                StateNameMap.TryGetValue(item.State, out var stateCn))
                item.State = stateCn;
        }
    }

    private void ConfirmSelection()
    {
        SelectedItem = _dataGrid.SelectedItem as PdflListItem;
        if (SelectedItem == null) return;
        DialogResult = true;
        Close();
    }
}

/// <summary>DataGrid 扩展辅助</summary>
public static class DataGridExtensions
{
    public static void AddTextColumn(this DataGrid dg, string header, string bindingPath, double width)
    {
        dg.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = new System.Windows.Data.Binding(bindingPath),
            Width = new DataGridLength(width),
            CanUserSort = true
        });
    }
}
