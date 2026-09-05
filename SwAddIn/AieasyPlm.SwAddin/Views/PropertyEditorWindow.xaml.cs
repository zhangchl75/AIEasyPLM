using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Media;
using AieasyPlm.SwAddin.Core.Models;
using AieasyPlm.SwAddin.Core.Services;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace AieasyPlm.SwAddin.Views;

public partial class PropertyEditorWindow : Window
{
    private readonly SwDocumentService _swDoc;
    private readonly PlmApiService _api;
    private readonly LogService _log;
    private List<PdcntColumn> _pdcntColumns = new();
    private List<PropNode> _allNodes = new();
    private PropNode? _rootNode;
    private ObservableCollection<FlatNode> _flatNodes = new();
    private bool _dataLoaded;

    // DDTP 图标缓存 (后缀 → ImageSource)
    private readonly Dictionary<string, ImageSource> _ddtpIconCache = new(StringComparer.OrdinalIgnoreCase);
    // PLM 文件状态缓存 (文件名 → (exists, checkoutStatus))
    private readonly Dictionary<string, (bool exists, bool? checkoutStatus)> _plmStatusCache
        = new(StringComparer.OrdinalIgnoreCase);
    // PLM 最新版本 FileSize 缓存 (文件名 → FileSize bytes)
    private readonly Dictionary<string, long> _plmFileSizeCache
        = new(StringComparer.OrdinalIgnoreCase);

    // 列宽（由 Thumb 拖拽修改，模板重建时读取）
    private readonly List<double> _colWidths = new() { 40, 250, 60 };

    public PropertyEditorWindow(SwDocumentService swDoc, LogService log)
        : this(swDoc, SwServices.Api, log) { }

    public PropertyEditorWindow(SwDocumentService swDoc, PlmApiService api, LogService log)
    {
        InitializeComponent();
        _swDoc = swDoc;
        _api = api;
        _log = log;

        if (Application.Current != null)
        {
            Application.Current.DispatcherUnhandledException += (s, e) =>
            {
                _log.Error($"WPF Dispatcher 未处理异常: {e.Exception}");
                e.Handled = true;
            };
        }

        PropList.ItemsSource = _flatNodes;
        PropList.MouseDoubleClick += OnListItemDoubleClick;

        // 右键菜单
        var ctxMenu = new ContextMenu();
        var openItem = new MenuItem { Header = "📂 打开" };
        openItem.Click += OnContextOpenClick;
        ctxMenu.Items.Add(openItem);
        var propCardItem = new MenuItem { Header = "📋 属性卡片" };
        propCardItem.Click += OnContextPropCardClick;
        ctxMenu.Items.Add(propCardItem);
        ctxMenu.Items.Add(new Separator());
        var autoNumItem = new MenuItem { Header = "🔢 自动编号" };
        autoNumItem.Click += OnContextAutoNumberClick;
        ctxMenu.Items.Add(autoNumItem);
        var cleanItem = new MenuItem { Header = "🗑 清理文件" };
        cleanItem.Click += OnContextCleanFilesClick;
        ctxMenu.Items.Add(cleanItem);
        ctxMenu.Items.Add(new Separator());
        var exportSelfItem = new MenuItem { Header = "📊 导出自制件汇总表" };
        exportSelfItem.Click += OnExportSelfMade;
        ctxMenu.Items.Add(exportSelfItem);
        var exportPurchItem = new MenuItem { Header = "📊 导出采购件汇总表" };
        exportPurchItem.Click += OnExportPurchased;
        ctxMenu.Items.Add(exportPurchItem);
        ctxMenu.Items.Add(new Separator());
        var exportFileItem = new MenuItem { Header = "📁 导出文件" };
        var exportPdfItem = new MenuItem { Header = "📄 导出PDF" };
        exportPdfItem.Click += (s, e) => ExportCheckedDrawings("PDF");
        var exportDwgItem = new MenuItem { Header = "📐 导出DWG" };
        exportDwgItem.Click += (s, e) => ExportCheckedDrawings("DWG");
        exportFileItem.Items.Add(exportPdfItem);
        exportFileItem.Items.Add(exportDwgItem);
        ctxMenu.Items.Add(exportFileItem);
        ctxMenu.Items.Add(new Separator());
        var batchModifyItem = new MenuItem { Header = "🔧 批量修改属性" };
        batchModifyItem.Click += OnContextBatchModifyClick;
        ctxMenu.Items.Add(batchModifyItem);
        PropList.ContextMenu = ctxMenu;

        ContentRendered += async (s, e) =>
        {
            if (_dataLoaded) return;
            _dataLoaded = true;
            try
            {
                _log.Info("PropertyEditor: ContentRendered, 开始加载...");
                await LoadPropertiesAsync();
                _log.Info("PropertyEditor: 加载完成");
            }
            catch (Exception ex)
            {
                _log.Error($"PropertyEditor 加载异常: {ex}");
                StatusText.Text = $"加载失败: {ex.Message}";
            }
        };
    }

    private async Task LoadPropertiesAsync()
    {
        try
        {
            StatusText.Text = "正在加载属性配置...";

            var raw = await _api.GetPdcntColumnsAsync("SLDASM");
            // 如果 SLDASM 无匹配，尝试不带关键字加载全部
            if (raw == null || raw.Count == 0)
            {
                _log.Info("SLDASM 关键字无匹配，尝试加载全部 PDCNT 记录...");
                raw = await _api.GetPdcntColumnsAsync(null);
            }
            _pdcntColumns = (raw != null && raw.Count > 0) ? raw : new List<PdcntColumn>
            {
                new() { FileAttr = "Number", FileAttrName = "图号" },
                new() { FileAttr = "Material", FileAttrName = "材料" },
                new() { FileAttr = "Description", FileAttrName = "描述" },
            };
            _log.Info($"最终加载 {_pdcntColumns.Count} 个属性列");

            // 并行加载 DDTP 图标和 BOM 树
            StatusText.Text = "正在加载文件类型图标...";
            var ddtpTask = LoadDdtpIconsAsync();

            StatusText.Text = "正在检查 PLM 文件状态...";
            var rootNodeTemp = BuildBomTreeNative();
            if (rootNodeTemp == null)
            {
                StatusText.Text = "读取失败，请确认 SW 中已打开装配体，查看日志了解详情";
                return;
            }

            // 等待 DDTP 加载完成
            await ddtpTask;

            // 查询 PLM 存在状态
            StatusText.Text = "正在查询 PLM 文件状态...";
            await LoadPlmStatusAsync(rootNodeTemp);

            // 应用图标和状态到节点
            ApplyDdtpIconsAndStatus(rootNodeTemp);

            BuildItemTemplate();

            var rootNode = rootNodeTemp;

            _rootNode = rootNode;
            _allNodes.Clear();
            CollectAllNodes(rootNode);
            _log.Info($"BOM 树构建完成, 节点数={_allNodes.Count}");

            // 构建扁平列表（初始仅显示根节点）
            BuildFlatList();

            CountText.Text = $"共 {_allNodes.Count} 个组件";
            StatusText.Text = "正在生成缩略图...";
            _ = Task.Run(() => GenerateThumbnails(rootNode));
            StatusText.Text = "就绪";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"加载失败: {ex.Message}";
            _log.Error($"属性编辑加载失败: {ex}");
        }
    }

    #region DDTP 图标 + PLM 状态

    /// <summary>加载 DDTP 表数据，将 TypPic (base64) 转换为 WPF ImageSource 并缓存</summary>
    private async Task LoadDdtpIconsAsync()
    {
        try
        {
            var ddtpList = await _api.GetDdtpListAsync();
            if (ddtpList == null || ddtpList.Count == 0)
            {
                _log.Warn("DDTP 数据为空，使用默认图标");
                return;
            }

            _ddtpIconCache.Clear();
            foreach (var ddtp in ddtpList)
            {
                if (string.IsNullOrEmpty(ddtp.Suffix)) continue;
                var suffix = ddtp.Suffix.TrimStart('.').ToLower();

                if (!string.IsNullOrEmpty(ddtp.TypPic))
                {
                    var img = ConvertBase64ToImageSource(ddtp.TypPic);
                    if (img != null)
                        _ddtpIconCache[suffix] = img;
                }
            }
            _log.Info($"DDTP 图标加载完成: {_ddtpIconCache.Count} 个");
        }
        catch (Exception ex)
        {
            _log.Warn($"DDTP 图标加载失败: {ex.Message}");
        }
    }

    /// <summary>将 base64 字符串转换为 WPF BitmapImage</summary>
    private static BitmapImage? ConvertBase64ToImageSource(string base64)
    {
        try
        {
            if (string.IsNullOrEmpty(base64)) return null;
            var bytes = Convert.FromBase64String(base64);
            if (bytes.Length == 0) return null;

            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = new MemoryStream(bytes);
            img.EndInit();
            img.Freeze(); // 允许跨线程访问
            return img;
        }
        catch { return null; }
    }

    /// <summary>查询 PLM 中文件的存在状态、检出状态、修改状态（查询 PDDFL + PDDVE 表）</summary>
    private async Task LoadPlmStatusAsync(PropNode root)
    {
        try
        {
            // 收集所有文件名及其完整路径
            var allFiles = new List<PropNode>();
            CollectAllNodesTemp(root, allFiles);
            _log.Info($"PLM 状态查询: 共 {allFiles.Count} 个文件");

            if (allFiles.Count == 0) return;

            // 统一查询 PDDFL 表（按完整文件名匹配）
            var allNames = allFiles
                .Select(n => Path.GetFileName(n.FileName))
                .Where(n => !string.IsNullOrEmpty(n))
                .Distinct()
                .ToList();

            _plmStatusCache.Clear();

            // Step 1: 查询存在状态 + 检出状态
            if (allNames.Count > 0)
            {
                _log.Info($"PLM PDDFL 查询: {allNames.Count} 个文件, 示例={allNames.FirstOrDefault()}");
                var results = await _api.CheckDuplicateAsync("PDDFL", allNames);
                if (results != null && results.Count > 0)
                {
                    int found = 0;
                    foreach (var r in results)
                    {
                        if (!string.IsNullOrEmpty(r.Name))
                        {
                            _plmStatusCache[r.Name] = (r.Exists, r.CheckoutStatus);
                            if (r.Exists) found++;
                        }
                    }
                    _log.Info($"PLM PDDFL 查询结果: {results.Count} 条, 已存在 {found} 个");
                }
                else
                {
                    _log.Warn($"PLM PDDFL 查询返回 null 或空列表 (未登录或API错误)");
                }
            }

            // Step 2: 查询修改状态（比对 PDDVE 最新版本的 FileSize）
            var existingNames = _plmStatusCache
                .Where(kv => kv.Value.exists)
                .Select(kv => kv.Key)
                .ToList();

            if (existingNames.Count > 0)
            {
                _log.Info($"PLM 修改检查: {existingNames.Count} 个已存在文件");
                var modResults = await _api.CheckModifiedAsync(existingNames);
                if (modResults != null && modResults.Count > 0)
                {
                    // 构建 FileName → FileSize 映射（用于 ApplyDdtpIconsAndStatus 中比对）
                    _plmFileSizeCache.Clear();
                    foreach (var r in modResults)
                    {
                        if (!string.IsNullOrEmpty(r.FileName) && r.PlmFileSize.HasValue)
                            _plmFileSizeCache[r.FileName] = r.PlmFileSize.Value;
                    }
                    _log.Info($"PLM 修改检查: 获取到 {_plmFileSizeCache.Count} 个文件的 PLM FileSize");
                }
                else
                {
                    _log.Warn($"PLM 修改检查返回 null 或空列表");
                }
            }

            _log.Info($"PLM 状态查询完成: {_plmStatusCache.Count} 条记录, 存在={_plmStatusCache.Count(kv => kv.Value.exists)} 个, 有FileSize={_plmFileSizeCache.Count} 个");
        }
        catch (Exception ex)
        {
            _log.Warn($"PLM 状态查询失败: {ex.Message}");
        }
    }

    private static void CollectAllNodesTemp(PropNode node, List<PropNode> list)
    {
        list.Add(node);
        foreach (var child in node.Children)
            CollectAllNodesTemp(child, list);
    }

    /// <summary>递归遍历 BOM 树，为每个节点设置 DDTP 图标和 PLM 状态</summary>
    private void ApplyDdtpIconsAndStatus(PropNode node)
    {
        // 设置图标：根据文件后缀匹配 DDTP
        var ext = Path.GetExtension(node.FileName)?.TrimStart('.').ToLower() ?? "";
        if (!string.IsNullOrEmpty(ext) && _ddtpIconCache.TryGetValue(ext, out var icon))
        {
            node.IconImage = icon;
        }
        else if (node.IsAssembly)
        {
            // 装配体回退图标
            if (!_ddtpIconCache.TryGetValue("sldasm", out var asmIcon))
                _ddtpIconCache.TryGetValue("SLDASM", out asmIcon);
            if (asmIcon != null) node.IconImage = asmIcon;
        }

        // 设置 PLM 状态：按完整文件名匹配 PDDFL 查询结果
        var nameFull = Path.GetFileName(node.FileName) ?? "";
        var nameNoExt = Path.GetFileNameWithoutExtension(node.FileName) ?? "";

        // PDDFL 按完整文件名查询，优先完整文件名匹配，再用无后缀名匹配
        if (_plmStatusCache.TryGetValue(nameFull, out var status) ||
            _plmStatusCache.TryGetValue(nameNoExt, out status))
        {
            node.PlmExists = status.exists;
            node.PlmCheckoutStatus = status.checkoutStatus;

            // 检查是否被修改：本地 FileSize vs PLM 最新版本 FileSize
            if (status.exists && _plmFileSizeCache.TryGetValue(nameFull, out var plmSize))
            {
                try
                {
                    var localSize = new FileInfo(node.FullPath).Length;
                    node.IsModified = localSize != plmSize;
                }
                catch { node.IsModified = null; }
            }

            if (node.Level == 0)
                _log.Info($"PLM 根节点匹配: file={node.FileName}, full={nameFull}, exists={status.exists}, checkout={status.checkoutStatus}, modified={node.IsModified}");
        }
        else if (node.Level == 0)
        {
            _log.Warn($"PLM 根节点未匹配: file={node.FileName}, full={nameFull}. Cache中有 {_plmStatusCache.Count} 条记录, keys=[{string.Join(", ", _plmStatusCache.Keys.Take(5))}...]");
        }

        foreach (var child in node.Children)
            ApplyDdtpIconsAndStatus(child);
    }

    #endregion

    #region 扁平列表（替代 TreeView，列完美对齐）

    /// <summary>（重新）构建扁平列表，只展开已标记为 Expanded 的节点</summary>
    private void BuildFlatList()
    {
        if (_rootNode == null) return;

        _flatNodes.Clear();
        // 根节点包装
        var rootFlat = GetOrCreateFlat(_rootNode);
        _flatNodes.Add(rootFlat);

        // 递归添加已展开的子节点
        AddVisibleChildren(_rootNode);
    }

    private void AddVisibleChildren(PropNode parent)
    {
        var parentFlat = GetOrCreateFlat(parent);
        if (!parentFlat.IsExpanded) return;

        foreach (var child in parent.Children)
        {
            var childFlat = GetOrCreateFlat(child);
            _flatNodes.Add(childFlat);
            AddVisibleChildren(child);
        }
    }

    private readonly Dictionary<PropNode, FlatNode> _nodeMap = new();

    private FlatNode GetOrCreateFlat(PropNode node)
    {
        if (!_nodeMap.TryGetValue(node, out var flat))
        {
            flat = new FlatNode(node);
            flat.ExpandToggled += OnFlatNodeExpandToggled;
            _nodeMap[node] = flat;
        }
        return flat;
    }

    private void OnFlatNodeExpandToggled(FlatNode flat)
    {
        if (flat.IsExpanded)
        {
            // 在当前节点后插入所有可见子节点
            var idx = _flatNodes.IndexOf(flat);
            if (idx < 0) return;
            var toInsert = GetVisibleDescendants(flat.Node);
            for (int i = 0; i < toInsert.Count; i++)
                _flatNodes.Insert(idx + 1 + i, toInsert[i]);
        }
        else
        {
            // 移除所有后代节点
            RemoveDescendants(flat.Node);
        }
    }

    private List<FlatNode> GetVisibleDescendants(PropNode parent)
    {
        var result = new List<FlatNode>();
        foreach (var child in parent.Children)
        {
            var childFlat = GetOrCreateFlat(child);
            result.Add(childFlat);
            if (childFlat.IsExpanded)
                result.AddRange(GetVisibleDescendants(child));
        }
        return result;
    }

    private void RemoveDescendants(PropNode parent)
    {
        // 收集所有后代
        var descendants = new HashSet<PropNode>();
        CollectDescendants(parent, descendants);

        for (int i = _flatNodes.Count - 1; i >= 0; i--)
        {
            if (descendants.Contains(_flatNodes[i].Node))
                _flatNodes.RemoveAt(i);
        }
    }

    private void CollectDescendants(PropNode node, HashSet<PropNode> set)
    {
        foreach (var child in node.Children)
        {
            set.Add(child);
            CollectDescendants(child, set);
        }
    }

    #endregion

    #region 模板构建

    private void BuildItemTemplate()
    {
        var savedWidths = LoadColumnWidths();
        _colWidths.Clear();
        if (savedWidths != null && savedWidths.Count == 3 + _pdcntColumns.Count)
        {
            _colWidths.AddRange(savedWidths);
        }
        else
        {
            _colWidths.Add(30);   // Col 0: CheckBox
            _colWidths.Add(250);  // Col 1
            _colWidths.Add(60);   // Col 2
            for (var i = 0; i < _pdcntColumns.Count; i++)
                _colWidths.Add(i < 2 ? 200.0 : 120.0);
        }

        // 更新 XAML 中前 3 列的宽度
        if (HeaderGrid.ColumnDefinitions.Count >= 3)
        {
            HeaderGrid.ColumnDefinitions[0].Width = new GridLength(_colWidths[0]);
            HeaderGrid.ColumnDefinitions[1].Width = new GridLength(_colWidths[1]);
            HeaderGrid.ColumnDefinitions[2].Width = new GridLength(_colWidths[2]);
        }

        // 动态 PDCNT 列头（首次创建，后续只更新宽度）
        for (var i = 0; i < _pdcntColumns.Count; i++)
        {
            int colIdx = 3 + i;
            var w = _colWidths[colIdx];

            if (colIdx < HeaderGrid.ColumnDefinitions.Count)
            {
                HeaderGrid.ColumnDefinitions[colIdx].Width = new GridLength(w);
            }
            else
            {
                HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
                var tb = new TextBlock
                {
                    Text = _pdcntColumns[i].FileAttrName,
                    FontWeight = FontWeights.Bold,
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(tb, colIdx);
                HeaderGrid.Children.Add(tb);
            }
        }

        // 拖拽手柄（首次创建，后续重新绑定避免重复）
        // 移除旧手柄再重建
        var oldThumbs = HeaderGrid.Children.OfType<Thumb>().ToList();
        foreach (var t in oldThumbs) HeaderGrid.Children.Remove(t);
        for (int i = 0; i < _colWidths.Count - 1; i++)
        {
            var thumb = new Thumb { Width = 4, Cursor = Cursors.SizeWE, Background = Brushes.Transparent, Tag = i };
            thumb.DragDelta += OnThumbDragDelta;
            thumb.DragCompleted += OnThumbDragCompleted;
            Grid.SetColumn(thumb, i);
            thumb.HorizontalAlignment = HorizontalAlignment.Right;
            HeaderGrid.Children.Add(thumb);
        }

        PropList.ItemTemplate = CreateItemTemplate();
    }

    private DataTemplate CreateItemTemplate()
    {
        var template = new DataTemplate(typeof(FlatNode));

        // 根 Grid：与 HeaderGrid 列完全一致
        var rootFactory = new FrameworkElementFactory(typeof(Grid));

        // 使用 _colWidths 统一列宽
        foreach (var w in _colWidths)
            rootFactory.AppendChild(CreateColumnDefinition(w));

        // Col 0: CheckBox
        var checkBox = new FrameworkElementFactory(typeof(CheckBox));
        checkBox.SetValue(Grid.ColumnProperty, 0);
        checkBox.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        checkBox.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        checkBox.SetBinding(CheckBox.IsCheckedProperty, new Binding("Node.IsChecked") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        rootFactory.AppendChild(checkBox);

        // Col 1: 展开箭头 + 图标 + 文件名（层级缩进）
        var namePanel = CreateFileNamePanel();
        rootFactory.AppendChild(namePanel);

        // Col 2: 数量
        var qtyBlock = new FrameworkElementFactory(typeof(TextBlock));
        qtyBlock.SetValue(Grid.ColumnProperty, 2);
        qtyBlock.SetValue(FontSizeProperty, 11.0);
        qtyBlock.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        qtyBlock.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        qtyBlock.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(Color.FromRgb(0x1E, 0x40, 0xAF)));
        qtyBlock.SetValue(FontWeightProperty, FontWeights.Bold);
        qtyBlock.SetBinding(TextBlock.TextProperty, new Binding("Node.Quantity"));
        rootFactory.AppendChild(qtyBlock);

        // 动态属性列
        for (int i = 0; i < _pdcntColumns.Count; i++)
        {
            var cellBlock = new FrameworkElementFactory(typeof(TextBlock));
            cellBlock.SetValue(Grid.ColumnProperty, 3 + i);
            cellBlock.SetValue(FontSizeProperty, 11.0);
            cellBlock.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            cellBlock.SetValue(MarginProperty, new Thickness(6, 0, 0, 0));
            cellBlock.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            cellBlock.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)));
            cellBlock.SetBinding(TextBlock.TextProperty, new Binding($"Node.ColumnValues[{i}]"));
            rootFactory.AppendChild(cellBlock);
        }

        template.VisualTree = rootFactory;
        return template;
    }

    private static FrameworkElementFactory CreateColumnDefinition(double width)
    {
        var factory = new FrameworkElementFactory(typeof(ColumnDefinition));
        factory.SetValue(ColumnDefinition.WidthProperty, new GridLength(width));
        return factory;
    }

    private static FrameworkElementFactory CreateFileNamePanel()
    {
        var panel = new FrameworkElementFactory(typeof(StackPanel));
        panel.SetValue(Grid.ColumnProperty, 1);
        panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        panel.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        // 层级缩进
        panel.SetBinding(StackPanel.MarginProperty, new Binding("LevelMargin") { Mode = BindingMode.OneWay });
        // 悬停缩略图
        panel.SetValue(FrameworkElement.ToolTipProperty, null);
        var toolTipBinding = new MultiBinding { Converter = new ThumbnailTooltipConverter() };
        toolTipBinding.Bindings.Add(new Binding("Node.ThumbnailPath") { Mode = BindingMode.OneWay });
        toolTipBinding.Bindings.Add(new Binding("Node.FileName") { Mode = BindingMode.OneWay });
        panel.SetBinding(FrameworkElement.ToolTipProperty, toolTipBinding);

        // 展开/折叠箭头
        var expander = new FrameworkElementFactory(typeof(Button));
        expander.SetValue(WidthProperty, 18.0);
        expander.SetValue(HeightProperty, 18.0);
        expander.SetValue(FontSizeProperty, 12.0);
        expander.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        expander.SetValue(Button.BackgroundProperty, Brushes.Transparent);
        expander.SetValue(Button.BorderThicknessProperty, new Thickness(0));
        expander.SetValue(Button.PaddingProperty, new Thickness(0));
        expander.SetValue(Button.MarginProperty, new Thickness(0, 0, 2, 0));
        expander.SetValue(Button.ContentProperty, "▶");
        expander.SetBinding(Button.VisibilityProperty, new Binding("HasChildren") { Converter = new BooleanToVisibilityConverter() });
        var contentBinding = new Binding("IsExpanded") { Converter = new ExpandArrowConverter() };
        expander.SetBinding(Button.ContentProperty, contentBinding);
        expander.AddHandler(Button.ClickEvent, new RoutedEventHandler((s, e) =>
        {
            if ((s as Button)?.DataContext is FlatNode fn)
                fn.ToggleExpand();
        }));
        panel.AppendChild(expander);

        // DDTP 图标
        var iconImage = new FrameworkElementFactory(typeof(Image));
        iconImage.SetValue(WidthProperty, 16.0);
        iconImage.SetValue(HeightProperty, 16.0);
        iconImage.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        iconImage.SetValue(MarginProperty, new Thickness(0, 0, 4, 0));
        iconImage.SetValue(Image.StretchProperty, Stretch.Uniform);
        iconImage.SetBinding(Image.SourceProperty, new Binding("Node.IconImage") { Mode = BindingMode.OneWay, TargetNullValue = null });
        panel.AppendChild(iconImage);

        // 文件名
        var name = new FrameworkElementFactory(typeof(TextBlock));
        name.SetValue(FontWeightProperty, FontWeights.Bold);
        name.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        name.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        name.SetBinding(TextBlock.TextProperty, new Binding("Node.FileName"));
        panel.AppendChild(name);

        // 修改状态指示器 ⚠（黄色警告：本地文件已被修改）
        var modified = new FrameworkElementFactory(typeof(TextBlock));
        modified.SetValue(FontSizeProperty, 12.0);
        modified.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        modified.SetValue(MarginProperty, new Thickness(4, 0, 0, 0));
        modified.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B))); // 橙色
        modified.SetBinding(TextBlock.TextProperty, new Binding("Node.ModifiedIcon") { Mode = BindingMode.OneWay });
        modified.SetBinding(TextBlock.ToolTipProperty, new Binding("Node.ModifiedTooltip") { Mode = BindingMode.OneWay });
        panel.AppendChild(modified);

        // PLM 状态指示器（红色✘=检出 / 绿色✔=检入）
        var plmStatus = new FrameworkElementFactory(typeof(TextBlock));
        plmStatus.SetValue(FontSizeProperty, 12.0);
        plmStatus.SetValue(FontWeightProperty, FontWeights.Bold);
        plmStatus.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        plmStatus.SetValue(MarginProperty, new Thickness(6, 0, 0, 0));
        plmStatus.SetBinding(TextBlock.TextProperty, new Binding("Node.PlmStatusIcon") { Mode = BindingMode.OneWay });
        plmStatus.SetBinding(TextBlock.ForegroundProperty, new Binding("Node.PlmStatusColor") { Mode = BindingMode.OneWay });
        panel.AppendChild(plmStatus);

        return panel;
    }

    #endregion

    #region BOM 构建

    private PropNode? BuildBomTreeNative()
    {
        try
        {
            _log.Info("开始获取 BOM 树...");
            var bom = _swDoc.GetBomTree();
            if (bom == null) { _log.Warn("GetBomTree 返回 null"); return null; }
            _log.Info($"BOM 树获取成功: {bom.Name}");

            var root = BuildFromBomSafe(bom, _pdcntColumns);
            if (root == null) return null;

            _log.Info("开始去重...");
            try { DeduplicateChildren(root); } catch (Exception ex) { _log.Warn($"去重失败: {ex.Message}"); }

            _log.Info("BOM 构建完成");
            return root;
        }
        catch (Exception ex)
        {
            _log.Error($"BOM 构建失败: {ex}");
            return null;
        }
    }

    private PropNode BuildFromBomSafe(BomNode bom, List<PdcntColumn> columns)
    {
        try
        {
            var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (bom.CustomProperties != null)
                    foreach (var kv in bom.CustomProperties)
                        try { props[kv.Key] = kv.Value ?? ""; } catch { }
            }
            catch (Exception ex) { _log.Warn($"读取属性失败 [{bom.Name}]: {ex.Message}"); }

            var node = new PropNode
            {
                FileName = SafeGetFileName(bom),
                FullPath = bom.FilePath ?? "",
                Icon = bom.Type == "ASSEMBLY" ? "\U0001F4E6" : "\U0001F527",
                IsAssembly = bom.Type == "ASSEMBLY",
                Level = bom.Level,
                Quantity = 1,
                IsChecked = false,
            };
            PopulateProps(node, props, columns);

            if (bom.Children != null)
                foreach (var child in bom.Children)
                    try { node.Children.Add(BuildFromBomSafe(child, columns)); }
                    catch (Exception ex) { _log.Warn($"跳过子节点 [{child?.Name}]: {ex.Message}"); }

            return node;
        }
        catch (Exception ex)
        {
            _log.Error($"构建节点失败 [{bom?.Name}]: {ex}");
            return new PropNode { FileName = bom?.Name ?? "?", Level = bom?.Level ?? 0, IsChecked = false };
        }
    }

    private static string SafeGetFileName(BomNode bom)
    {
        try { return Path.GetFileName(bom.FilePath ?? bom.Name); }
        catch { return bom.Name ?? "?"; }
    }

    private static void DeduplicateChildren(PropNode node)
    {
        var merged = new List<PropNode>();
        foreach (var child in node.Children)
        {
            var existing = merged.FirstOrDefault(m =>
                string.Equals(m.FileName, child.FileName, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
                existing.Quantity += child.Quantity;
            else
                merged.Add(child);
        }
        node.Children = new ObservableCollection<PropNode>(merged);
        foreach (var child in node.Children)
            DeduplicateChildren(child);
    }

    private static void PopulateProps(PropNode node, Dictionary<string, string> props, List<PdcntColumn> columns)
    {
        node.ColumnValues.Clear();
        foreach (var col in columns)
        {
            var val = "";
            if (props.TryGetValue(col.FileAttr, out var v) && !string.IsNullOrEmpty(v))
                val = v;
            node.DynamicProps[col.FileAttr] = val;
            node.ColumnValues.Add(val);
        }
    }

    private void CollectAllNodes(PropNode node)
    {
        _allNodes.Add(node);
        foreach (var child in node.Children)
            CollectAllNodes(child);
    }

    #endregion

    #region 工具栏事件

    private void OnRefresh(object sender, RoutedEventArgs e) => _ = LoadPropertiesAsync();

    private void OnSelectAll(object sender, RoutedEventArgs e) => SetAllChecked(true);
    private void OnDeselectAll(object sender, RoutedEventArgs e) => SetAllChecked(false);

    private void OnHeaderCheckAll(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb) SetAllChecked(cb.IsChecked == true);
    }

    private void SetAllChecked(bool isChecked)
    {
        // 操作当前焦点行项目的所有子项（非全部节点）
        if (PropList.SelectedItem is FlatNode flat)
        {
            SetChildrenChecked(flat.Node, isChecked);
        }
        else
        {
            // 无选中项 → 操作全部
            foreach (var node in _allNodes) node.IsChecked = isChecked;
        }
        UpdateCountText();
    }

    private static void SetChildrenChecked(PropNode parent, bool isChecked)
    {
        foreach (var child in parent.Children)
        {
            child.IsChecked = isChecked;
            if (child.Children.Count > 0)
                SetChildrenChecked(child, isChecked);
        }
    }

    private void UpdateCountText()
    {
        var c = _allNodes.Count(n => n.IsChecked);
        CountText.Text = $"共 {_allNodes.Count} 个组件，已选 {c} 个";
    }

    private void OnExpandAll(object sender, RoutedEventArgs e)
    {
        ExpandAll(_rootNode);
        BuildFlatList();
    }

    private void OnCollapseAll(object sender, RoutedEventArgs e)
    {
        CollapseAll(_rootNode);
        BuildFlatList();
    }

    private void ExpandAll(PropNode? node)
    {
        if (node == null) return;
        var flat = GetOrCreateFlat(node);
        flat.ExpandSilent();
        foreach (var child in node.Children)
            ExpandAll(child);
    }

    private void CollapseAll(PropNode? node)
    {
        if (node == null) return;
        var flat = GetOrCreateFlat(node);
        flat.CollapseSilent();
        foreach (var child in node.Children)
            CollapseAll(child);
    }

    #endregion

    private void OnThumbDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.Tag is not int colIdx || colIdx < 0 || colIdx >= _colWidths.Count)
            return;

        var newWidth = _colWidths[colIdx] + e.HorizontalChange;
        if (newWidth < 20) newWidth = 20;
        if (newWidth > 800) newWidth = 800;

        _colWidths[colIdx] = newWidth;
        HeaderGrid.ColumnDefinitions[colIdx].Width = new GridLength(newWidth);
    }

    private void OnThumbDragCompleted(object sender, DragCompletedEventArgs e)
    {
        PropList.ItemTemplate = CreateItemTemplate();
        SaveColumnWidths();
    }

    #region 列宽持久化

    private static string ColumnWidthsFile => Path.Combine(
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
        "AIEasyPLM", "SwAddin", "bom-columns.json");

    private void SaveColumnWidths()
    {
        try
        {
            var dir = Path.GetDirectoryName(ColumnWidthsFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var json = Newtonsoft.Json.JsonConvert.SerializeObject(_colWidths);
            File.WriteAllText(ColumnWidthsFile, json);
        }
        catch { }
    }

    private static List<double>? LoadColumnWidths()
    {
        try
        {
            if (File.Exists(ColumnWidthsFile))
            {
                var json = File.ReadAllText(ColumnWidthsFile);
                return Newtonsoft.Json.JsonConvert.DeserializeObject<List<double>>(json);
            }
        }
        catch { }
        return null;
    }

    #endregion

    #region BOM 操作按钮（创建文档 / 检入 / 检出 / 撤销检出）

    private async void OnBomCreateDoc(object sender, RoutedEventArgs e)
    {
        var selected = _allNodes.Where(n => n.IsChecked && !string.IsNullOrEmpty(n.FullPath)).ToList();
        if (selected.Count == 0) { MessageBox.Show("请先勾选要创建的组件", "提示"); return; }

        var dirDialog = new SelectDirectoryDialog(_api);
        try { dirDialog.Owner = this; } catch { }
        if (dirDialog.ShowDialog() != true || dirDialog.SelectedDirectory == null) return;

        var pddirId = dirDialog.SelectedDirectory.Id;
        var dirCode = dirDialog.SelectedDirectory.DirCode;
        var creator = SwServices.Auth.CurrentAccount;
        int ok = 0, fail = 0;

        foreach (var node in selected)
        {
            try
            {
                var result = await _api.CreateDocWithFileAsync(node.FullPath, pddirId, dirCode, creator);
                if (result.Success) ok++; else fail++;
            }
            catch { fail++; }
        }

        // 创建 PDBOM：按当前 BOM 树结构建立装配关系（objectClass=PDDFL）
        if (ok > 0 && _rootNode != null)
            await CreateBomRelationsAsync();

        StatusText.Text = $"创建完成: 成功 {ok} 个, 失败 {fail} 个";
        await LoadPropertiesAsync();
    }

    private async void OnBomCheckIn(object sender, RoutedEventArgs e)
    {
        var selected = _allNodes.Where(n => n.IsChecked).ToList();
        if (selected.Count == 0) { MessageBox.Show("请先勾选要检入的组件", "提示"); return; }

        var ids = await ResolvePdflIdsAsync(selected);
        if (ids.Count == 0) { MessageBox.Show("未找到可检入的 PLM 文档", "提示"); return; }

        var success = await _api.CheckInAsync(ids, new List<int>());
        StatusText.Text = success ? "✅ 检入成功" : "检入失败";
        await LoadPropertiesAsync();
    }

    private async void OnBomCheckOut(object sender, RoutedEventArgs e)
    {
        var selected = _allNodes.Where(n => n.IsChecked).ToList();
        if (selected.Count == 0) { MessageBox.Show("请先勾选要检出的组件", "提示"); return; }

        var ids = await ResolvePdflIdsAsync(selected);
        if (ids.Count == 0) { MessageBox.Show("未找到可检出的 PLM 文档", "提示"); return; }

        var success = await _api.CheckOutAsync(ids, new List<int>());
        StatusText.Text = success ? "✅ 检出成功" : "检出失败";
        await LoadPropertiesAsync();
    }

    private async void OnBomUndoCheckOut(object sender, RoutedEventArgs e)
    {
        var selected = _allNodes.Where(n => n.IsChecked).ToList();
        if (selected.Count == 0) { MessageBox.Show("请先勾选要撤销检出的组件", "提示"); return; }

        var ids = await ResolvePdflIdsAsync(selected);
        if (ids.Count == 0) { MessageBox.Show("未找到可撤销检出的 PLM 文档", "提示"); return; }

        var success = await _api.CancelCheckOutAsync(ids, new List<int>());
        StatusText.Text = success ? "✅ 撤销检出成功" : "撤销检出失败";
        await LoadPropertiesAsync();
    }

    /// <summary>按文件名查询 PDDFL ID 列表</summary>
    private async Task<List<int>> ResolvePdflIdsAsync(List<PropNode> nodes)
    {
        var names = nodes.Select(n => Path.GetFileName(n.FileName)).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
        if (names.Count == 0) return new List<int>();
        var results = await _api.CheckDuplicateAsync("PDDFL", names);
        if (results == null) return new List<int>();
        return results.Where(r => r.Exists && r.ExistingId.HasValue).Select(r => r.ExistingId!.Value).ToList();
    }

    /// <summary>按当前 BOM 树构建 PDBOM import-tree 请求并提交</summary>
    private async Task CreateBomRelationsAsync()
    {
        if (_rootNode == null) return;
        var rootName = Path.GetFileName(_rootNode.FileName);
        if (string.IsNullOrEmpty(rootName)) return;
        var rootDoc = await _api.GetDocInfoByFileNameAsync(rootName);
        if (rootDoc == null) return;

        var dto = new BomImportRequestDto
        {
            ObjectClass = "PDDFL",
            ObjectId = rootDoc.FileNo ?? rootDoc.Id.ToString(),
            ObjectVersion = rootDoc.LastVersion ?? "A1.0",
            Children = BuildBomImportChildren(_rootNode)
        };
        await _api.ImportBomTreeAsync(dto);
        _log.Info($"PDBOM 导入完成: root={rootName}");
    }

    private List<BomImportNodeDto> BuildBomImportChildren(PropNode parent)
    {
        var list = new List<BomImportNodeDto>();
        foreach (var child in parent.Children)
        {
            if (string.IsNullOrEmpty(child.FileName)) continue;
            // 数量去重后的结果（DeduplicateChildren 已在构建时处理）
            list.Add(new BomImportNodeDto
            {
                ObjectClass = "PDDFL",
                ObjectId = Path.GetFileNameWithoutExtension(child.FileName),
                ObjectVersion = "A1.0",
                Quantity = child.Quantity,
                Children = BuildBomImportChildren(child)
            });
        }
        return list;
    }
    #endregion

    #region 批量修改属性

    /// <summary>批量修改勾选组件的 SW 文件属性（右键菜单入口）</summary>
    private async void OnContextBatchModifyClick(object sender, RoutedEventArgs e)
    {
        var selected = _allNodes
            .Where(n => n.IsChecked && !string.IsNullOrEmpty(n.FullPath) && File.Exists(n.FullPath))
            .ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("请先勾选要修改的组件（且文件需存在）", "提示",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (_pdcntColumns == null || _pdcntColumns.Count == 0)
        {
            MessageBox.Show("未加载属性列配置，请先点击「刷新」", "提示",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // 预加载字典数据（下拉列表选项，与属性卡片一致）
        var dicColumns = _pdcntColumns.Where(c => !string.IsNullOrEmpty(c.DefaultValue)).ToList();
        var dicCache = new Dictionary<string, List<AdicsItem>>();
        foreach (var dc in dicColumns)
        {
            try
            {
                var items = await _api.GetAdicsByClassAsync(dc.DefaultValue!);
                dicCache[dc.DefaultValue!] = items ?? new List<AdicsItem>();
            }
            catch { }
        }

        var dialog = new BatchModifyDialog(selected, _pdcntColumns, dicCache, _swDoc, _log) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Modifications == null || dialog.Modifications.Count == 0)
            return;

        await ApplyBatchModificationsAsync(selected, dialog.Modifications);
    }

    /// <summary>将修改集逐个写入勾选组件的 SW 文件</summary>
    private async Task ApplyBatchModificationsAsync(List<PropNode> nodes, Dictionary<string, string> modifications)
    {
        int ok = 0, fail = 0;
        var errors = new List<string>();

        foreach (var node in nodes)
        {
            try
            {
                var success = await Task.Run(() => _swDoc.WriteCustomProperties(node.FullPath, modifications));
                if (success) ok++;
                else { fail++; errors.Add($"{node.FileName}: 写入失败"); }
            }
            catch (Exception ex)
            {
                fail++;
                errors.Add($"{node.FileName}: {ex.Message}");
            }
        }

        var msg = $"批量修改完成：成功 {ok} 个，失败 {fail} 个";
        if (errors.Count > 0)
            msg += "\n\n" + string.Join("\n", errors.Take(10));

        StatusText.Text = msg.Replace("\n", "  ");
        MessageBox.Show(msg, "批量修改结果", MessageBoxButton.OK,
            ok > 0 && fail == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    #endregion

    #region 割槽（对话框由 PlmSwAddin 工具栏按钮调用）

    /// <summary>构建割槽参数对话框（静态方法，供 PlmSwAddin 工具栏按钮复用）</summary>
    public static Window BuildGrooveDialog(
        GrooveFeatureService grooveService,
        List<GrooveFeatureService.GrooveStandard> standards,
        GrooveFeatureService.CylinderFaceInfo faceInfo = null,
        Action<string> onStatusUpdate = null,
        string title = "割槽 — 沟槽参数",
        string grooveKind = null)
    {
        var dlg = new Window
        {
            Title = title,
            Width = 520,
            Height = 520,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize
        };

        var grid = new Grid { Margin = new Thickness(12) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0 type
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1 dia
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2 offset
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3 outerDia
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 4 oringRow
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 5 customRow
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 6 preview
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 7 buttons

        // 标准类型（在下拉中增加 O 型圈 与 自定义 选项）
        var typeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        typeRow.Children.Add(new TextBlock { Text = "沟槽标准：", Width = 80, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        var typeCb = new ComboBox { Width = 280, Height = 26, FontSize = 12, DisplayMemberPath = "Name" };
        // O 型圈 与 自定义 为临时占位标准（Type 字段用于识别）
        var oringStd = new GrooveFeatureService.GrooveStandard { Name = "O型圈（建议）", Type = "o-ring" };
        var customStd = new GrooveFeatureService.GrooveStandard { Name = "自定义", Type = "custom" };
        typeCb.Items.Add(oringStd);
        typeCb.Items.Add(customStd);
        foreach (var s in standards) typeCb.Items.Add(s);
        typeCb.SelectedIndex = 0;
        typeRow.Children.Add(typeCb);
        Grid.SetRow(typeRow, 0);
        grid.Children.Add(typeRow);

        // 圆柱面直径（从选中圆柱面自动检测或手动输入）
        var diaRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        diaRow.Children.Add(new TextBlock { Text = "圆柱面直径：", Width = 80, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        string diaText = faceInfo != null ? faceInfo.DiameterMm.ToString("F2") : "";
        var diaBox = new TextBox { Text = diaText, Width = 80, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
        diaRow.Children.Add(diaBox);
        var diaHint = faceInfo != null
            ? new TextBlock { Text = " mm（自动检测）", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A)), Margin = new Thickness(4, 0, 0, 0) }
            : new TextBlock { Text = " mm（未检测到圆柱面，请手动输入）", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26)), Margin = new Thickness(4, 0, 0, 0) };
        diaRow.Children.Add(diaHint);
        Grid.SetRow(diaRow, 1);
        grid.Children.Add(diaRow);

        // 偏移量（沿轴线正/负偏移，单位 mm）
        var offsetRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Visible };
        offsetRow.Children.Add(new TextBlock { Text = "偏移量：", Width = 80, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        var offsetBox = new TextBox { Text = "0", Width = 80, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
        offsetRow.Children.Add(offsetBox);
        offsetRow.Children.Add(new TextBlock { Text = " mm（正=沿轴向+）", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x88,0x88,0x88)), Margin = new Thickness(8,0,0,0) });
        Grid.SetRow(offsetRow, 2);
        grid.Children.Add(offsetRow);

        // 端面槽：外经输入（仅在 Face 模式显示）
        var outerDiaRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
        outerDiaRow.Children.Add(new TextBlock { Text = "外经 (OD)：", Width = 80, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        var outerDiaBox = new TextBox { Text = "", Width = 80, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
        outerDiaRow.Children.Add(outerDiaBox);
        outerDiaRow.Children.Add(new TextBlock { Text = " mm（端面外径）", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x88,0x88,0x88)), Margin = new Thickness(8,0,0,0) });
        Grid.SetRow(outerDiaRow, 3);
        grid.Children.Add(outerDiaRow);

        // O 型圈 / 自定义 输入面板（默认隐藏，根据选择显示）
        // Row 2: O 型圈 选择 + 建议尺寸（使用 WrapPanel 避免字段被遮挡）
        var oringRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
        oringRow.Children.Add(new TextBlock { Text = "O型圈截面：", Width = 80, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        var oringCb = new ComboBox { Width = 240, Height = 26, FontSize = 12 };
        // 从 JSON 配置加载沟槽尺寸（文件: Config/features/oring-sizes.json）
        // JSON 格式支持对象数组: [{"crossSection":2.65, "grooveWidth":3.8, "grooveDepth":1.97, "bottomRadius":0.6, "field":"inner"}, ...]
        var oringEntries = new List<(double CrossSection, double Width, double Depth, double Bottom)>();
        try
        {
            var exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? AppDomain.CurrentDomain.BaseDirectory;
            var cfgPath = Path.Combine(exeDir, "Config", "features", "oring-sizes.json");
            if (File.Exists(cfgPath))
            {
                var txt = File.ReadAllText(cfgPath);
                try
                {
                    var jobj = Newtonsoft.Json.JsonConvert.DeserializeObject(txt) as Newtonsoft.Json.Linq.JObject;
                    if (jobj != null && jobj["grooveDimensions"] is Newtonsoft.Json.Linq.JObject gdim)
                    {
                        // keys of interest
                        var keys = new[] { "1.8", "2.65", "3.55", "5.3", "7.0" };
                        // try hydraulic b then pneumatic
                        var gw = gdim["grooveWidth"] as Newtonsoft.Json.Linq.JObject;
                        var gd = gdim["grooveDepth"] as Newtonsoft.Json.Linq.JObject;
                        foreach (var k in keys)
                        {
                            double width = 0, depth = 0, bottom = 0;
                            try
                            {
                                // hydraulicDynamicOrStatic.b
                                var hyd = gw?["hydraulicDynamicOrStatic"] as Newtonsoft.Json.Linq.JObject;
                                if (hyd != null && hyd["b"] is Newtonsoft.Json.Linq.JObject bobj && bobj[k] != null)
                                    double.TryParse(bobj[k].ToString(), out width);
                                // fallback pneumatic
                                if (width == 0 && gw?["pneumaticDynamic"] != null && gw["pneumaticDynamic"][k] != null)
                                    double.TryParse(gw["pneumaticDynamic"][k].ToString(), out width);

                                // depth: prefer pistonSeal.static
                                if (gd != null && gd["pistonSeal"] != null && gd["pistonSeal"]["static"] != null && gd["pistonSeal"]["static"][k] != null)
                                    double.TryParse(gd["pistonSeal"]["static"][k].ToString(), out depth);
                                else if (gd != null && gd["pistonSeal"] != null && gd["pistonSeal"]["hydraulicDynamic"] != null && gd["pistonSeal"]["hydraulicDynamic"][k] != null)
                                    double.TryParse(gd["pistonSeal"]["hydraulicDynamic"][k].ToString(), out depth);

                                // bottom radius from grooveBottomRadius
                                var gb = gdim["grooveBottomRadius"];
                                if (gb != null && gb[k] != null)
                                {
                                    var br = gb[k].ToString();
                                    // take midpoint of range if like "0.2~0.4"
                                    if (br.Contains("~"))
                                    {
                                        var parts = br.Split('~'); if (parts.Length == 2 && double.TryParse(parts[0], out var p0) && double.TryParse(parts[1], out var p1)) bottom = Math.Round((p0 + p1) / 2.0, 2);
                                    }
                                    else double.TryParse(br, out bottom);
                                }
                            }
                            catch { }
                            if (width > 0 && depth > 0) oringEntries.Add((double.Parse(k), width, depth, bottom));
                        }
                    }
                }
                catch { }
            }
        }
        catch { }
        // 如果未加载到任何条目，使用默认国标线径与表中预设近似值
        if (oringEntries.Count == 0)
        {
            oringEntries.Add((1.8, 2.6, 1.31, 0.30));
            oringEntries.Add((2.65, 3.8, 1.97, 0.60));
            oringEntries.Add((3.55, 5.0, 2.75, 0.60));
            oringEntries.Add((5.3, 7.3, 4.24, 1.00));
            oringEntries.Add((7.0, 9.7, 5.72, 1.00));
        }
        // 填充下拉显示为 "截面 mm  宽×深"
        foreach (var e in oringEntries) oringCb.Items.Add($"{e.CrossSection:F2} mm  W:{e.Width:F2} D:{e.Depth:F2}");
        // 手动输入 选项
        oringCb.Items.Add("手动输入");
        oringCb.SelectedIndex = 0;
        // 建议宽/深输入框（提前声明，供保存按钮使用）
        var oringWidthBox = new TextBox { Width = 60, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
        var oringDepthBox = new TextBox { Width = 60, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };

        // 不再提供“保存到手册”按钮，手动编辑 oring-sizes.json 可管理尺寸
        oringRow.Children.Add(oringCb);
        oringRow.Children.Add(new TextBlock { Text = "  建议槽宽(mm):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8,0,4,0) });
        oringRow.Children.Add(oringWidthBox);
        oringRow.Children.Add(new TextBlock { Text = "  建议槽深(mm):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8,0,4,0) });
        oringRow.Children.Add(oringDepthBox);
        Grid.SetRow(oringRow, 4);
        grid.Children.Add(oringRow);

        // Row 3: 自定义 输入（对端面槽显示: 内圈直径, 宽度, 深度）
        var customRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
        // 内圈直径（仅端面槽显示）
        var innerDiaLabel = new TextBlock { Text = "内圈直径：", Width = 80, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Visibility = Visibility.Collapsed };
        var innerDiaBox = new TextBox { Width = 80, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        customRow.Children.Add(innerDiaLabel);
        customRow.Children.Add(innerDiaBox);
        // 宽度
        var widthLabel = new TextBlock { Text = "自定义 宽×深：", Width = 80, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        var customWidthBox = new TextBox { Width = 80, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
        customRow.Children.Add(widthLabel);
        customRow.Children.Add(customWidthBox);
        customRow.Children.Add(new TextBlock { Text = " mm × ", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6,0,6,0) });
        var customDepthBox = new TextBox { Width = 80, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
        customRow.Children.Add(customDepthBox);
        Grid.SetRow(customRow, 5);
        grid.Children.Add(customRow);

        // 预览尺寸面板
        var previewBorder = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xE4, 0xE7, 0xED)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromRgb(0xF8, 0xF9, 0xFB)),
            Padding = new Thickness(8),
            Margin = new Thickness(0, 0, 0, 8),
            CornerRadius = new CornerRadius(3)
        };
        var previewStack = new StackPanel();
        var previewTitle = new TextBlock { Text = "计算尺寸（基于孔直径）", FontWeight = FontWeights.Bold, FontSize = 11, Margin = new Thickness(0, 0, 0, 4) };
        previewStack.Children.Add(previewTitle);
        var previewText = new TextBlock { Text = "请先输入孔直径并选择标准", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88)) };
        previewStack.Children.Add(previewText);
        previewBorder.Child = previewStack;
        Grid.SetRow(previewBorder, 6);
        grid.Children.Add(previewBorder);

        // 计算并更新建议值（O 型圈建议：width = cs*1.5, depth = cs*0.5）
        Action<double> fillOringSuggestions = (cs) =>
        {
            double w = Math.Round(cs * 1.5, 2);
            double dd = Math.Round(cs * 0.5, 2);
            oringWidthBox.Text = w.ToString("F2");
            oringDepthBox.Text = dd.ToString("F2");
        };

        // 更新预览（使用 diaBox 作为孔直径来源）。对于 O 型圈/自定义，构造临时标准传入 Calculate
        Action updatePreview = () =>
        {
            if (typeCb.SelectedItem is not GrooveFeatureService.GrooveStandard std) return;
            double d = faceInfo?.DiameterMm ?? 50;
            try { if (!string.IsNullOrEmpty(diaBox.Text)) d = double.Parse(diaBox.Text); } catch { }

            GrooveFeatureService.GrooveStandard useStd = std;
            if (std.Type == "o-ring")
            {
                // 如果 O 型圈下拉选择了预置条目，则直接填入对应宽深
                if (oringCb.SelectedIndex >= 0 && oringCb.SelectedIndex < oringEntries.Count)
                {
                    var ee = oringEntries[oringCb.SelectedIndex];
                    oringWidthBox.Text = ee.Width.ToString("F2");
                    oringDepthBox.Text = ee.Depth.ToString("F2");
                }
                else
                {
                    // 手动输入时，若为空则使用经验默认
                    if (string.IsNullOrEmpty(oringWidthBox.Text) || string.IsNullOrEmpty(oringDepthBox.Text))
                        fillOringSuggestions(2.65);
                }

                double w = 0, dd = 0;
                double.TryParse(oringWidthBox.Text, out w);
                double.TryParse(oringDepthBox.Text, out dd);

                if (w <= 0 || dd <= 0)
                {
                    // 兜底：若下拉有预置，使用其值
                    if (oringCb.SelectedIndex >= 0 && oringCb.SelectedIndex < oringEntries.Count)
                    {
                        var ee = oringEntries[oringCb.SelectedIndex];
                        w = ee.Width; dd = ee.Depth;
                        oringWidthBox.Text = w.ToString("F2");
                        oringDepthBox.Text = dd.ToString("F2");
                    }
                    else
                    {
                        w = 4.0; dd = 1.5;
                    }
                }

                // 构造临时标准，使 Calculate 返回指定宽深
                var tmp = new GrooveFeatureService.GrooveStandard { Name = std.Name, Type = std.Type, Lookup = new Dictionary<string, GrooveFeatureService.LookupEntry>() };
                string key = d.ToString("F2");
                tmp.Lookup[key] = new GrooveFeatureService.LookupEntry { M = w, D2 = d + 2.0 * dd };
                useStd = tmp;
            }
            else if (std.Type == "custom")
            {
                double w = 0, dd = 0;
                double.TryParse(customWidthBox.Text, out w);
                double.TryParse(customDepthBox.Text, out dd);
                if (w > 0 && dd > 0)
                {
                    var tmp = new GrooveFeatureService.GrooveStandard { Name = std.Name, Type = std.Type, Lookup = new Dictionary<string, GrooveFeatureService.LookupEntry>() };
                    string key = d.ToString("F2");
                    // 如果是端面槽，允许用户输入内圈直径作为 D2
                    double idiam = 0;
                    try { if (innerDiaBox != null && innerDiaBox.Visibility == Visibility.Visible) double.TryParse(innerDiaBox.Text, out idiam); } catch { }
                    if (idiam > 0)
                        tmp.Lookup[key] = new GrooveFeatureService.LookupEntry { M = w, D2 = idiam };
                    else
                        tmp.Lookup[key] = new GrooveFeatureService.LookupEntry { M = w, D2 = d + 2.0 * dd };
                    useStd = tmp;
                }
            }

            var dims = grooveService.Calculate(useStd, d);
            previewText.Text = $"圆柱面直径: {d} mm\n" +
                $"槽宽: {dims.GrooveWidth:F2} mm | 槽深: {dims.GrooveDepth:F2} mm\n" +
                $"槽底圆角: R{dims.BottomRadius:F2}";
            if (dims.TopChamfer.HasValue)
                previewText.Text += $"\n槽口倒角: {dims.TopChamfer:F1}×{dims.ChamferAngle}°";
        };

        // 切换可见性与事件绑定
        typeCb.SelectionChanged += (_, _) =>
        {
            if (typeCb.SelectedItem is GrooveFeatureService.GrooveStandard s)
            {
                    if (s.Type == "o-ring")
                    {
                        oringRow.Visibility = Visibility.Visible;
                        customRow.Visibility = Visibility.Collapsed;
                        innerDiaLabel.Visibility = Visibility.Collapsed;
                        innerDiaBox.Visibility = Visibility.Collapsed;
                        // 填充建议或预置值
                        try
                        {
                    if (oringCb.SelectedIndex >= 0 && oringCb.SelectedIndex < oringEntries.Count)
                            {
                                var ee2 = oringEntries[oringCb.SelectedIndex];
                                oringWidthBox.Text = ee2.Width.ToString("F2");
                                oringDepthBox.Text = ee2.Depth.ToString("F2");
                            }
                            else { fillOringSuggestions(2.65); }
                        }
                        catch { fillOringSuggestions(2.65); }
                    }
                else if (s.Type == "custom")
                {
                    oringRow.Visibility = Visibility.Collapsed;
                    customRow.Visibility = Visibility.Visible;
                    // 端面模式显示外经框，而非内圈直径
                    if (!string.IsNullOrEmpty(grooveKind) && grooveKind.Equals("Face", StringComparison.OrdinalIgnoreCase))
                    {
                        outerDiaRow.Visibility = Visibility.Visible;
                        innerDiaLabel.Visibility = Visibility.Collapsed;
                        innerDiaBox.Visibility = Visibility.Collapsed;
                    try { outerDiaBox.Dispatcher.BeginInvoke(new Action(() => { outerDiaBox.Focus(); outerDiaBox.BringIntoView(); })); } catch { }
                    }
                    else
                    {
                        outerDiaRow.Visibility = Visibility.Collapsed;
                    }
                    // 对端面槽显示内圈直径输入
                }
                else
                {
                    oringRow.Visibility = Visibility.Collapsed;
                    customRow.Visibility = Visibility.Collapsed;
                    innerDiaLabel.Visibility = Visibility.Collapsed;
                    innerDiaBox.Visibility = Visibility.Collapsed;
                    outerDiaRow.Visibility = Visibility.Collapsed;
                }
            }
            updatePreview();
        };

        diaBox.TextChanged += (_, _) => updatePreview();
        oringCb.SelectionChanged += (_, _) =>
        {
            if (oringCb.SelectedIndex >= 0 && oringCb.SelectedIndex < oringEntries.Count)
            {
                var ee = oringEntries[oringCb.SelectedIndex];
                oringWidthBox.Text = ee.Width.ToString("F2");
                oringDepthBox.Text = ee.Depth.ToString("F2");
            }
            updatePreview();
        };
        oringWidthBox.TextChanged += (_, _) => updatePreview();
        oringDepthBox.TextChanged += (_, _) => updatePreview();
        customWidthBox.TextChanged += (_, _) => updatePreview();
        customDepthBox.TextChanged += (_, _) => updatePreview();
        // 根据传入的 grooveKind 设置初始默认行为：外/内/端 默认选 O 型圈
        if (!string.IsNullOrEmpty(grooveKind) &&
            (grooveKind.Equals("External", StringComparison.OrdinalIgnoreCase)
             || grooveKind.Equals("Internal", StringComparison.OrdinalIgnoreCase)
             || grooveKind.Equals("Face", StringComparison.OrdinalIgnoreCase)))
        {
            try { typeCb.SelectedItem = oringStd; } catch { typeCb.SelectedIndex = 0; }
            oringRow.Visibility = Visibility.Visible;
            customRow.Visibility = Visibility.Collapsed;
            innerDiaLabel.Visibility = Visibility.Collapsed;
            innerDiaBox.Visibility = Visibility.Collapsed;
            // Face 模式显示外经输入
            if (grooveKind.Equals("Face", StringComparison.OrdinalIgnoreCase))
            {
                outerDiaRow.Visibility = Visibility.Visible;
                try { outerDiaBox.Dispatcher.BeginInvoke(new Action(() => { outerDiaBox.Focus(); outerDiaBox.BringIntoView(); })); } catch { }
            }
        }
        updatePreview();

        // 如果为端面模式，尝试自动检测已选端面并填充外径
        if (!string.IsNullOrEmpty(grooveKind) && grooveKind.Equals("Face", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var detected = grooveService.TryDetectSelectedPlaneFace(0);
                if (detected != null)
                {
                    outerDiaBox.Text = detected.DiameterMm.ToString("F2");
                    // 也把 faceInfo 更新为检测到的端面，避免后续要求再次选择
                    faceInfo = detected;
                    try { outerDiaBox.Dispatcher.BeginInvoke(new Action(() => { outerDiaBox.Focus(); outerDiaBox.BringIntoView(); })); } catch { }
                }
            }
            catch { }
        }

        // 按钮
        var btnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0)
        };
        var cancelBtn = new Button { Content = "取消", Width = 70, Height = 28, Margin = new Thickness(0, 0, 8, 0) };
        cancelBtn.Click += (_, _) => { dlg.DialogResult = false; dlg.Close(); };
        var okBtn = new Button
        {
            Content = "创建沟槽", Width = 90, Height = 28,
            Background = new SolidColorBrush(Color.FromRgb(0x7C, 0x3E, 0xDA)),
            Foreground = Brushes.White, BorderThickness = new Thickness(0)
        };
        okBtn.Click += (_, _) =>
        {
            if (typeCb.SelectedItem is not GrooveFeatureService.GrooveStandard std)
            { MessageBox.Show("请选择沟槽标准", "提示"); return; }
            // 非端面槽需要预先选中圆柱面；端面槽不需要选中圆柱面
            if (string.IsNullOrEmpty(grooveKind) || !grooveKind.Equals("Face", StringComparison.OrdinalIgnoreCase))
            {
                if (faceInfo == null)
                {
                    MessageBox.Show("请先在 SolidWorks 中选择一个圆柱面", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            onStatusUpdate?.Invoke("正在创建沟槽特征...");

            // 构造实际传入 CreateGrooveFeature 的标准（支持 O 型圈 / 自定义）
            double d = faceInfo?.DiameterMm ?? 50;
            try { if (!string.IsNullOrEmpty(diaBox.Text)) d = double.Parse(diaBox.Text); } catch { }
            GrooveFeatureService.GrooveStandard useStd = std;
            if (std.Type == "o-ring")
            {
                double w = 0, dd = 0;
                double.TryParse(oringWidthBox.Text, out w);
                double.TryParse(oringDepthBox.Text, out dd);
                if (w <= 0 || dd <= 0)
                {
                    try { double cs = double.Parse((string)oringCb.SelectedItem); w = Math.Round(cs * 1.5, 2); dd = Math.Round(cs * 0.5, 2); }
                    catch { w = 4.0; dd = 1.5; }
                }
                var tmp = new GrooveFeatureService.GrooveStandard { Name = $"O型圈 建议 ({w}×{dd})", Type = std.Type, Lookup = new Dictionary<string, GrooveFeatureService.LookupEntry>() };
                string key = d.ToString("F2");
                tmp.Lookup[key] = new GrooveFeatureService.LookupEntry { M = w, D2 = d + 2.0 * dd };
                useStd = tmp;
            }
            else if (std.Type == "custom")
            {
                double w = 0, dd = 0;
                double.TryParse(customWidthBox.Text, out w);
                double.TryParse(customDepthBox.Text, out dd);
                if (w > 0 && dd > 0)
                {
                    var tmp = new GrooveFeatureService.GrooveStandard { Name = $"自定义 ({w}×{dd})", Type = std.Type, Lookup = new Dictionary<string, GrooveFeatureService.LookupEntry>() };
                    string key = d.ToString("F2");
                    tmp.Lookup[key] = new GrooveFeatureService.LookupEntry { M = w, D2 = d + 2.0 * dd };
                    useStd = tmp;
                }
                else
                {
                    MessageBox.Show("请为自定义输入有效的宽度和深度（mm）", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            // 对于端面槽，先尝试检测所选端面并根据外经构造 faceInfo
            var faceForCreate = faceInfo;
            if (!string.IsNullOrEmpty(grooveKind) && grooveKind.Equals("Face", StringComparison.OrdinalIgnoreCase))
            {
                double outerD = 0;
                try { if (!string.IsNullOrEmpty(outerDiaBox.Text)) outerD = double.Parse(outerDiaBox.Text); } catch { }
                if (outerD <= 0)
                {
                    MessageBox.Show("端面槽请先在 SolidWorks 中选择一个端面，并在外经字段输入外径(mm)", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                var pf = grooveService.TryDetectSelectedPlaneFace(outerD);
                if (pf == null)
                {
                    MessageBox.Show("未检测到已选的平面端面，请在 SolidWorks 中选择一个端面后重试", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                faceForCreate = pf;
            }

            // 处理偏移量并调用对应创建函数
            var faceForCreateFinal = faceForCreate;
            double offsetVal = 0;
            try { if (!string.IsNullOrEmpty(offsetBox.Text)) double.TryParse(offsetBox.Text, out offsetVal); } catch { offsetVal = 0; }

            bool ok = false;
            if (!string.IsNullOrEmpty(grooveKind) && grooveKind.Equals("Face", StringComparison.OrdinalIgnoreCase))
            {
                // faceForCreate 已由 TryDetectSelectedPlaneFace 初始化为选中端面
                double outerD2 = 0;
                try { if (!string.IsNullOrEmpty(outerDiaBox.Text)) outerD2 = double.Parse(outerDiaBox.Text); } catch { outerD2 = 0; }
                ok = grooveService.CreateFaceGrooveFeature(useStd, faceForCreateFinal, outerD2, offsetVal);
            }
            else
            {
                // apply offset for cylinder grooves (offset in mm -> convert to meters)
                try
                {
                    if (faceForCreateFinal != null && Math.Abs(offsetVal) > 1e-9)
                    {
                        double offM = offsetVal / 1000.0;
                        faceForCreateFinal = new GrooveFeatureService.CylinderFaceInfo
                        {
                            OriginX = faceForCreateFinal.OriginX,
                            OriginY = faceForCreateFinal.OriginY,
                            OriginZ = faceForCreateFinal.OriginZ,
                            AxisX = faceForCreateFinal.AxisX,
                            AxisY = faceForCreateFinal.AxisY,
                            AxisZ = faceForCreateFinal.AxisZ,
                            Radius = faceForCreateFinal.Radius,
                            DiameterMm = faceForCreateFinal.DiameterMm,
                            IsInner = faceForCreateFinal.IsInner,
                            MidX = faceForCreateFinal.MidX + faceForCreateFinal.AxisX * offM,
                            MidY = faceForCreateFinal.MidY + faceForCreateFinal.AxisY * offM,
                            MidZ = faceForCreateFinal.MidZ + faceForCreateFinal.AxisZ * offM
                        };
                    }
                }
                catch { faceForCreateFinal = faceForCreate; }
                ok = grooveService.CreateGrooveFeature(useStd, faceForCreateFinal);
            }
            if (ok)
            {
                onStatusUpdate?.Invoke($"✅ 沟槽特征创建成功: {useStd.Name}");
                dlg.DialogResult = true;
                dlg.Close();
            }
            else
            {
                onStatusUpdate?.Invoke("沟槽创建失败，请确认已选择圆柱面");
                MessageBox.Show("创建失败。\n\n请确认:\n• 已在 SolidWorks 中选择一个圆柱面\n• 该面为圆柱面（内孔壁或外圆柱面）",
                    "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };
        btnRow.Children.Add(cancelBtn);
        btnRow.Children.Add(okBtn);
        Grid.SetRow(btnRow, 7);
        grid.Children.Add(btnRow);

        // 包裹在 ScrollViewer 以防字段在小窗口中被遮挡
        var scroll = new ScrollViewer { Content = grid, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        dlg.Content = scroll;
        return dlg;
    }

    #endregion

    #region 键槽（对话框由 PlmSwAddin 工具栏按钮调用）

    /// <summary>构建键槽参数对话框（静态方法，供 PlmSwAddin 工具栏按钮复用）。</summary>
    public static Window BuildKeywayDialog(
        KeywayFeatureService keywayService,
        KeywayFeatureService.KeywayDimensions dim,
        GrooveFeatureService.CylinderFaceInfo faceInfo,
        bool isShaftKeyway,
        Action<string> onStatusUpdate = null,
        string title = "键槽 — 参数")
    {
        var dlg = new Window
        {
            Title = title,
            Width = 480,
            Height = 380,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize
        };

        var grid = new Grid { Margin = new Thickness(12) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0 类型
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1 直径
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2 b/t/L
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3 偏移
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 4 预览
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 5 按钮

        string kindText = isShaftKeyway ? "轴键槽（外圆柱面）" : "孔键槽（内圆柱面/毂）";
        var typeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        typeRow.Children.Add(new TextBlock { Text = "键槽类型：", Width = 90, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        typeRow.Children.Add(new TextBlock { Text = kindText, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, FontWeight = FontWeights.Bold });
        Grid.SetRow(typeRow, 0);
        grid.Children.Add(typeRow);

        // 圆柱面直径
        var diaRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        diaRow.Children.Add(new TextBlock { Text = "圆柱面直径：", Width = 90, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        string diaText = faceInfo != null ? faceInfo.DiameterMm.ToString("F2") : "";
        var diaBox = new TextBox { Text = diaText, Width = 80, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
        diaRow.Children.Add(diaBox);
        var diaHint = faceInfo != null
            ? new TextBlock { Text = " mm（自动检测）", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A)), Margin = new Thickness(4, 0, 0, 0) }
            : new TextBlock { Text = " mm（未检测到圆柱面，请手动输入）", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26)), Margin = new Thickness(4, 0, 0, 0) };
        diaRow.Children.Add(diaHint);
        Grid.SetRow(diaRow, 1);
        grid.Children.Add(diaRow);

        // 键宽 b / 槽深 t / 键长 L（可手动覆盖）
        var dimPanel = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        dimPanel.Children.Add(new TextBlock { Text = "键宽 b：", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        var bBox = new TextBox { Text = dim?.KeyWidth.ToString("F2") ?? "", Width = 60, Height = 26, FontSize = 12, Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        dimPanel.Children.Add(bBox);
        dimPanel.Children.Add(new TextBlock { Text = "槽深 t：", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        var tBox = new TextBox { Text = dim?.GrooveDepth.ToString("F2") ?? "", Width = 60, Height = 26, FontSize = 12, Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        dimPanel.Children.Add(tBox);
        dimPanel.Children.Add(new TextBlock { Text = "键长 L：", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        var lBox = new TextBox { Text = dim?.KeyLength.ToString("F2") ?? "", Width = 60, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
        dimPanel.Children.Add(lBox);
        dimPanel.Children.Add(new TextBlock { Text = " mm", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Margin = new Thickness(4, 0, 0, 0) });
        Grid.SetRow(dimPanel, 2);
        grid.Children.Add(dimPanel);

        // 偏移量
        var offsetRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        offsetRow.Children.Add(new TextBlock { Text = "轴向偏移：", Width = 90, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        var offsetBox = new TextBox { Text = "0", Width = 80, Height = 26, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
        offsetRow.Children.Add(offsetBox);
        offsetRow.Children.Add(new TextBlock { Text = " mm（正=沿轴线正方向）", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88)), Margin = new Thickness(4, 0, 0, 0) });
        Grid.SetRow(offsetRow, 3);
        grid.Children.Add(offsetRow);

        // 预览面板
        var previewBorder = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xE4, 0xE7, 0xED)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromRgb(0xF8, 0xF9, 0xFB)),
            Padding = new Thickness(8),
            Margin = new Thickness(0, 0, 0, 8),
            CornerRadius = new CornerRadius(3)
        };
        var previewStack = new StackPanel();
        var previewTitle = new TextBlock { Text = "查得标准", FontWeight = FontWeights.Bold, FontSize = 11, Margin = new Thickness(0, 0, 0, 4) };
        previewStack.Children.Add(previewTitle);
        var previewText = new TextBlock
        {
            Text = dim != null
                ? $"{dim.StandardLabel}\nb={dim.KeyWidth:F2} mm  t={dim.GrooveDepth:F2} mm  L={dim.KeyLength:F2} mm"
                : "请输入圆柱面直径",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33))
        };
        previewStack.Children.Add(previewText);
        previewBorder.Child = previewStack;
        Grid.SetRow(previewBorder, 4);
        grid.Children.Add(previewBorder);

        // 按钮
        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCancel = new Button { Content = "取消", Width = 80, Height = 28, Margin = new Thickness(0, 0, 8, 0) };
        var btnOk = new Button { Content = "创建键槽", Width = 100, Height = 28, IsDefault = true };
        btnRow.Children.Add(btnCancel);
        btnRow.Children.Add(btnOk);
        Grid.SetRow(btnRow, 5);
        grid.Children.Add(btnRow);

        // 直径变化时自动查表更新预览
        void RefreshPreview()
        {
            double d = faceInfo?.DiameterMm ?? 0;
            double.TryParse(diaBox.Text, out d);
            if (d <= 0) { previewText.Text = "请输入有效直径"; return; }
            var lookup = keywayService.Lookup(d, isShaftKeyway);
            if (lookup == null) { previewText.Text = $"直径 {d:F1} mm 未查到标准"; return; }
            previewText.Text = $"{lookup.StandardLabel}\nb={lookup.KeyWidth:F2} mm  t={lookup.GrooveDepth:F2} mm  L={lookup.KeyLength:F2} mm";
            // 若用户未手动修改则同步
            if (string.IsNullOrWhiteSpace(bBox.Text) || bBox.Text == dim?.KeyWidth.ToString("F2")) bBox.Text = lookup.KeyWidth.ToString("F2");
            if (string.IsNullOrWhiteSpace(tBox.Text) || tBox.Text == dim?.GrooveDepth.ToString("F2")) tBox.Text = lookup.GrooveDepth.ToString("F2");
            if (string.IsNullOrWhiteSpace(lBox.Text) || lBox.Text == dim?.KeyLength.ToString("F2")) lBox.Text = lookup.KeyLength.ToString("F2");
        }
        diaBox.TextChanged += (s, e) => RefreshPreview();

        btnCancel.Click += (s, e) => dlg.DialogResult = false;
        btnOk.Click += (s, e) =>
        {
            try
            {
                double d = 0, b = 0, t = 0, L = 0, off = 0;
                double.TryParse(diaBox.Text, out d);
                double.TryParse(bBox.Text, out b);
                double.TryParse(tBox.Text, out t);
                double.TryParse(lBox.Text, out L);
                double.TryParse(offsetBox.Text, out off);
                if (d <= 0 || b <= 0 || t <= 0 || L <= 0)
                {
                    MessageBox.Show("请填写有效的直径/键宽/槽深/键长数值。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                // 若用户没有选中圆柱面，重新尝试检测
                var fi = faceInfo ?? keywayService.TryDetectSelectedCylinderFace();
                if (fi == null)
                {
                    MessageBox.Show("未检测到选中的圆柱面，请在模型上选中轴或孔的圆柱面后再点击按钮。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                // 用输入的直径覆盖检测值（允许用户修正）
                fi.DiameterMm = d;
                fi.Radius = (d / 2.0) / 1000.0;

                var useDim = new KeywayFeatureService.KeywayDimensions
                {
                    KeyWidth = b,
                    KeyHeight = Math.Max(b, 2),
                    GrooveDepth = t,
                    KeyLength = L,
                    StandardLabel = dim?.StandardLabel ?? "手动输入"
                };

                btnOk.IsEnabled = false;
                btnCancel.IsEnabled = false;
                bool ok = keywayService.CreateKeywayFeature(useDim, fi, isShaftKeyway, off);
                if (ok)
                {
                    onStatusUpdate?.Invoke($"键槽创建成功: b={b:F2} t={t:F2} L={L:F2}");
                    dlg.DialogResult = true;
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show("键槽特征创建失败，请检查选中面和参数是否合适。", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    btnOk.IsEnabled = true;
                    btnCancel.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"创建键槽失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                btnOk.IsEnabled = true;
                btnCancel.IsEnabled = true;
            }
        };

        var scroll = new ScrollViewer { Content = grid, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        dlg.Content = scroll;
        return dlg;
    }

    #endregion

    #region 右键菜单

    private void OnContextOpenClick(object sender, RoutedEventArgs e)
    {
        var flat = GetSelectedFlatNode();
        if (flat == null || string.IsNullOrEmpty(flat.Node.FullPath)) return;

        var path = flat.Node.FullPath;
        if (!File.Exists(path))
        {
            StatusText.Text = $"文件不存在: {path}";
            return;
        }

        try
        {
            // 检查是否已在 SW 中打开
            try
            {
                var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                    System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
                var docs = swApp.GetDocuments() as object[];
                if (docs != null)
                {
                    foreach (var d in docs)
                    {
                        var doc = (SolidWorks.Interop.sldworks.ModelDoc2)d;
                        try
                        {
                            if (string.Equals(doc.GetPathName(), path, StringComparison.OrdinalIgnoreCase))
                            {
                                // 已打开 → 激活该文档窗口
                                swApp.ActivateDoc3(Path.GetFileName(path), true, 0, 0);
                                StatusText.Text = $"已激活: {Path.GetFileName(path)}";
                                return;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }

            // 未打开 → 用 Process.Start 通过关联程序打开
            System.Diagnostics.Process.Start(path);
            StatusText.Text = $"正在打开: {Path.GetFileName(path)}";
        }
        catch (Exception ex)
        {
            _log.Error($"打开文件失败: {ex.Message}");
            StatusText.Text = $"打开失败: {ex.Message}";
        }
    }

    private void OnContextPropCardClick(object sender, RoutedEventArgs e)
    {
        var flat = GetSelectedFlatNode();
        if (flat == null || string.IsNullOrEmpty(flat.Node.FullPath)) return;
        ShowPropertyCardDialog(flat.Node);
    }

    /// <summary>获取 PropList 当前选中的 FlatNode</summary>
    private FlatNode GetSelectedFlatNode()
    {
        if (PropList.SelectedItem is FlatNode flat)
            return flat;
        return null;
    }

    /// <summary>自动编号：仅对焦点行的直接子项编号（按父项层级自动选择部件流水位）</summary>
    private void OnContextAutoNumberClick(object sender, RoutedEventArgs e)
    {
        var flat = GetSelectedFlatNode();
        if (flat == null) return;
        var parentNode = flat.Node;

        var drawingCol = _pdcntColumns.FirstOrDefault(c =>
            c.IsFlag && string.Equals(c.FileType, "SLDASM", StringComparison.OrdinalIgnoreCase));
        if (drawingCol == null)
        {
            StatusText.Text = "未找到图号列（需 PDCNT 中 FileType='SLDASM' 且 IsFlag=true）";
            return;
        }

        var parentNumber = parentNode.DynamicProps.TryGetValue(drawingCol.FileAttr, out var pn) ? pn : "";
        if (string.IsNullOrEmpty(parentNumber) || parentNumber.Length < 18)
        {
            StatusText.Text = $"父项图号格式不正确（需18位），当前: {parentNumber}";
            return;
        }

        string prefix = parentNumber.Substring(0, 8);
        string l1 = parentNumber.Substring(8, 2);   // 9-10 一级
        string l2 = parentNumber.Substring(10, 2);  // 11-12 二级
        string l3 = parentNumber.Substring(12, 2);  // 13-14 三级

        // 确定父项深度：最后一个非"00"的部件位
        int depth = l1 != "00" ? (l2 != "00" ? (l3 != "00" ? 3 : 2) : 1) : 0;
        // 父项保留的部件号（继承到子项的对应位置）
        string keepL1 = depth >= 1 ? l1 : "00";
        string keepL2 = depth >= 2 ? l2 : "00";
        string keepL3 = depth >= 3 ? l3 : "00";

        var clsColumn = _pdcntColumns.FirstOrDefault(c =>
            string.Equals(c.FileAttrName, "分类", StringComparison.OrdinalIgnoreCase));

        // 确认提示
        var childCount = parentNode.Children.Count;
        if (MessageBox.Show(
            $"确认对「{parentNode.FileName}」的直接子项（共 {childCount} 个）进行自动编号？\n\n" +
            $"规则：分类为「自制件」或空值参与编号\n" +
            $"父项图号: {parentNumber}",
            "自动编号确认", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        int asmCounter = 1;
        int partCounter = 1;

        foreach (var child in parentNode.Children)
        {
            string classification = "";
            if (clsColumn != null && child.DynamicProps.TryGetValue(clsColumn.FileAttr, out var cls))
                classification = cls ?? "";
            if (!string.IsNullOrEmpty(classification) &&
                !string.Equals(classification, "自制件", StringComparison.OrdinalIgnoreCase))
                continue;

            string newNumber;
            if (child.IsAssembly && depth < 3)
            {
                // 部件：在下一个空闲部件位编流水号
                string aL1 = keepL1, aL2 = keepL2, aL3 = keepL3;
                if (depth == 0) aL1 = $"{asmCounter:D2}";
                else if (depth == 1) aL2 = $"{asmCounter:D2}";
                else aL3 = $"{asmCounter:D2}";
                newNumber = $"{prefix}{aL1}{aL2}{aL3}0000";
                asmCounter++;
            }
            else
            {
                // 零件：保持父项部件号，在15-16位编流水号
                newNumber = $"{prefix}{keepL1}{keepL2}{keepL3}{partCounter:D2}00";
                partCounter++;
            }

            child.DynamicProps[drawingCol.FileAttr] = newNumber;
            int idx = _pdcntColumns.IndexOf(drawingCol);
            if (idx >= 0 && idx < child.ColumnValues.Count)
                child.ColumnValues[idx] = newNumber;

            try { _swDoc.WriteSingleCustomProperty(child.FullPath, drawingCol.FileAttr, newNumber); }
            catch (Exception ex) { _log.Warn($"自动编号写入失败 [{child.FileName}]: {ex.Message}"); }
        }

        BuildFlatList();
        PropList.Items.Refresh();
        StatusText.Text = $"自动编号完成: 部件 {asmCounter - 1} 个, 零件 {partCounter - 1} 个";
    }

    /// <summary>清理文件：删除根节点目录中不在 BOM 列表内的文件（保留同名工程图）</summary>
    private void OnContextCleanFilesClick(object sender, RoutedEventArgs e)
    {
        if (_rootNode == null) return;

        var rootDir = Path.GetDirectoryName(_rootNode.FullPath);
        if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir))
        {
            MessageBox.Show($"根目录不存在: {rootDir}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        // 收集 BOM 中所有文件名（不带扩展名和扩展名）
        var bomFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void CollectBomFiles(PropNode node)
        {
            if (!string.IsNullOrEmpty(node.FileName))
            {
                bomFiles.Add(node.FileName);
                bomFiles.Add(Path.GetFileNameWithoutExtension(node.FileName));
            }
            foreach (var c in node.Children) CollectBomFiles(c);
        }
        CollectBomFiles(_rootNode);

        if (MessageBox.Show(
            $"确认清理「{rootDir}」目录？\n\n将删除不在 BOM 列表中的文件（保留同名 .slddrw 工程图）\nBOM 文件数: {bomFiles.Count / 2}",
            "清理文件确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            var allFiles = Directory.GetFiles(rootDir, "*.*", SearchOption.AllDirectories);
            int deleted = 0;
            foreach (var file in allFiles)
            {
                var fileName = Path.GetFileName(file);
                var nameWithoutExt = Path.GetFileNameWithoutExtension(file);

                // 在 BOM 列表中 → 保留
                if (bomFiles.Contains(fileName) || bomFiles.Contains(nameWithoutExt))
                    continue;

                // 是 BOM 中某文件的同名工程图 → 保留
                if (string.Equals(Path.GetExtension(file), ".slddrw", StringComparison.OrdinalIgnoreCase)
                    && bomFiles.Contains(nameWithoutExt))
                    continue;

                try { File.Delete(file); deleted++; }
                catch (Exception ex) { _log.Warn($"删除文件失败 [{file}]: {ex.Message}"); }
            }

            // 清理空目录（从深到浅，跳过根目录）
            int dirsDeleted = 0;
            try
            {
                var subDirs = Directory.GetDirectories(rootDir, "*", SearchOption.AllDirectories)
                    .OrderByDescending(d => d.Length).ToList(); // 深层优先
                foreach (var dir in subDirs)
                {
                    if (dir == rootDir) continue;
                    if (!Directory.EnumerateFileSystemEntries(dir).Any())
                        try { Directory.Delete(dir); dirsDeleted++; } catch { }
                }
            }
            catch (Exception ex) { _log.Warn($"清理空目录失败: {ex.Message}"); }

            StatusText.Text = $"清理完成: 删除 {deleted} 个文件, {dirsDeleted} 个空目录";
            MessageBox.Show($"清理完成\n目录: {rootDir}\n删除: {deleted} 个文件, {dirsDeleted} 个空目录\n保留: BOM列表 + 同名工程图",
                "清理文件", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            _log.Error($"清理文件失败: {ex}");
            StatusText.Text = $"清理失败: {ex.Message}";
        }
    }

    private void OnExportSelfMade(object sender, RoutedEventArgs e) => ExportSummary(true);
    private void OnExportPurchased(object sender, RoutedEventArgs e) => ExportSummary(false);

    /// <summary>导出勾选项目的工程图为 PDF/DWG</summary>
    private void ExportCheckedDrawings(string format)
    {
        try
        {
            var checkedNodes = _allNodes.Where(n => n.IsChecked).ToList();
            if (checkedNodes.Count == 0)
            {
                MessageBox.Show("请先勾选要导出的项目。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 根目录
            string rootDir = Path.GetDirectoryName(_rootNode?.FullPath ?? "");
            if (string.IsNullOrEmpty(rootDir))
            {
                MessageBox.Show("无法确定根目录。", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // 输出目录
            string outDir = Path.Combine(rootDir, format);
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

            var swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
            int done = 0, skipped = 0;
            var errors = new List<string>();

            foreach (var node in checkedNodes)
            {
                try
                {
                    string partPath = node.FullPath;
                    if (!File.Exists(partPath)) { skipped++; continue; }

                    // 找同名工程图（.SLDDRW）
                    string baseName = Path.GetFileNameWithoutExtension(partPath);
                    string partDir = Path.GetDirectoryName(partPath) ?? rootDir;
                    string drwPath = Path.Combine(partDir, baseName + ".SLDDRW");

                    if (!File.Exists(drwPath))
                    {
                        // 也在根目录找
                        drwPath = Path.Combine(rootDir, baseName + ".SLDDRW");
                        if (!File.Exists(drwPath)) { skipped++; continue; }
                    }

                    // 打开工程图静默模式
                    int openErrors = 0, openWarnings = 0;
                    var drwDoc = swApp.OpenDoc6(drwPath, (int)swDocumentTypes_e.swDocDRAWING,
                        (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref openErrors, ref openWarnings);

                    if (drwDoc == null) { skipped++; continue; }

                    string outPath = Path.Combine(outDir, baseName + (format == "PDF" ? ".pdf" : ".dwg"));

                    if (format == "PDF")
                    {
                        var pdfData = swApp.GetExportFileData(1); // swExportPDFData
                        int pdfErrors = 0, pdfWarnings = 0;
                        drwDoc.Extension.SaveAs(outPath, 0, 0, pdfData, ref pdfErrors, ref pdfWarnings);
                    }
                    else // DWG
                    {
                        int dwgErrors = 0, dwgWarnings = 0;
                        drwDoc.Extension.SaveAs(outPath, 0, 0, null, ref dwgErrors, ref dwgWarnings);
                    }

                    swApp.CloseDoc(drwDoc.GetTitle());
                    done++;
                }
                catch (Exception ex)
                {
                    errors.Add($"{node.FileName}: {ex.Message}");
                }
            }

            string msg = $"✅ 导出完成: {done} 个成功, {skipped} 个跳过(无工程图)";
            if (errors.Count > 0) msg += $"\n{errors.Count} 个失败";
            StatusText.Text = msg;
            _log.Info($"导出{format}: {msg}");
            if (errors.Count > 0) _log.Warn($"导出{format}失败详情: {string.Join("; ", errors)}");
        }
        catch (Exception ex)
        {
            _log.Error($"导出{format}异常: {ex}");
            StatusText.Text = $"导出失败: {ex.Message}";
        }
    }

    /// <summary>导出汇总表：按分类筛选，合并同名+父子乘积，按图纸编号排序</summary>
    private void ExportSummary(bool selfMade)
    {
        try
        {
            string title = selfMade ? "自制件明细表" : "采购件明细表";
            StatusText.Text = $"正在初始化 {title} 导出...";

            if (_rootNode == null || _pdcntColumns.Count == 0)
            {
                MessageBox.Show("BOM 数据尚未加载完成。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 列映射
            StatusText.Text = "正在分析分类...";
            var clsCol = _pdcntColumns.FirstOrDefault(c => c.FileAttrName.Contains("分类"));
            string clsKey = clsCol?.FileAttr ?? "分类";
            var drawCol = _pdcntColumns.FirstOrDefault(c => c.FileAttrName.Contains("图纸编号") || c.FileAttrName.Contains("图号"));
            string drawKey = drawCol?.FileAttr ?? "Number";
            var descCol = _pdcntColumns.FirstOrDefault(c => c.FileAttrName.Contains("描述") || c.FileAttrName.Contains("名称"));
            string descKey = descCol?.FileAttr ?? "Description";
            var matCol = _pdcntColumns.FirstOrDefault(c => c.FileAttrName.Contains("材料"));
            string matKey = matCol?.FileAttr ?? "Material";
            var remarkCol = _pdcntColumns.FirstOrDefault(c => c.FileAttrName.Contains("备注"));
            string remarkKey = remarkCol?.FileAttr ?? "Remark";

            // 递归汇总
            StatusText.Text = $"正在汇总 {title}...";
            var summary = new Dictionary<string, (double qty, PropNode sample)>(StringComparer.OrdinalIgnoreCase);
            WalkBomForSummary(_rootNode, 1.0, summary, clsKey, selfMade);

            if (summary.Count == 0)
            {
                MessageBox.Show(selfMade ? "没有找到自制件/企标件。" : "没有找到其他分类的采购件。",
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 顶级信息
            _rootNode.DynamicProps.TryGetValue(drawKey, out var rootDrawNo);
            string rootCompany = "";
            foreach (var ck in new[] { "Company", "公司", "CompanyName", "公司名称" })
            {
                var cc = _pdcntColumns.FirstOrDefault(x => x.FileAttrName.Contains(ck));
                if (cc != null && _rootNode.DynamicProps.TryGetValue(cc.FileAttr, out var cv))
                { rootCompany = cv; break; }
            }
            string rootNameNoExt = Path.GetFileNameWithoutExtension(_rootNode.FileName);
            string productName = string.IsNullOrEmpty(rootDrawNo) ? rootNameNoExt : $"{rootNameNoExt}/{rootDrawNo}";
            string fileName = $"{rootNameNoExt}-{title}.xls";

            StatusText.Text = $"已汇总 {summary.Count} 条，选择保存路径...";
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = selfMade ? "导出自制件汇总表" : "导出采购件汇总表",
                Filter = "Excel 文件 (*.xls)|*.xls",
                DefaultExt = ".xls",
                FileName = fileName
            };
            if (dlg.ShowDialog() != true) return;

            // 用 Excel COM 生成 .xls（合并单元格 + 居中）
            StatusText.Text = "正在生成 Excel 文件...";
            try
            {
                WriteExcelFile(dlg.FileName, title, productName, rootCompany, summary, drawKey, descKey, matKey, clsKey, remarkKey);
            }
            catch (Exception ex2)
            {
                _log.Warn($"Excel 生成失败: {ex2.Message}，回退 CSV");
                // 回退 CSV
                using var sw2 = new StreamWriter(Path.ChangeExtension(dlg.FileName, ".csv"), false, System.Text.Encoding.UTF8);
                sw2.Write('﻿');
                sw2.WriteLine(title);
                sw2.WriteLine($"产品名称：{productName}  {rootCompany}");
                sw2.WriteLine();
                sw2.WriteLine("序号\t图纸编号\t描述\t数量\t材料\t分类\t备注");
                int idx2 = 0;
                foreach (var kv in summary.OrderBy(kv =>
                {
                    kv.Value.sample.DynamicProps.TryGetValue(drawKey, out var dn);
                    return dn ?? kv.Key;
                }))
                {
                    idx2++;
                    var (qty, sample) = kv.Value;
                    sample.DynamicProps.TryGetValue(drawKey, out var drawNo);
                    sample.DynamicProps.TryGetValue(descKey, out var desc);
                    sample.DynamicProps.TryGetValue(matKey, out var mat);
                    sample.DynamicProps.TryGetValue(clsKey, out var cls);
                    sample.DynamicProps.TryGetValue(remarkKey, out var remark);
                    sw2.WriteLine($"{idx2}\t{drawNo}\t{desc}\t{qty:0.##}\t{mat}\t{cls}\t{remark}");
                }
                StatusText.Text = $"已回退导出 CSV → {Path.ChangeExtension(dlg.FileName, ".csv")}";
                return;
            }

            StatusText.Text = $"✅ 已导出 {summary.Count} 条记录 → {dlg.FileName}";
        }
        catch (Exception ex)
        {
            _log.Error($"导出汇总表失败: {ex}");
            StatusText.Text = $"导出失败: {ex.Message}";
        }
    }

    private static void WriteExcelFile(string path, string title, string productName,
        string rootCompany, Dictionary<string, (double qty, PropNode sample)> summary,
        string drawKey, string descKey, string matKey, string clsKey, string remarkKey)
    {
        object excelApp = null, workbook = null, worksheet = null;
        try
        {
            var excelType = Type.GetTypeFromProgID("Excel.Application");
            if (excelType == null) throw new Exception("未安装 Excel");
            excelApp = Activator.CreateInstance(excelType);
            excelApp.GetType().InvokeMember("Visible", BindingFlags.SetProperty, null, excelApp, new object[] { false });
            excelApp.GetType().InvokeMember("DisplayAlerts", BindingFlags.SetProperty, null, excelApp, new object[] { false });

            workbook = excelApp.GetType().InvokeMember("Workbooks", BindingFlags.GetProperty, null, excelApp, null);
            workbook = workbook.GetType().InvokeMember("Add", BindingFlags.InvokeMethod, null, workbook, null);

            worksheet = workbook.GetType().InvokeMember("Worksheets", BindingFlags.GetProperty, null, workbook, new object[] { 1 });
            // 标题：合并 A1:G1 加粗居中
            var rngTitle = worksheet.GetType().InvokeMember("Range", BindingFlags.GetProperty, null, worksheet, new object[] { "A1:G1" });
            rngTitle.GetType().InvokeMember("Merge", BindingFlags.InvokeMethod, null, rngTitle, null);
            rngTitle.GetType().InvokeMember("Value", BindingFlags.SetProperty, null, rngTitle, new object[] { title });
            var font = rngTitle.GetType().InvokeMember("Font", BindingFlags.GetProperty, null, rngTitle, null);
            font.GetType().InvokeMember("Bold", BindingFlags.SetProperty, null, font, new object[] { true });
            font.GetType().InvokeMember("Size", BindingFlags.SetProperty, null, font, new object[] { 14 });
            rngTitle.GetType().InvokeMember("HorizontalAlignment", BindingFlags.SetProperty, null, rngTitle, new object[] { 3 });

            // 产品信息：合并 A2:G2
            var rngInfo = worksheet.GetType().InvokeMember("Range", BindingFlags.GetProperty, null, worksheet, new object[] { "A2:G2" });
            rngInfo.GetType().InvokeMember("Merge", BindingFlags.InvokeMethod, null, rngInfo, null);
            rngInfo.GetType().InvokeMember("Value", BindingFlags.SetProperty, null, rngInfo, new object[] { $"产品名称：{productName}  {rootCompany}" });

            // 表头
            string[] headers = { "序号", "图纸编号", "描述", "数量", "材料", "分类", "备注" };
            for (int c = 0; c < 7; c++)
            {
                var cell = worksheet.GetType().InvokeMember("Cells", BindingFlags.GetProperty, null, worksheet, new object[] { 3, c + 1 });
                cell.GetType().InvokeMember("Value", BindingFlags.SetProperty, null, cell, new object[] { headers[c] });
                var hdrFont = cell.GetType().InvokeMember("Font", BindingFlags.GetProperty, null, cell, null);
                hdrFont.GetType().InvokeMember("Bold", BindingFlags.SetProperty, null, hdrFont, new object[] { true });
            }

            // 数据
            int row = 4, idx = 0;
            foreach (var kv in summary.OrderBy(kv =>
            {
                kv.Value.sample.DynamicProps.TryGetValue(drawKey, out var dn);
                return dn ?? kv.Key;
            }))
            {
                idx++;
                var (qty, sample) = kv.Value;
                sample.DynamicProps.TryGetValue(drawKey, out var drawNo);
                sample.DynamicProps.TryGetValue(descKey, out var desc);
                sample.DynamicProps.TryGetValue(matKey, out var mat);
                sample.DynamicProps.TryGetValue(clsKey, out var cls);
                sample.DynamicProps.TryGetValue(remarkKey, out var remark);

                SetCell(worksheet, row, 1, idx);
                SetCell(worksheet, row, 2, drawNo ?? "");
                SetCell(worksheet, row, 3, desc ?? "");
                SetCell(worksheet, row, 4, qty);
                SetCell(worksheet, row, 5, mat ?? "");
                SetCell(worksheet, row, 6, cls ?? "");
                SetCell(worksheet, row, 7, remark ?? "");
                row++;
            }

            // 边框
            var rngData = worksheet.GetType().InvokeMember("Range", BindingFlags.GetProperty, null, worksheet, new object[] { $"A3:G{row - 1}" });
            var borders = rngData.GetType().InvokeMember("Borders", BindingFlags.GetProperty, null, rngData, null);
            borders.GetType().InvokeMember("LineStyle", BindingFlags.SetProperty, null, borders, new object[] { 1 });

            // 列宽
            var cols = worksheet.GetType().InvokeMember("Columns", BindingFlags.GetProperty, null, worksheet, null);
            cols.GetType().InvokeMember("AutoFit", BindingFlags.InvokeMethod, null, cols, null);

            // 保存
            workbook.GetType().InvokeMember("SaveAs", BindingFlags.InvokeMethod, null, workbook, new object[] { path, 56 });
        }
        finally
        {
            if (workbook != null) { workbook.GetType().InvokeMember("Close", BindingFlags.InvokeMethod, null, workbook, new object[] { false }); Marshal.ReleaseComObject(workbook); }
            if (excelApp != null) { excelApp.GetType().InvokeMember("Quit", BindingFlags.InvokeMethod, null, excelApp, null); Marshal.ReleaseComObject(excelApp); }
        }
    }

    private static void SetCell(object worksheet, int row, int col, object value)
    {
        var cell = worksheet.GetType().InvokeMember("Cells", BindingFlags.GetProperty, null, worksheet, new object[] { row, col });
        cell.GetType().InvokeMember("Value", BindingFlags.SetProperty, null, cell, new object[] { value });
    }

    private static void CollectAllClasses(PropNode node, string clsKey, HashSet<string> classes)
    {
        foreach (var child in node.Children)
        {
            if (child.DynamicProps.TryGetValue(clsKey, out var v) && !string.IsNullOrEmpty(v))
                classes.Add(v.Trim());
            if (child.Children.Count > 0)
                CollectAllClasses(child, clsKey, classes);
        }
    }

    private static void WalkBomForSummary(PropNode node, double parentQty,
        Dictionary<string, (double qty, PropNode sample)> summary,
        string clsKey, bool selfMade)
    {
        foreach (var child in node.Children)
        {
            double totalQty = parentQty * child.Quantity;
            child.DynamicProps.TryGetValue(clsKey, out var cls);
            cls = cls?.Trim() ?? "";
            bool isSelfMade = cls == "自制件" || cls == "企标件";
            bool match = selfMade ? isSelfMade : !isSelfMade;

            if (match)
            {
                string key = child.FileName ?? "";
                if (summary.TryGetValue(key, out var existing))
                    summary[key] = (existing.qty + totalQty, existing.sample);
                else
                    summary[key] = (totalQty, child);
            }

            if (child.Children.Count > 0)
                WalkBomForSummary(child, totalQty, summary, clsKey, selfMade);
        }
    }

    /// <summary>后台生成所有节点的缩略图（用 ShellFile.Thumbnail，与 Explorer 一致）</summary>
    private void GenerateThumbnails(PropNode root)
    {
        try
        {
            var allNodes = new List<PropNode>();
            CollectAllNodesSimple(root, allNodes);
            string cacheDir = Path.Combine(Path.GetTempPath(), "AIEasyPLM", "Thumbnails");
            Directory.CreateDirectory(cacheDir);

            foreach (var node in allNodes)
            {
                if (string.IsNullOrEmpty(node.FullPath) || !File.Exists(node.FullPath)) continue;
                string cacheFile = Path.Combine(cacheDir, $"{Path.GetFileNameWithoutExtension(node.FullPath)}.png");
                if (File.Exists(cacheFile)) { Dispatcher.Invoke(() => node.ThumbnailPath = cacheFile); continue; }
                try
                {
                    var shellFile = Microsoft.WindowsAPICodePack.Shell.ShellFile.FromFilePath(node.FullPath);
                    var thumbBmp = shellFile.Thumbnail.Bitmap;
                    if (thumbBmp != null)
                    {
                        thumbBmp.Save(cacheFile, System.Drawing.Imaging.ImageFormat.Png);
                        thumbBmp.Dispose();
                        Dispatcher.Invoke(() => node.ThumbnailPath = cacheFile);
                    }
                    shellFile.Dispose();
                }
                catch { }
            }
        }
        catch { }
    }

    private static void CollectAllNodesSimple(PropNode node, List<PropNode> list)
    {
        list.Add(node);
        foreach (var child in node.Children)
            CollectAllNodesSimple(child, list);
    }

    #endregion

    #region 属性编辑弹窗

    private void OnListItemDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PropList.SelectedItem is not FlatNode flat || string.IsNullOrEmpty(flat.Node.FullPath))
            return;

        ShowPropertyCardDialog(flat.Node);
    }

    /// <summary>属性卡片编辑弹窗（统一调用 PlmSwAddin.BuildPropertyCardDialog）</summary>
    private async void ShowPropertyCardDialog(PropNode node)
    {
        try
        {
            StatusText.Text = $"正在读取 {node.FileName} 的属性...";

            // 直接从 SW 文档读取最新属性（不依赖缓存的 DynamicProps）
            Dictionary<string, string> currentProps;
            try
            {
                currentProps = _swDoc.OpenSilentAndReadProperties(node.FullPath);
            }
            catch
            {
                // 回退：使用 BOM 构建时缓存的值
                currentProps = new Dictionary<string, string>(node.DynamicProps, StringComparer.OrdinalIgnoreCase);
            }
            _log.Info($"属性卡片 [{node.FileName}]: 读取到 {currentProps.Count} 个属性");

            // 预加载字典数据
            var dicColumns = _pdcntColumns.Where(c => !string.IsNullOrEmpty(c.DefaultValue)).ToList();
            var dicCache = new Dictionary<string, List<AdicsItem>>();
            if (dicColumns.Count > 0)
            {
                StatusText.Text = "正在加载字典数据...";
                foreach (var dc in dicColumns)
                {
                    try
                    {
                        var items = await _api.GetAdicsByClassAsync(dc.DefaultValue!);
                        dicCache[dc.DefaultValue!] = items ?? new List<AdicsItem>();
                    }
                    catch { }
                }
            }

            // 统一调用 PlmSwAddin 的共享弹窗构建方法（含从PLM复制属性、删除标准件属性等完整功能）
            var dlg = PropertyCardHelper.BuildDialog(
                node.FileName, node.FullPath, currentProps, _pdcntColumns,
                dicCache, _swDoc, _log, _api);

            try
            {
                var wpfApp = Application.Current;
                if (wpfApp != null)
                    dlg.Owner = wpfApp.Windows.OfType<Window>().FirstOrDefault(w => w != dlg) ?? this;
            }
            catch { }

            StatusText.Text = "就绪";
            dlg.ShowDialog();

            // 刷新：如果属性被修改了，重新读取并更新节点显示
            if (dlg.DialogResult == true && _pdcntColumns.Count > 0)
            {
                try
                {
                    var freshProps = _swDoc.OpenSilentAndReadProperties(node.FullPath);
                    PopulateProps(node, freshProps, _pdcntColumns);
                    // 刷新列表显示
                    PropList.Items.Refresh();
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            _log.Error($"属性卡片异常: {ex}");
            StatusText.Text = $"错误: {ex.Message}";
        }
    }

    #endregion
}

#region 数据类

public class PropNode : INotifyPropertyChanged
{
    public string FileName { get; set; } = "";
    public string FullPath { get; set; } = "";
    /// <summary>文本图标（emoji，DDTP 无图标时的回退）</summary>
    public string Icon { get; set; } = "\U0001F527";
    /// <summary>DDTP 图标（WPF ImageSource）</summary>
    public ImageSource? IconImage { get; set; }
    /// <summary>文件是否已存在于 PLM</summary>
    public bool PlmExists { get; set; }
    /// <summary>检出状态: false=检入, true=检出, null=未知</summary>
    public bool? PlmCheckoutStatus { get; set; }
    /// <summary>文件是否被修改（本地 ≠ PLM 最新版本），null=无法判断</summary>
    public bool? IsModified { get; set; }
    /// <summary>PLM 状态图标文本: "✔"=检入(绿), "✘"=检出(红), ""=不在PLM</summary>
    public string PlmStatusIcon => !PlmExists ? "" :
        PlmCheckoutStatus == true ? "✘" : "✔";
    /// <summary>PLM 状态颜色</summary>
    public Brush PlmStatusColor => !PlmExists ? Brushes.Transparent :
        PlmCheckoutStatus == true
            ? new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26))   // 红色-检出
            : new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A));  // 绿色-检入
    /// <summary>修改状态图标: "⚠"=已修改, ""=未修改/未知</summary>
    public string ModifiedIcon => IsModified == true ? " ⚠" : "";
    /// <summary>修改状态提示</summary>
    public string ModifiedTooltip => IsModified == true ? "本地文件已被修改，与PLM最新版本不一致" : "";
    public bool IsAssembly { get; set; }
    public int Level { get; set; }
    public Thickness LevelMargin => new Thickness(Level * 20, 0, 0, 0);

    private double _quantity = 1;
    public double Quantity
    {
        get => _quantity;
        set { _quantity = value; OnPropertyChanged(); }
    }

    private bool _isChecked;
    public bool IsChecked
    {
        get => _isChecked;
        set { _isChecked = value; OnPropertyChanged(); }
    }

    private string _thumbnailPath = "";
    public string ThumbnailPath
    {
        get => _thumbnailPath;
        set { _thumbnailPath = value; OnPropertyChanged(); }
    }

    public Dictionary<string, string> DynamicProps { get; set; } = new();
    public ObservableCollection<string> ColumnValues { get; set; } = new();
    public ObservableCollection<PropNode> Children { get; set; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>扁平列表节点：包装 PropNode，管理展开状态</summary>
public class FlatNode : INotifyPropertyChanged
{
    public PropNode Node { get; }
    public bool HasChildren => Node.Children.Count > 0;
    public Thickness LevelMargin => Node.LevelMargin;

    private bool _isExpanded;
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded == value) return;
            _isExpanded = value;
            OnPropertyChanged();
            ExpandToggled?.Invoke(this);
        }
    }

    /// <summary>静默展开（不触发列表变更，用于全部展开/折叠后统一重建）</summary>
    public void ExpandSilent() { _isExpanded = true; OnPropertyChanged(nameof(IsExpanded)); }
    public void CollapseSilent() { _isExpanded = false; OnPropertyChanged(nameof(IsExpanded)); }

    public void ToggleExpand() => IsExpanded = !IsExpanded;

    /// <summary>展开/折叠切换事件，由 Window 处理增删子节点</summary>
    public event Action<FlatNode>? ExpandToggled;

    public FlatNode(PropNode node) { Node = node; }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>展开箭头转换</summary>
public class ExpandArrowConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        => (value is bool b && b) ? "▼" : "▶";

    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        => throw new NotImplementedException();
}

/// <summary>缩略图悬停提示转换器：有图显示图，无图显示文件名</summary>
public class ThumbnailTooltipConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        if (values.Length >= 2 && values[0] is string path && !string.IsNullOrEmpty(path) && File.Exists(path))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path);
                bmp.DecodePixelWidth = 256;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                var img = new Image { Source = bmp, MaxWidth = 256, MaxHeight = 200, Stretch = Stretch.Uniform };
                var sp = new StackPanel();
                sp.Children.Add(img);
                if (values[1] is string name) sp.Children.Add(new TextBlock { Text = name, FontSize = 11, Margin = new Thickness(0, 2, 0, 0) });
                return sp;
            }
            catch { }
        }
        return values.Length >= 1 ? values[1]?.ToString() ?? "" : "";
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, System.Globalization.CultureInfo culture)
        => throw new NotImplementedException();
}

#endregion
