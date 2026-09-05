using AieasyPlm.SwAddin.Core.Services;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace AieasyPlm.SwAddin.Views;

/// <summary>
/// 工程图工具窗口：标注文字编辑、公差编辑、粗糙度符号、技术要求库
/// 功能参照 SwVBAddinPDM/frmDrawing.vb；技术要求数据来源 ADICS 表 DicClass LIKE '技术要求-%'
/// </summary>
public partial class DrawingToolWindow : Window
{
    private SldWorks _swApp;
    private readonly PlmApiService _api;

    /// <summary>单例跟踪：同一时间只允许一个窗口存在</summary>
    private static DrawingToolWindow _openInstance;

    /// <summary>如果已有窗口打开则激活并返回 true</summary>
    public static bool ActivateExisting()
    {
        if (_openInstance != null)
        {
            if (_openInstance.WindowState == WindowState.Minimized)
                _openInstance.WindowState = WindowState.Normal;
            _openInstance.Activate();
            _openInstance.Focus();
            return true;
        }
        return false;
    }

    public DrawingToolWindow(PlmApiService api = null)
    {
        InitializeComponent();
        _api = api;

        try { _swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application"); }
        catch { _swApp = null; }

        Closed += (_, _) => _openInstance = null;
        _openInstance = this;

        rbSymmetric.Checked += (_, _) => ToggleTolerancePanel();
        rbBilateral.Checked += (_, _) => ToggleTolerancePanel();
        rbStandard.Checked += (_, _) => ToggleTolerancePanel();
        rbFits.Checked += (_, _) => ToggleTolerancePanel();

        cobSurface.ItemsSource = new[] { "0.8", "1.6", "3.2", "6.3", "12.5", "25", "50" };
        cobSurface.SelectedIndex = 2;

        cobSurfaceNotes.ItemsSource = new[] { "其余", "全部", "未标注", "周边" };
        cobSurfaceNotes.SelectedIndex = 0;

        cobHoleGrade.ItemsSource = BuildHoleGradeList();
        cobShaftGrade.ItemsSource = BuildShaftGradeList();

        var fitList = new[] {
            "H6/h5","H7/h6","H8/h7","H8/h8","H9/h9","H11/h11",
            "H7/f7","H8/f7","H7/g6","H7/k6","H7/n6","H7/p6","H7/s6","H7/u6",
            "F8/h6","G7/h6","K7/h6","N7/h6","P7/h6","R7/h6","S7/h6"
        };
        cobHole.ItemsSource = fitList;
        cobAxle.ItemsSource = fitList;

        Loaded += async (_, _) => await LoadTechNotesAsync();

        // TreeView 选中事件在代码中绑定（比 XAML 事件更可靠）
        tvTechNotes.SelectedItemChanged += OnTechTreeSelected;
    }

    #region 标准公差列表

    private static string[] BuildHoleGradeList()
    {
        var holes = new[] { "A","B","C","D","E","F","G","H","JS","J","K","M","N","P","R","S","T","U","V","X","Y","Z" };
        var grades = new[] { "5", "6", "7", "8", "9", "10", "11" };
        var list = new List<string>();
        foreach (var grade in grades)
        {
            var ig = int.Parse(grade);
            foreach (var hole in holes)
            {
                bool v = true;
                if (hole == "A" || hole == "B" || hole == "C") v = ig >= 9;
                else if (hole == "D") v = ig >= 8;
                else if (hole == "E" || hole == "F") v = ig >= 6 && ig <= 9;
                else if (hole == "G") v = ig >= 5 && ig <= 7;
                else if (hole == "H") v = ig >= 5 && ig <= 12;
                else if (hole == "JS" || hole == "J") v = ig >= 5 && ig <= 9;
                else if (hole == "K" || hole == "M" || hole == "N") v = ig >= 5 && ig <= 9;
                else v = ig >= 5 && ig <= 8;
                if (v) list.Add($"{hole}{grade}");
            }
        }
        list.Sort((a, b) => string.Compare(a, b, StringComparison.Ordinal));
        return list.ToArray();
    }

    private static string[] BuildShaftGradeList()
    {
        var shafts = new[] { "a","b","c","d","e","f","g","h","js","j","k","m","n","p","r","s","t","u","v","x","y","z" };
        var grades = new[] { "5", "6", "7", "8", "9", "10", "11" };
        var list = new List<string>();
        foreach (var grade in grades)
        {
            var ig = int.Parse(grade);
            foreach (var s in shafts)
            {
                bool v = true;
                if (s == "a" || s == "b" || s == "c") v = ig >= 9;
                else if (s == "d") v = ig >= 8;
                else if (s == "e" || s == "f") v = ig >= 6 && ig <= 9;
                else if (s == "g") v = ig >= 5 && ig <= 7;
                else if (s == "h") v = ig >= 5 && ig <= 12;
                else if (s == "js" || s == "j") v = ig >= 5 && ig <= 9;
                else if (s == "k" || s == "m" || s == "n") v = ig >= 5 && ig <= 9;
                else v = ig >= 5 && ig <= 8;
                if (v) list.Add($"{s}{grade}");
            }
        }
        list.Sort((a, b) => string.Compare(a, b, StringComparison.Ordinal));
        return list.ToArray();
    }

    #endregion

    #region 标注文字

    private void OnEditDimensionText(object sender, RoutedEventArgs e)
    {
        try
        {
            var swModel = GetActiveDoc();
            if (swModel == null) { MessageBox.Show("请先打开 SolidWorks 工程图文档。","提示"); return; }
            bool status = swModel.Extension.EditDimensionProperties(
                (int)swTolType_e.swTolNONE, 0, 0, "", "", true, 9,
                (int)swDimensionArrowsSide_e.swDimArrowsInside, false,
                (int)swArrowStyle_e.swCLOSED_ARROWHEAD, (int)swArrowStyle_e.swCLOSED_ARROWHEAD,
                txtDimPrefix.Text ?? "", txtDimSuffix.Text ?? "",
                true, "", "", "", true, (int)swInConfigurationOpts_e.swThisConfiguration, "");
            txtStatus.Text = status ? "✅ 标注文字已应用" : "❌ 应用失败，请确认已选择标注";
        }
        catch (Exception ex) { txtStatus.Text = $"错误: {ex.Message}"; }
    }

    #endregion

    #region 公差

    private void ToggleTolerancePanel()
    {
        pnlSymmetric.Visibility = rbSymmetric.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        pnlBilateral.Visibility = rbBilateral.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        pnlStandard.Visibility = rbStandard.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        pnlFits.Visibility = rbFits.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnEditDimensionTolerance(object sender, RoutedEventArgs e)
    {
        try
        {
            var swModel = GetActiveDoc();
            if (swModel == null) { MessageBox.Show("请先打开 SolidWorks 工程图文档。","提示"); return; }
            bool status = false;

            if (rbSymmetric.IsChecked == true)
            {
                double.TryParse(txtSymValue.Text, out double val);
                status = swModel.EditDimensionProperties2(4, val / 1000.0, 0, "", "", true, 9, 2, true, 12, 12,
                    "<MOD-DIAM>", "", true, "", "", true);
            }
            else if (rbBilateral.IsChecked == true)
            {
                if (!double.TryParse(txtMax.Text, out double max)) max = 0.05;
                if (!double.TryParse(txtMin.Text, out double min)) min = 0.05;
                // swTolBILATERAL(2)：上偏差正值，下偏差正值（SW 自动加负号显示）
                status = swModel.EditDimensionProperties2(2, Math.Abs(max) / 1000.0, Math.Abs(min) / 1000.0,
                    "", "", true, 9, 2, true, 1, 1,
                    "<MOD-DIAM>", "", true, "", "", true);
            }
            else if (rbStandard.IsChecked == true)
            {
                var holeFit = cobHoleGrade.SelectedItem as string ?? "";
                var shaftFit = cobShaftGrade.SelectedItem as string ?? "";
                // 标准公差：如果用户选择用孔还是轴，只传一侧，另一侧空字符串
                // 单侧才能触发 SW 自动查表显示公差带代号+具体数值（如 F7(+0.025/+0.003)）
                // 双侧都填会变成配合（如 F7/h6），不显示单侧数值
                status = swModel.EditDimensionProperties2(8, 0, 0, holeFit, "", true, 9, 2, true, 1, 1,
                    "<MOD-DIAM>", "", true, "", "", true);
            }
            else if (rbFits.IsChecked == true)
            {
                var parts = cobHole.Text.Split('/');
                var holeFit = parts.Length > 0 ? parts[0].Trim() : "";
                var shaftFit = parts.Length > 1 ? parts[1].Trim() : "";
                status = swModel.EditDimensionProperties2(8, 0, 0, holeFit, shaftFit, true, 9, 2, true, 1, 1,
                    "<MOD-DIAM>", "", true, "", "", true);
            }

            txtStatus.Text = status ? "✅ 公差已应用" : "❌ 应用失败，请确认已选择标注";
        }
        catch (Exception ex) { txtStatus.Text = $"错误: {ex.Message}"; }
    }

    #endregion

    #region 粗糙度

    private void OnInsertSurfaceFinish(object sender, RoutedEventArgs e)
    {
        try
        {
            var swModel = GetActiveDoc();
            if (swModel == null) { MessageBox.Show("请先打开 SolidWorks 工程图文档。","提示"); return; }
            var sv = cobSurface.Text;

            var selMgr = (SelectionMgr)swModel.SelectionManager;
            int selCount = selMgr.GetSelectedObjectCount();

            if (selCount > 0)
            {
                // 收集选中的边（GetSelectedObjectType = 1 表示边），参照 VB6 已验证实现
                var edges = new List<SolidWorks.Interop.sldworks.Edge>();
                for (int i = 1; i <= selCount; i++)
                {
                    try
                    {
                        if (selMgr.GetSelectedObjectType(i) == 1)
                        {
                            var edge = selMgr.GetSelectedObject6(i, 0) as SolidWorks.Interop.sldworks.Edge;
                            if (edge != null)
                            {
                                edge.SetId(edges.Count + 1);
                                edges.Add(edge);
                            }
                        }
                    }
                    catch { }
                }

                if (edges.Count == 0)
                {
                    txtStatus.Text = "请先选择要插入粗糙度的边线";
                    return;
                }

                var selData = selMgr.CreateSelectData();
                int done = 0;
                foreach (var edge in edges)
                {
                    try
                    {
                        // Select4 定义在 IEntity 上，需先转换到实体接口（VB6 中为 swEntity As Entity）
                        ((SolidWorks.Interop.sldworks.IEntity)edge).Select4(false, selData);
                        if (InsertSurfaceFinish(swModel, sv) != null) done++;
                    }
                    catch { }
                }

                swModel.ClearSelection2(true);
                txtStatus.Text = $"✅ 粗糙度符号已插入 {done}/{edges.Count} 个选中对象";
            }
            else
            {
                // 无边线预选 → 交互模式，点击放置
                InsertSurfaceFinish(swModel, sv);
                txtStatus.Text = "✅ 粗糙度符号已插入，在图纸中单击放置";
            }
        }
        catch (Exception ex) { txtStatus.Text = $"错误: {ex.Message}"; }
    }

    /// <summary>按当前粗糙度类型插入符号（参数与 VB6 已验证实现一致）</summary>
    private SFSymbol InsertSurfaceFinish(ModelDoc2 swModel, string sv)
    {
        if (rbCut.IsChecked == true)
            return swModel.Extension.InsertSurfaceFinishSymbol3((int)swSFSymType_e.swSFMachining_Req, 0, 0, 0, 0.01,
                (int)swSFLaySym_e.swSFNone, (int)swArrowStyle_e.swDOT_ARROWHEAD, "", "", "", "", "", sv, "");
        else if (rbNoCut.IsChecked == true)
            return swModel.Extension.InsertSurfaceFinishSymbol3((int)swSFSymType_e.swSFBasic, 0, 0, 0, 0.01,
                (int)swSFLaySym_e.swSFNone, (int)swArrowStyle_e.swDOT_ARROWHEAD, "", "", "", "", "", sv, "");
        else
            return swModel.Extension.InsertSurfaceFinishSymbol3((int)swSFSymType_e.swSFDont_Machine, 0, 0, 0, 0.01,
                (int)swSFLaySym_e.swSFNone, (int)swArrowStyle_e.swDOT_ARROWHEAD, "", "", "", "", "", "", "");
    }

    private void OnInsertSurfaceNote(object sender, RoutedEventArgs e)
    {
        try
        {
            var swModel = GetActiveDoc();
            if (swModel == null) { MessageBox.Show("请先打开 SolidWorks 工程图文档。","提示"); return; }

            var note = cobSurfaceNotes.Text;
            var sv = cobSurface.Text;
            SFSymbol sfsl = null;

            if (rbCut.IsChecked == true)
                sfsl = swModel.Extension.InsertSurfaceFinishSymbol3((int)swSFSymType_e.swSFMachining_Req,
                    0, 0, 0, 0.005, (int)swSFLaySym_e.swSFNone,
                    (int)swArrowStyle_e.swDOT_ARROWHEAD, note, "", "", "", "", sv, "");
            else if (rbNoCut.IsChecked == true)
                sfsl = swModel.Extension.InsertSurfaceFinishSymbol3((int)swSFSymType_e.swSFBasic,
                    0, 0, 0, 0.005, (int)swSFLaySym_e.swSFNone,
                    (int)swArrowStyle_e.swDOT_ARROWHEAD, note, "", "", "", "", sv, "");
            else
                sfsl = swModel.Extension.InsertSurfaceFinishSymbol3((int)swSFSymType_e.swSFDont_Machine,
                    0, 0, 0, 0.005, (int)swSFLaySym_e.swSFNone,
                    (int)swArrowStyle_e.swDOT_ARROWHEAD, note, "", "", "", "", "", "");

            txtStatus.Text = sfsl != null ? "✅ 粗糙度备注符号已插入，在图纸中单击放置" : "❌ 放置失败";
        }
        catch (Exception ex) { txtStatus.Text = $"错误: {ex.Message}"; }
    }

    #endregion

    #region 标注轮廓

    private void OnDimensionOutline(object sender, RoutedEventArgs e)
    {
        try
        {
            var swModel = GetActiveDoc();
            if (swModel == null) { MessageBox.Show("请先打开 SolidWorks 工程图文档。","提示"); return; }

            var swDraw = (DrawingDoc)swModel;

            // 动态获取视图名称
            View view = null;
            try
            {
                var selMgr = (SelectionMgr)swModel.SelectionManager;
                int count = selMgr.GetSelectedObjectCount2(-1);
                for (int i = 1; i <= count; i++)
                {
                    var obj = selMgr.GetSelectedObject6(i, -1);
                    if (obj is View v) { view = v; break; }
                }
            }
            catch { }
            if (view == null)
            {
                try { view = swDraw.GetFirstView() as View; }
                catch { }
            }
            if (view == null)
            {
                MessageBox.Show("未找到工程视图。", "提示");
                return;
            }
            string viewName = view.Name;

            // === 宏代码（已验证可跑通，保留参考）===
            // swModel.ClearSelection2(true);
            // swDraw.ActivateView(viewName);
            // swModel.Extension.SelectByRay(8.63846205637808E-02, 0.178301817472108, -4499.45, 0, 0, -1, 1.51084723262988E-04, 1, false, 0, 0);
            // swModel.Extension.SelectByRay(0.185776262486744, 0.178526326295661, -4499.45, 0, 0, -1, 6.78206789353949E-05, 1, true, 0, 0);
            // swModel.AddDimension2(0.136063840282925, 0.220164407195566, 0);
            // swModel.ClearSelection2(true);
            // swDraw.ActivateView(viewName);
            // swModel.Extension.SelectByRay(0.136914157445084, 0.198181754651276, -4499.45, 0, 0, -1, 1.00798749101873E-04, 1, false, 0, 0);
            // swModel.Extension.SelectByRay(0.185408389778212, 0.176181456518552, -4499.45, 0, 0, -1, 9.27059466323174E-05, 1, true, 0, 0);
            // swModel.AddDimension2(0.207763840282925, 0.187164407195566, 0);

            // 先激活视图，再获取轮廓（坐标可能依赖激活状态）
            swDraw.ActivateView(viewName);
            double[] outline = (double[])view.GetOutline();
            double inset = 0.006;
            double x1 = outline[0] + inset, y1 = outline[1] + inset;
            double x2 = outline[2] - inset, y2 = outline[3] - inset;
            double midX = (x1 + x2) / 2.0;
            double midY = (y1 + y2) / 2.0;
            double margin = 0.01;
            double tol = 1.51084723262988E-04;

            // === 水平标注 ===
            swModel.ClearSelection2(true);
            swModel.Extension.SelectByRay(x1, midY, -4499.45, 0, 0, -1, tol, 1, false, 0, 0);
            swModel.Extension.SelectByRay(x2, midY, -4499.45, 0, 0, -1, tol, 1, true, 0, 0);
            swModel.AddDimension2(midX, y2 + margin, 0);

            swModel.ClearSelection2(true);

            // === 竖直标注 ===
            swModel.Extension.SelectByRay(midX, y2, -4499.45, 0, 0, -1, tol, 1, false, 0, 0);
            swModel.Extension.SelectByRay(midX, y1, -4499.45, 0, 0, -1, tol, 1, true, 0, 0);
            swModel.AddDimension2(x2 + margin, midY, 0);

            swModel.ClearSelection2(true);
            swModel.ForceRebuild3(false);
            txtStatus.Text = "✅ 视图轮廓尺寸已标注";
        }
        catch (Exception ex) { txtStatus.Text = $"标注轮廓失败: {ex.Message}"; }
    }

    private void OnAutoDimension(object sender, RoutedEventArgs e)
    {
        try
        {
            var swModel = GetActiveDoc();
            if (swModel == null) { MessageBox.Show("请先打开 SolidWorks 工程图文档。","提示"); return; }

            var swDraw = (DrawingDoc)swModel;

            // 获取视图
            View view = null;
            try
            {
                var selMgr = (SelectionMgr)swModel.SelectionManager;
                int count = selMgr.GetSelectedObjectCount2(-1);
                for (int i = 1; i <= count; i++)
                {
                    var obj = selMgr.GetSelectedObject6(i, -1);
                    if (obj is View v) { view = v; break; }
                }
            }
            catch { }
            if (view == null)
            {
                try { view = swDraw.GetFirstView() as View; }
                catch { }
            }
            if (view == null)
            {
                MessageBox.Show("未找到工程视图。", "提示");
                return;
            }

            // 选中视图后调用 InsertModelAnnotations3
            // Option=0 (整个模型), Type=32768 (模型尺寸), AutoArrange
            swModel.ClearSelection2(true);
            swDraw.ActivateView(view.Name);
            swDraw.InsertModelAnnotations3(0, 32768, true, true, true, true);
            swModel.ForceRebuild3(false);
            txtStatus.Text = "✅ 自动标注完成";
        }
        catch (Exception ex) { txtStatus.Text = $"自动标注失败: {ex.Message}"; }
    }

    #endregion

    #region 技术要求（树型目录：父=DicClass 分类，子=条目；来源 ADICS）

    private ObservableCollection<TechTreeNode> _treeRoots = new();
    private List<TechNote> _allTechNotes = new();

    private async Task LoadTechNotesAsync()
    {
        try
        {
            if (_api == null) { txtStatus.Text = "未登录 PLM，无法加载技术要求"; return; }
            var items = await _api.SearchAdicsByKeywordAsync("技术要求");
            if (items == null || items.Count == 0) { txtStatus.Text = "未找到技术要求数据"; return; }

            var valid = items.Where(i => !string.IsNullOrEmpty(i.DicName) && !string.IsNullOrEmpty(i.DicClass)).ToList();
            _allTechNotes = valid.Select<AdicsItem, TechNote>(i => new TechNote
            {
                Id = i.Id, Title = i.DicName, Content = i.Remark ?? "", Category = i.DicClass
            }).ToList();

            var groups = _allTechNotes.GroupBy(t => t.Category).OrderBy(g => g.Key);
            _treeRoots.Clear();
            foreach (var g in groups)
            {
                var catNode = new TechTreeNode
                {
                    DisplayText = g.Key, Icon = "\U0001F4C1", FontWeight = "Bold",
                    Category = g.Key, IsCategory = true
                };
                foreach (var note in g.OrderBy(n => n.Title))
                    catNode.Children.Add(new TechTreeNode
                    {
                        DisplayText = note.Title, Icon = "\U0001F4C4", FontWeight = "Normal",
                        Category = g.Key, NoteId = note.Id, Content = note.Content, IsCategory = false
                    });
                _treeRoots.Add(catNode);
            }

            tvTechNotes.ItemsSource = _treeRoots;
            txtStatus.Text = $"已加载 {_allTechNotes.Count} 条技术要求（{_treeRoots.Count} 个分类）";
        }
        catch (Exception ex) { txtStatus.Text = $"加载技术要求失败: {ex.Message}"; }
    }

    private void OnTechTreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        var node = e.NewValue as TechTreeNode;
        if (node == null) return;

        if (node.IsCategory)
        {
            // 分类节点：标题= DicClass，内容=该分类下所有 DicName（换行拼接）
            txtTechTitle.Text = node.Category;
            var names = _allTechNotes
                .Where(t => t.Category == node.Category)
                .Select(t => t.Title);
            txtTechContent.Text = string.Join("\n", names);
        }
        else
        {
            // 条目节点：标题为空时加载 DicClass；内容追加该条目的 DicName
            if (string.IsNullOrEmpty(txtTechTitle.Text))
                txtTechTitle.Text = node.Category;
            var append = node.DisplayText ?? "";
            if (!string.IsNullOrEmpty(append))
                txtTechContent.Text = string.IsNullOrEmpty(txtTechContent.Text)
                    ? append
                    : txtTechContent.Text + "\n" + append;
        }
    }

    private async void OnTechSave(object sender, RoutedEventArgs e)
    {
        var category = txtTechTitle.Text?.Trim();
        var content = txtTechContent.Text?.Trim();
        if (string.IsNullOrEmpty(category) || string.IsNullOrEmpty(content))
        { MessageBox.Show("分类和内容不能为空！","提示"); return; }
        if (_api == null) { MessageBox.Show("未登录 PLM","提示"); return; }

        var title = content.Length > 30 ? content.Substring(0, 30) : content;
        try
        {
            var created = await _api.CreateAdicsAsync(title, content, category);
            if (created != null) { txtStatus.Text = $"✅ 已保存到「{category}」"; await LoadTechNotesAsync(); }
            else txtStatus.Text = "❌ 保存失败";
        }
        catch (Exception ex) { txtStatus.Text = $"保存失败: {ex.Message}"; }
    }

    private void OnTechInsert(object sender, RoutedEventArgs e)
    {
        try
        {
            var content = txtTechContent.Text?.Trim();
            if (string.IsNullOrEmpty(content)) { MessageBox.Show("请先选择或输入技术要求内容！","提示"); return; }
            var swModel = GetActiveDoc();
            if (swModel == null) { MessageBox.Show("请先打开 SolidWorks 工程图文档。","提示"); return; }

            dynamic myNote = swModel.InsertNote(content);
            if (myNote != null)
            {
                dynamic myTextFormat = myNote.GetTextFormat();
                myNote.LockPosition = false; myNote.Angle = 0; myNote.SetBalloon(0, 0);
                dynamic myAnnotation = myNote.GetAnnotation();
                if (myAnnotation != null)
                {
                    myAnnotation.SetLeader3((int)swLeaderStyle_e.swNO_LEADER, 0, true, false, false, false);
                    myAnnotation.SetPosition(0.052, 0.060, 0);
                    myAnnotation.SetTextFormat(0, true, myTextFormat);
                }
                txtStatus.Text = "✅ 技术要求已插入图纸，可拖动调整位置";
            }
            else txtStatus.Text = "❌ 插入失败";
        }
        catch (Exception ex) { txtStatus.Text = $"错误: {ex.Message}"; }
    }

    private async void OnTechDelete(object sender, RoutedEventArgs e)
    {
        if (tvTechNotes.SelectedItem is not TechTreeNode node || node.IsCategory)
        { MessageBox.Show("请先在树中选择要删除的技术要求条目！","提示"); return; }
        if (_api == null) { MessageBox.Show("未登录 PLM","提示"); return; }

        try
        {
            if (await _api.DeleteAdicsAsync(node.NoteId))
            { txtStatus.Text = $"✅「{node.DisplayText}」已删除"; await LoadTechNotesAsync(); }
            else txtStatus.Text = "❌ 删除失败";
        }
        catch (Exception ex) { txtStatus.Text = $"删除失败: {ex.Message}"; }
    }

    #endregion

    #region 辅助

    private ModelDoc2 GetActiveDoc()
    {
        try
        {
            if (_swApp == null) _swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
            return _swApp?.ActiveDoc as ModelDoc2;
        }
        catch { return null; }
    }

    #endregion
}

#region 数据类

public class TechNote : INotifyPropertyChanged
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public string Category { get; set; } = "";
    public event PropertyChangedEventHandler PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

public class TechTreeNode : INotifyPropertyChanged
{
    public string DisplayText { get; set; } = "";
    public string Icon { get; set; } = "\U0001F4C4";
    public string FontWeight { get; set; } = "Normal";
    public string Category { get; set; } = "";
    public bool IsCategory { get; set; }
    public int NoteId { get; set; }
    public string Content { get; set; } = "";
    public ObservableCollection<TechTreeNode> Children { get; set; } = new();
    public event PropertyChangedEventHandler PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

#endregion
