using AieasyPlm.SwAddin.Core.Models;
using AieasyPlm.SwAddin.Core.Services;
using Microsoft.Win32;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using IOPath = System.IO.Path;

namespace AieasyPlm.SwAddin.Views;

/// <summary>AI工程图配置窗口（含图纸预览 + 视图拖拽定位）</summary>
public partial class AiDrawingWindow : Window
{
    private readonly SwDrawingService _drawingService;
    private readonly PlmApiService _plmApi;
    private readonly SwDocumentService _swDoc;
    private readonly LogService _log;
    private readonly string _modelPath;
    private readonly string _modelName;
    private readonly bool _isAssembly;

    // 预览画布
    private Rectangle _paperRect;
    private readonly Dictionary<string, Border> _viewItems = new();
    private bool _isDragging;
    private Border _dragTarget;
    private Point _dragOffset;
    private double _previewScale;
    private bool _previewReady;
    private bool _isRefreshing; // 防止无限递归
    private int _lastPaperSizeTag = -1; // 上次图幅 Tag，用于检测切换

    // 视图颜色
    private static readonly Dictionary<string, SolidColorBrush> ViewColors = new()
    {
        ["*Front"] = new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6)),  // 蓝-主视图
        ["*Back"] = new SolidColorBrush(Color.FromRgb(0x63, 0x66, 0xF1)),   // 靛蓝
        ["*Top"] = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)),    // 绿
        ["*Right"] = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),  // 橙
        ["*Left"] = new SolidColorBrush(Color.FromRgb(0x8B, 0x5C, 0xF6)),   // 紫
        ["*Bottom"] = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)), // 红
        ["*Isometric"] = new SolidColorBrush(Color.FromRgb(0x06, 0xB6, 0xD4)),// 青
    };

    public string GeneratedFilePath { get; private set; }
    /// <summary>用户自定义视图位置（预览拖拽结果）</summary>
    public Dictionary<string, (double x, double y)> ViewPlacements { get; private set; } = new();

    public AiDrawingWindow(SwDrawingService drawingService, PlmApiService plmApi,
        SwDocumentService swDoc, LogService log,
        string modelPath, string modelName, bool isAssembly)
    {
        InitializeComponent();

        _drawingService = drawingService;
        _plmApi = plmApi;
        _swDoc = swDoc;
        _log = log;
        _modelPath = modelPath;
        _modelName = modelName;
        _isAssembly = isAssembly;

        // 记录当前图幅 Tag，用于后续检测切换
        _lastPaperSizeTag = int.Parse(((ComboBoxItem)PaperSize.SelectedItem).Tag.ToString()!);

        // 加载上次的视图设置
        LoadSettings();
        _previousMainViewName = GetMainViewName(); // 初始化，避免后续切换时错误交换位置

        var modelDir = IOPath.GetDirectoryName(modelPath);
        if (!string.IsNullOrEmpty(modelDir)) OutputDir.Text = modelDir;

        if (isAssembly)
        {
            // 装配体：强制勾选 BOM 和零件序号（覆盖 LoadSettings 保存的状态）
            InsertBom.IsChecked = true;
            AutoBalloons.IsChecked = true;
        }
        else
        {
            InsertBom.IsChecked = false; InsertBom.IsEnabled = false;
            AutoBalloons.IsChecked = false; AutoBalloons.IsEnabled = false;
        }

        InfoText.Text = $"当前模型: {modelName} ({(isAssembly ? "装配体" : "零件")})";

        // 显示 SW 默认模板路径
        try
        {
            var swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
            var defTpl = swApp.GetDocumentTemplate((int)swDocumentTypes_e.swDocDRAWING, "", 0, 0, 0);
            if (!string.IsNullOrEmpty(defTpl)) TemplatePath.Text = defTpl;
        }
        catch { }

        // 预览刷新
        PaperSize.SelectionChanged += (s, e) =>
        {
            _previewReady = false;
            int newTag = int.Parse(((ComboBoxItem)PaperSize.SelectedItem).Tag.ToString()!);
            if (_lastPaperSizeTag >= 0 && newTag != _lastPaperSizeTag)
            {
                ViewPlacements.Clear();
                // 根据图纸大小自动匹配同名模板
                AutoSelectTemplate(newTag);
            }
            _lastPaperSizeTag = newTag;
            RefreshPreview();
        };
        Orientation.SelectionChanged += (s, e) => { _previewReady = false; RefreshPreview(); };
        // 主视图切换：交换位置 → 自动对齐投影 → 刷新预览
        MainView.SelectionChanged += (s, e) =>
        {
            SwapMainViewPositions();
            AutoAlignProjections(); // 投影重新对齐新主视图
        };
        // 投影视图切换
        RoutedEventHandler projHandler = (s, e) =>
        {
            if (s is CheckBox cb)
            {
                string vn = cb.Tag?.ToString() ?? "";
                if (cb.IsChecked == true && !ViewPlacements.ContainsKey(vn))
                    AutoPositionProjection(vn); // 新增投影：自动对齐主视图
                if (cb.IsChecked == false)
                    ViewPlacements.Remove(vn);   // 取消投影：移除位置
            }
            _previewReady = false; RefreshPreview();
        };
        ViewTop.Tag = "*Top"; ViewTop.Checked += projHandler; ViewTop.Unchecked += projHandler;
        ViewBottom.Tag = "*Bottom"; ViewBottom.Checked += projHandler; ViewBottom.Unchecked += projHandler;
        ViewLeft.Tag = "*Left"; ViewLeft.Checked += projHandler; ViewLeft.Unchecked += projHandler;
        ViewRight.Tag = "*Right"; ViewRight.Checked += projHandler; ViewRight.Unchecked += projHandler;
        RoutedEventHandler isoHandler = (s, e) => { _previewReady = false; RefreshPreview(); };
        ViewIso.Checked += isoHandler; ViewIso.Unchecked += isoHandler;

        // 初次加载和尺寸变化时刷新
        PreviewCanvas.SizeChanged += (s, e) => { if (PreviewCanvas.ActualWidth > 10) { _previewReady = false; RefreshPreview(); } };
        // 关闭时保存设置
        Closed += (s, e) => SaveSettings();

        Loaded += (s, e) =>
        {
            if (PreviewCanvas.ActualWidth < 10)
            {
                PreviewCanvas.Width = PreviewBorder.ActualWidth;
                PreviewCanvas.Height = PreviewBorder.ActualHeight;
            }
            // 设置主视图默认位置（距左上角 100mm）
            int ps = int.Parse(((ComboBoxItem)PaperSize.SelectedItem).Tag.ToString());
            var (pw, ph) = GetPaperSizeInMeters(ps);
            string mainVN = GetMainViewName();
            bool hadMain = ViewPlacements.ContainsKey(mainVN);
            if (!hadMain)
                ViewPlacements[mainVN] = (0.1, ph - 0.1);
            // 仅首次（无保存位置）时自动计算投影位置；有保存位置时保留用户拖拽结果
            if (!hadMain)
                AutoAlignProjections();
            _previewReady = false;
            RefreshPreview();
        };

        KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter && GenerateBtn.IsEnabled)
                OnGenerate(this, null!);
        };
    }

    #region 预览画布

    private string _previousMainViewName = "*Front";

    private void SwapMainViewPositions()
    {
        // 切换主视图方向时，交换新旧主视图的位置
        string newMainVN = GetMainViewName();
        if (newMainVN == _previousMainViewName) return;

        if (ViewPlacements.TryGetValue(_previousMainViewName, out var oldPos) &&
            ViewPlacements.TryGetValue(newMainVN, out var newPos))
        {
            ViewPlacements[_previousMainViewName] = newPos;
            ViewPlacements[newMainVN] = oldPos;
        }
        _previousMainViewName = newMainVN;
    }

    /// <summary>自动对齐：投影视图方块按主视图位置对齐（上下沿Y轴，左右沿X轴）</summary>
    private void AutoAlignProjections()
    {
        string mainVN = GetMainViewName();
        if (!ViewPlacements.TryGetValue(mainVN, out var mainPos))
            return;

        int ps = int.Parse(((ComboBoxItem)PaperSize.SelectedItem).Tag.ToString());
        var (paperW, paperH) = GetPaperSizeInMeters(ps);
        double vw = paperW * 0.12, vh = paperH * 0.12, sp = 0.03;

        // 上下投影：与主视图同X，Y偏移
        if (ViewTop.IsChecked == true)
            ViewPlacements["*Top"] = (mainPos.x, mainPos.y + vh + sp);
        if (ViewBottom.IsChecked == true)
            ViewPlacements["*Bottom"] = (mainPos.x, mainPos.y - vh - sp);

        // 左右投影：与主视图同Y，X偏移
        if (ViewLeft.IsChecked == true)
            ViewPlacements["*Left"] = (mainPos.x - vw - sp, mainPos.y);
        if (ViewRight.IsChecked == true)
            ViewPlacements["*Right"] = (mainPos.x + vw + sp, mainPos.y);

        _previewReady = false;
        RefreshPreview();
    }

    private void UpdateMainViewLabel()
    {
        // 只更新主视图方块文本，不改变位置
        string mainVN = GetMainViewName();
        if (_viewItems.TryGetValue(mainVN, out var border) && border.Child is TextBlock tb)
            tb.Text = ShortViewName(mainVN);
        // 更新之前的主视图标签（如果有旧的主视图方块残留）
        foreach (var kv in _viewItems)
        {
            if (kv.Key != mainVN && kv.Value.Child is TextBlock oldTb
                && (oldTb.Text == "前视" || oldTb.Text == "后视" || oldTb.Text == "上视"
                    || oldTb.Text == "下视" || oldTb.Text == "左视" || oldTb.Text == "右视"))
            {
                // 旧主视图已变成投影视图，需要更新颜色
                kv.Value.Background = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99));
                oldTb.Text = ShortViewName(kv.Key);
            }
        }
    }

    private void AutoPositionProjection(string projVN)
    {
        // 根据投影方向和主视图位置自动计算
        string mainVN = GetMainViewName();
        if (!ViewPlacements.TryGetValue(mainVN, out var mainPos))
        {
            // 主视图还没有自定义位置，用默认位置
            int ps = int.Parse(((ComboBoxItem)PaperSize.SelectedItem).Tag.ToString());
            var (pw, ph) = GetPaperSizeInMeters(ps);
            mainPos = (0.1, ph - 0.1); // 默认主视图位置（距左上角100mm）
        }

        int ps2 = int.Parse(((ComboBoxItem)PaperSize.SelectedItem).Tag.ToString());
        var (paperW, paperH) = GetPaperSizeInMeters(ps2);
        double vw = paperW * 0.12, vh = paperH * 0.12, sp = 0.03;
        double x = mainPos.x, y = mainPos.y;

        switch (projVN)
        {
            case "*Top": y += vh + sp; break;
            case "*Bottom": y -= vh + sp; break;
            case "*Left": x -= vw + sp; break;
            case "*Right": x += vw + sp; break;
        }
        ViewPlacements[projVN] = (x, y);
    }

    private void OnPreviewBorderSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Canvas 不自动拉伸，手动设置尺寸
        if (e.NewSize.Width > 10 && e.NewSize.Height > 10)
        {
            PreviewCanvas.Width = e.NewSize.Width;
            PreviewCanvas.Height = e.NewSize.Height;
            _previewReady = false;
            RefreshPreview();
        }
    }

    private void RefreshPreview()
    {
        // 防重入和死循环
        if (_isRefreshing) return;
        if (_previewReady && PreviewCanvas.Children.Count > 0) return;
        _previewReady = false;
        _isRefreshing = true;

        try
        {
            PreviewCanvas.Children.Clear();
            _viewItems.Clear();

        // 使用画布实际可用尺寸
        double canvasW = PreviewCanvas.ActualWidth;
        double canvasH = PreviewCanvas.ActualHeight;
        if (canvasW < 10 || canvasH < 10)
            return; // 画布尚未布局完成，等 SizeChanged 触发

        int paperSize = int.Parse(((ComboBoxItem)PaperSize.SelectedItem).Tag.ToString()!);
        var (paperW, paperH) = GetPaperSizeInMeters(paperSize);

        // 计算画布缩放（留 8px 边距）
        double margin = 8;
        double availW = canvasW - margin * 2;
        double availH = canvasH - margin * 2;
        _previewScale = Math.Min(availW / paperW, availH / paperH);

        // 居中偏移
        double offsetX = margin + (availW - paperW * _previewScale) / 2;
        double offsetY = margin + (availH - paperH * _previewScale) / 2;

        // 图纸外框
        _paperRect = new Rectangle
        {
            Width = paperW * _previewScale,
            Height = paperH * _previewScale,
            Stroke = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99)),
            StrokeThickness = 2,
            Fill = new SolidColorBrush(Color.FromRgb(0xFA, 0xFA, 0xFA)),
            IsHitTestVisible = false,
        };
        Canvas.SetLeft(_paperRect, offsetX);
        Canvas.SetTop(_paperRect, offsetY);
        PreviewCanvas.Children.Add(_paperRect);

        // 图框虚线（内缩 20mm）
        double frameInset = 0.02 * _previewScale;
        var frameRect = new Rectangle
        {
            Width = paperW * _previewScale - frameInset * 2,
            Height = paperH * _previewScale - frameInset * 2,
            Stroke = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC)),
            StrokeThickness = 0.5,
            StrokeDashArray = new DoubleCollection { 3, 3 },
            IsHitTestVisible = false,
        };
        Canvas.SetLeft(frameRect, offsetX + frameInset);
        Canvas.SetTop(frameRect, offsetY + frameInset);
        PreviewCanvas.Children.Add(frameRect);

        // 收集当前选中的视图
        var views = GetSelectedViews();
        string mainVN = GetMainViewName();
        var defaultPositions = GetDefaultPreviewPositions(views, paperW, paperH);

        // 创建视图方块
        double itemW = 44, itemH = 28;
        foreach (var vn in views)
        {
            bool isMain = vn == mainVN;
            if (!ViewColors.TryGetValue(vn, out SolidColorBrush color))
                color = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99));

            // 使用已保存的拖拽位置，否则用默认位置（都是SW图纸坐标）
            double swX, swY;
            if (ViewPlacements.TryGetValue(vn, out var saved))
                (swX, swY) = (saved.x, saved.y);
            else
                (swX, swY) = defaultPositions[vn];

            // SW图纸坐标 → WPF画布坐标（Y轴反转）
            double cx = offsetX + swX * _previewScale;
            double canvasY = paperH - swY; // Y反转
            double cy = offsetY + canvasY * _previewScale;

            var border = new Border
            {
                Width = itemW, Height = itemH,
                Background = color,
                CornerRadius = new CornerRadius(3),
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Tag = vn,
                Child = new TextBlock
                {
                    Text = isMain ? ShortViewName(vn) + "主图" : ShortViewName(vn),
                    FontSize = isMain ? 10 : 9,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                }
            };

            Canvas.SetLeft(border, cx - itemW / 2);
            Canvas.SetTop(border, cy - itemH / 2);
            PreviewCanvas.Children.Add(border);
            _viewItems[vn] = border;
        }

        if (views.Count > 0) _previewReady = true;
        }
        finally { _isRefreshing = false; }
    }

    private string GetMainViewName() =>
        ((ComboBoxItem)MainView.SelectedItem).Tag?.ToString() ?? "*Front";

    private HashSet<string> GetProjectionSet() =>
        new HashSet<string>(new[] { "*Top", "*Bottom", "*Left", "*Right" }
            .Where(vn => (_viewItems.ContainsKey(vn))).ToArray());

    private void OnCanvasMouseDown(object sender, MouseButtonEventArgs e)
    {
        var pos = e.GetPosition(PreviewCanvas);
        foreach (var kv in _viewItems)
        {
            double left = Canvas.GetLeft(kv.Value);
            double top = Canvas.GetTop(kv.Value);
            if (pos.X >= left && pos.X <= left + kv.Value.Width &&
                pos.Y >= top && pos.Y <= top + kv.Value.Height)
            {
                _isDragging = true;
                _dragTarget = kv.Value;
                _dragOffset = new Point(pos.X - left, pos.Y - top);

                // 记录拖拽开始时各视图的位置（用于计算偏移）
                string dragVN = kv.Value.Tag as string ?? "";
                if (dragVN == GetMainViewName())
                {
                    // 记录投影视图相对主视图的偏移
                    foreach (var kv2 in _viewItems)
                    {
                        if (GetProjectionSet().Contains(kv2.Key))
                            kv2.Value.Tag = new Point(
                                Canvas.GetLeft(kv2.Value) - left,
                                Canvas.GetTop(kv2.Value) - top);
                    }
                }
                _dragTarget.CaptureMouse();
                e.Handled = true;
                return;
            }
        }
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || _dragTarget == null) return;
        var pos = e.GetPosition(PreviewCanvas);

        double oldX = Canvas.GetLeft(_dragTarget);
        double oldY = Canvas.GetTop(_dragTarget);
        double newX = pos.X - _dragOffset.X;
        double newY = pos.Y - _dragOffset.Y;
        double dx = newX - oldX;
        double dy = newY - oldY;

        // 限制在图纸范围内
        double paperLeft = Canvas.GetLeft(_paperRect);
        double paperTop = Canvas.GetTop(_paperRect);
        double paperRight = paperLeft + _paperRect.Width;
        double paperBottom = paperTop + _paperRect.Height;

        // 投影视图拖拽约束：上下锁定X，左右锁定Y
        string dragVN2 = _dragTarget.Tag as string ?? "";
        if (dragVN2 == "*Top" || dragVN2 == "*Bottom")
            newX = oldX; // 锁定X轴
        else if (dragVN2 == "*Left" || dragVN2 == "*Right")
            newY = oldY; // 锁定Y轴

        // 限制在图纸范围内
        newX = Math.Max(paperLeft, Math.Min(newX, paperRight - _dragTarget.Width));
        newY = Math.Max(paperTop, Math.Min(newY, paperBottom - _dragTarget.Height));
        Canvas.SetLeft(_dragTarget, newX);
        Canvas.SetTop(_dragTarget, newY);

        // 如果是主视图，投影视图跟��移动
        string dragVN = _dragTarget.Tag as string ?? "";
        if (dragVN == GetMainViewName())
        {
            foreach (var kv in _viewItems)
            {
                if (GetProjectionSet().Contains(kv.Key) && kv.Value.Tag is Point offset)
                {
                    double px = Math.Max(paperLeft, Math.Min(newX + offset.X,
                        paperRight - kv.Value.Width));
                    double py = Math.Max(paperTop, Math.Min(newY + offset.Y,
                        paperBottom - kv.Value.Height));
                    Canvas.SetLeft(kv.Value, px);
                    Canvas.SetTop(kv.Value, py);
                }
            }
        }
    }

    private void OnCanvasMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging || _dragTarget == null) return;
        _isDragging = false;
        _dragTarget.ReleaseMouseCapture();

        // 保存所有视图位置到 ViewPlacements
        double paperLeft = Canvas.GetLeft(_paperRect);
        double paperTop = Canvas.GetTop(_paperRect);
        SaveAllViewPositions(paperLeft, paperTop);

        _dragTarget = null;
    }

    private void SaveAllViewPositions(double paperLeft, double paperTop)
    {
        int paperSize = int.Parse(((ComboBoxItem)PaperSize.SelectedItem).Tag.ToString());
        var (paperW, paperH) = GetPaperSizeInMeters(paperSize);

        foreach (var kv in _viewItems)
        {
            // WPF canvas → SW 图纸坐标
            double px = (Canvas.GetLeft(kv.Value) + kv.Value.Width / 2 - paperLeft) / _previewScale;
            double canvasY = (Canvas.GetTop(kv.Value) + kv.Value.Height / 2 - paperTop) / _previewScale;
            // Y轴反转: WPF (Y=0顶部) → SW (Y=0底部)
            double py = paperH - canvasY;
            ViewPlacements[kv.Key] = (px, py);
        }
    }

    #endregion

    #region 事件处理

    private void OnAutoAlign(object sender, RoutedEventArgs e)
    {
        AutoAlignProjections();
    }

    /// <summary>根据图纸大小自动匹配同名模板（A0~A4）</summary>
    private void AutoSelectTemplate(int paperSizeTag)
    {
        try
        {
            var swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
            string defTpl = swApp.GetDocumentTemplate((int)swDocumentTypes_e.swDocDRAWING, "", 0, 0, 0) ?? "";
            string tplDir = string.IsNullOrEmpty(defTpl) ? "" : IOPath.GetDirectoryName(defTpl);

            if (string.IsNullOrEmpty(tplDir)) return;

            string sizeName = paperSizeTag switch { 0 => "A0", 1 => "A1", 2 => "A2", 3 => "A3", 4 => "A4", _ => "A3" };
            // 尝试多个命名格式
            string[] candidates = {
                IOPath.Combine(tplDir, $"{sizeName}.drwdot"),
                IOPath.Combine(tplDir, $"图纸{sizeName}.drwdot"),
                IOPath.Combine(tplDir, $"drawing_{sizeName.ToLower()}.drwdot"),
            };

            foreach (var c in candidates)
            {
                if (File.Exists(c))
                {
                    TemplatePath.Text = c;
                    _log?.Info($"自动匹配模板: {c}");
                    return;
                }
            }

            // 未找到 → 提示用户
            InfoText.Text = $"⚠ 未找到 {sizeName} 模板，请手动选择 (模板目录: {tplDir})";
            _log?.Warn($"未找到 {sizeName} 模板: {tplDir}");
        }
        catch { }
    }

    private void OnBrowseTemplate(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "选择工程图模板",
            Filter = "SolidWorks 工程图模板 (*.drwdot)|*.drwdot|所有文件 (*.*)|*.*",
            DefaultExt = ".drwdot"
        };
        if (dlg.ShowDialog() == true) TemplatePath.Text = dlg.FileName;
    }

    private void OnBrowseOutput(object sender, RoutedEventArgs e)
    {
        var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "选择工程图保存目录",
            ShowNewFolderButton = true
        };
        if (!string.IsNullOrEmpty(OutputDir.Text) && Directory.Exists(OutputDir.Text))
            dlg.SelectedPath = OutputDir.Text;
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            OutputDir.Text = dlg.SelectedPath;
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false; Close();
    }

    private async void OnGenerate(object sender, RoutedEventArgs e)
    {
        var outputDir = OutputDir.Text.Trim();
        if (string.IsNullOrEmpty(outputDir)) { ShowError("请选择输出目录"); return; }
        if (!Directory.Exists(outputDir))
        { try { Directory.CreateDirectory(outputDir); } catch (Exception ex) { ShowError($"无法创建输出目录: {ex.Message}"); return; } }

        // 检查同名文件是否存在
        string outputPath = IOPath.Combine(outputDir, $"{_modelName}.SLDDRW");
        if (File.Exists(outputPath))
        {
            var overwriteResult = MessageBox.Show(
                $"工程图文件已存在：\n{outputPath}\n\n是否覆盖？\n[是] 覆盖重新生成\n[否] 打开现存的工程图",
                "文件已存在", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
            if (overwriteResult == MessageBoxResult.Cancel) return;
            if (overwriteResult == MessageBoxResult.No)
            {
                // 打开现有文件，不生成新的
                GeneratedFilePath = outputPath;
                InfoText.Text = $"📂 已打开现有工程图: {_modelName}.SLDDRW";
                DialogResult = true; Close();
                return;
            }
            // Yes = 覆盖，继续生成
        }

        GenerateBtn.IsEnabled = false; CancelBtn.IsEnabled = false;
        ProgressPanel.Visibility = Visibility.Visible; ErrorText.Text = "";

        try
        {
            var options = new DrawingOptions
            {
                PaperSize = int.Parse(((ComboBoxItem)PaperSize.SelectedItem).Tag.ToString()!),
                Orientation = int.Parse(((ComboBoxItem)Orientation.SelectedItem).Tag.ToString()!),
                Scale = int.Parse(((ComboBoxItem)Scale.SelectedItem).Tag.ToString()!),
                TemplatePath = TemplatePath.Text.StartsWith("(") ? "" : TemplatePath.Text,
                OutputDir = outputDir,
                Views = GetSelectedViews(),
                ViewPlacements = new Dictionary<string, (double, double)>(ViewPlacements),
                ImportAnnotations = ImportAnnotations.IsChecked == true,
                InsertCenterMarks = CenterMarks.IsChecked == true,
                InsertBomTable = InsertBom.IsChecked == true && _isAssembly,
                AutoBalloon = AutoBalloons.IsChecked == true && _isAssembly,
                IsAssembly = _isAssembly,
                BomCornerMargin = 0.003
            };

            if (options.Views.Count == 0) { ShowError("请至少选择一个视图"); GenerateBtn.IsEnabled = true; CancelBtn.IsEnabled = true; ProgressPanel.Visibility = Visibility.Collapsed; return; }

            var progress = new Progress<(string step, int percent)>(p =>
            { Dispatcher.Invoke(() => { ProgressText.Text = p.step; ProgressBar.Value = p.percent; }); });

            _log.Info($"AI工程图: 开始生成, 选项={options}");
            var result = await Task.Run(() => _drawingService.GenerateDrawing(options, progress));

            if (result == null) { ShowError("工程图生成失败，请查看日志了解详情。"); GenerateBtn.IsEnabled = true; CancelBtn.IsEnabled = true; return; }

            GeneratedFilePath = result;
            ProgressText.Text = "工程图已生成"; ProgressBar.Value = 100;
            _log.Info($"AI工程图: 已保存到 {result}");

            InfoText.Text = $"✅ 工程图已保存: {IOPath.GetFileName(result)}";
            await Task.Delay(500);
            DialogResult = true; Close();
        }
        catch (Exception ex) { _log.Error($"AI工程图异常: {ex}"); ShowError($"生成失败: {ex.Message}"); GenerateBtn.IsEnabled = true; CancelBtn.IsEnabled = true; }
    }

    #endregion

    #region 辅助方法

    private List<string> GetSelectedViews()
    {
        var views = new List<string>();
        // 主视图
        var mainViewTag = ((ComboBoxItem)MainView.SelectedItem).Tag?.ToString() ?? "*Front";
        views.Add(mainViewTag);
        // 投影视图（排除与主视图同方向的）
        if (ViewTop.IsChecked == true && mainViewTag != "*Top") views.Add("*Top");
        if (ViewBottom.IsChecked == true && mainViewTag != "*Bottom") views.Add("*Bottom");
        if (ViewLeft.IsChecked == true && mainViewTag != "*Left") views.Add("*Left");
        if (ViewRight.IsChecked == true && mainViewTag != "*Right") views.Add("*Right");
        // 轴测图
        if (ViewIso.IsChecked == true) views.Add("*Isometric");
        return views;
    }

    /// <summary>默认预览位置（SW图纸坐标，米，原点在左下角）</summary>
    private Dictionary<string, (double x, double y)> GetDefaultPreviewPositions(
        List<string> views, double paperW, double paperH)
    {
        double margin = 0.025;
        double availW = paperW - margin * 2;
        double availH = paperH - margin * 2 - 0.04;
        double vw = availW * 0.3, vh = availH * 0.28;
        double sp = 0.025;
        // 中心点（SW坐标系，左下角为原点）
        // 主视图默认位置：距左上角 100mm = 0.1m（SW坐标系：X从左边，Y从下边）
        double cx = 0.1;
        double cy = paperH - 0.1;
        string mainVN = GetMainViewName();

        var positions = new Dictionary<string, (double x, double y)>();
        foreach (var vn in views)
        {
            double x, y;
            if (vn == mainVN)
            { x = cx; y = cy; }
            else
            {
                (x, y) = vn switch
                {
                    "*Top" => (cx, cy + vh + sp),         // 上方
                    "*Bottom" => (cx, cy - vh - sp),       // 下方
                    "*Left" => (cx - vw - sp, cy),         // 左方
                    "*Right" => (cx + vw + sp, cy),        // 右方
                    "*Front" => (cx, cy),                   // 同中心
                    "*Back" => (cx, cy),
                    "*Isometric" => (margin + availW - vw * 0.4, margin + vh * 1.1),
                    _ => (margin, margin)
                };
            }
            positions[vn] = (x, y);
        }
        return positions;
    }

    private static string ShortViewName(string vn) => vn switch
    {
        "*Front" => "前视", "*Back" => "后视", "*Top" => "上视",
        "*Right" => "右视", "*Left" => "左视", "*Bottom" => "下视",
        "*Isometric" => "轴测", _ => vn.TrimStart('*')
    };

    private static (double w, double h) GetPaperSizeInMeters(int ps) => ps switch
    {
        0 => (1.189, 0.841), 1 => (0.841, 0.594), 2 => (0.594, 0.420),
        3 => (0.420, 0.297), 4 => (0.297, 0.210), _ => (0.420, 0.297)
    };

    private async Task UploadDrawingToPlm(string filePath)
    {
        try
        {
            ProgressText.Text = "正在上传工程图到 PLM 系统..."; ProgressBar.Value = 100;
            var fileName = IOPath.GetFileName(filePath);
            var fileInfo = new FileInfo(filePath);
            var uploadUrls = await _plmApi.GetUploadUrlsAsync(new List<string> { fileName });
            if (uploadUrls == null || uploadUrls.Count == 0) { InfoText.Text += "\n⚠ PLM上传失败"; return; }
            var urlEntry = uploadUrls[0];
            if (!await _plmApi.UploadToMinioAsync(urlEntry.UploadUrl, filePath, "application/octet-stream"))
            { InfoText.Text += "\n⚠ MinIO上传失败"; return; }

            var dto = new AssemblySubmitDto
            {
                AssemblyName = _modelName, AssemblyCode = IOPath.GetFileNameWithoutExtension(_modelName),
                Parts = new List<PartSubmitItem>(),
                Files = new List<FileSubmitItem> { new FileSubmitItem { ObjectCode = IOPath.GetFileNameWithoutExtension(fileName), FileName = fileName, FileSize = fileInfo.Length, MinioObjectName = urlEntry.ObjectName, MinioBucket = urlEntry.Bucket } },
                BomTree = new List<BomSubmitItem> { new BomSubmitItem { ParentCode = null, ObjectCode = IOPath.GetFileNameWithoutExtension(fileName), ObjectClass = "PDDFL", Quantity = 1, Level = 0, RelativePath = filePath } },
                Properties = new List<PropertyMappingItem> { new PropertyMappingItem { ObjectCode = IOPath.GetFileNameWithoutExtension(fileName), TargetTable = "PDDFL", Field = "C1", Value = $"工程图-{_modelName}" } }
            };
            if (_isAssembly) dto.Parts.Add(new PartSubmitItem { Name = _modelName, Code = IOPath.GetFileNameWithoutExtension(_modelName), Type = "ASSEMBLY", Version = "A1.0", Level = 0 });
            var submitResult = await _plmApi.SubmitAssemblyAsync(dto);
            InfoText.Text += submitResult?.Success == true ? "\n✅ 已上传 PLM，可下发车间生产" : $"\n⚠ PLM提交: {submitResult?.Message}";
        }
        catch (Exception ex) { InfoText.Text += $"\n⚠ PLM异常: {ex.Message}"; }
    }

    private void ShowError(string msg) { ErrorText.Text = msg; ErrorText.Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26)); }

    #endregion

    #region 设置持久化

    private static readonly string SettingsFile = IOPath.Combine(
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
        "AIEasyPLM", "SwAddin", "drawing-settings.json");

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return;
            var json = File.ReadAllText(SettingsFile);
            var s = Newtonsoft.Json.JsonConvert.DeserializeObject<DrawingSettings>(json);
            if (s == null) return;

            // 恢复复选框（在 PaperSize 之前，保证后面的 Clear 能正确触发）
            ViewTop.IsChecked = s.ShowTop;
            ViewBottom.IsChecked = s.ShowBottom;
            ViewLeft.IsChecked = s.ShowLeft;
            ViewRight.IsChecked = s.ShowRight;
            ViewIso.IsChecked = s.ShowIso;
            ImportAnnotations.IsChecked = s.ImportAnnotations;
            CenterMarks.IsChecked = s.CenterMarks;
            InsertBom.IsChecked = s.InsertBom;
            AutoBalloons.IsChecked = s.AutoBalloons;

            // 恢复视图位置（在 PaperSize 之前，否则 SelectionChanged 会清掉）
            if (s.ViewPlacements != null)
            {
                ViewPlacements.Clear();
                foreach (var kv in s.ViewPlacements)
                    ViewPlacements[kv.Key] = (kv.Value.X, kv.Value.Y);
            }

            // 恢复图纸设置（PaperSize 放最后，SelectionChanged 中根据 _lastPaperSizeTag 判断是否清除位置）
            if (s.PaperSize >= 0 && s.PaperSize < PaperSize.Items.Count)
                PaperSize.SelectedIndex = s.PaperSize;
            if (s.Orientation >= 0 && s.Orientation < Orientation.Items.Count)
                Orientation.SelectedIndex = s.Orientation;
            if (s.Scale >= 0 && s.Scale < Scale.Items.Count)
                Scale.SelectedIndex = s.Scale;
            if (s.MainViewIdx >= 0 && s.MainViewIdx < MainView.Items.Count)
                MainView.SelectedIndex = s.MainViewIdx;
            if (!string.IsNullOrEmpty(s.TemplatePath))
                TemplatePath.Text = s.TemplatePath;
            if (!string.IsNullOrEmpty(s.OutputDir))
                OutputDir.Text = s.OutputDir;

            _log?.Info("已加载上次视图设置");
        }
        catch (Exception ex) { _log?.Warn($"加载设置失败: {ex.Message}"); }
    }

    private void SaveSettings()
    {
        try
        {
            var dir = IOPath.GetDirectoryName(SettingsFile);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var s = new DrawingSettings
            {
                PaperSize = PaperSize.SelectedIndex,
                Orientation = Orientation.SelectedIndex,
                Scale = Scale.SelectedIndex,
                MainViewIdx = MainView.SelectedIndex,
                TemplatePath = TemplatePath.Text,
                OutputDir = OutputDir.Text,
                ShowTop = ViewTop.IsChecked == true,
                ShowBottom = ViewBottom.IsChecked == true,
                ShowLeft = ViewLeft.IsChecked == true,
                ShowRight = ViewRight.IsChecked == true,
                ShowIso = ViewIso.IsChecked == true,
                ImportAnnotations = ImportAnnotations.IsChecked == true,
                CenterMarks = CenterMarks.IsChecked == true,
                InsertBom = InsertBom.IsChecked == true,
                AutoBalloons = AutoBalloons.IsChecked == true,
                ViewPlacements = ViewPlacements.ToDictionary(
                    kv => kv.Key, kv => new PlacePos { X = kv.Value.x, Y = kv.Value.y })
            };

            var json = Newtonsoft.Json.JsonConvert.SerializeObject(s, Newtonsoft.Json.Formatting.Indented);
            File.WriteAllText(SettingsFile, json);
            _log?.Info("视图设置已保存");
        }
        catch (Exception ex) { _log?.Warn($"保存设置失败: {ex.Message}"); }
    }

    #endregion
}

[Serializable]
public class DrawingSettings
{
    public int PaperSize { get; set; } = -1;
    public int Orientation { get; set; } = -1;
    public int Scale { get; set; } = -1;
    public int MainViewIdx { get; set; } = -1;
    public string TemplatePath { get; set; }
    public string OutputDir { get; set; }
    public bool ShowTop { get; set; }
    public bool ShowBottom { get; set; } = true;
    public bool ShowLeft { get; set; }
    public bool ShowRight { get; set; } = true;
    public bool ShowIso { get; set; } = true;
    public bool ImportAnnotations { get; set; } = true;
    public bool CenterMarks { get; set; } = true;
    public bool InsertBom { get; set; } = true;
    public bool AutoBalloons { get; set; } = true;
    public Dictionary<string, PlacePos> ViewPlacements { get; set; } = new();
}

public class PlacePos { public double X { get; set; } public double Y { get; set; } }

#region DrawingOptions

public class DrawingOptions
{
    public int PaperSize { get; set; } = 3;
    public int Orientation { get; set; } = 0;
    public int Scale { get; set; } = -1;
    public string TemplatePath { get; set; } = "";
    public string OutputDir { get; set; } = "";
    public List<string> Views { get; set; } = new();
    /// <summary>用户自定义视图位置（图纸坐标，米）。优先于自动布局</summary>
    public Dictionary<string, (double x, double y)> ViewPlacements { get; set; } = new();
    public bool ImportAnnotations { get; set; } = true;
    public bool InsertCenterMarks { get; set; } = true;
    public bool InsertBomTable { get; set; } = true;
    public bool AutoBalloon { get; set; } = true;
    public bool IsAssembly { get; set; }
    /// <summary>BOM 表距图纸右下角边距（米），默认 3mm</summary>
    public double BomCornerMargin { get; set; } = 0.003;
}

#endregion
