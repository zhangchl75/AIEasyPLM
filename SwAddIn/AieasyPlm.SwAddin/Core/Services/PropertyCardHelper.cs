using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AieasyPlm.SwAddin.Core.Models;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using Grid = System.Windows.Controls.Grid;
using Orientation = System.Windows.Controls.Orientation;
using StackPanel = System.Windows.Controls.StackPanel;
using TextBlock = System.Windows.Controls.TextBlock;
using TextBox = System.Windows.Controls.TextBox;
using WrapPanel = System.Windows.Controls.WrapPanel;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>属性卡片弹窗共享构建器（BOM 双击和属性卡片按钮统一调用）</summary>
public static class PropertyCardHelper
{
    /// <summary>构建属性卡片编辑弹窗</summary>
    public static Window BuildDialog(
        string fileName,
        string filePath,
        Dictionary<string, string> currentProps,
        List<PdcntColumn> pdcntColumns,
        Dictionary<string, List<AdicsItem>> dicCache,
        SwDocumentService swDoc,
        LogService log,
        PlmApiService plmApi = null)
    {
        // 检查是否为 SW 标准件
        bool isStdPart = swDoc.IsStandardPart(filePath ?? "");

        // 检查文件是否只读
        bool isReadOnly = false;
        if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
        {
            try { isReadOnly = new FileInfo(filePath).IsReadOnly; } catch { }
        }

        var dlg = new Window
        {
            Title = $"属性卡片 — {fileName}" + (isReadOnly ? " (只读)" : ""),
            Width = 460,
            Height = 200 + pdcntColumns.Count * 36,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize
        };

        var outerGrid = new Grid { Margin = new Thickness(12) };
        outerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        outerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        outerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 编辑控件字典（提前声明，供工具栏按钮引用）
        var editBoxes = new Dictionary<string, Control>();

        // ── Row 0: 工具栏 ──
        var toolbar = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        var btnRow = new WrapPanel();

        // "重命名" 按钮 — 按前两个字段值重命名文件
        if (pdcntColumns.Count >= 2)
        {
            var renameBtn = new Button
            {
                Content = "✏ 重命名",
                Width = 80,
                Height = 26,
                FontSize = 11,
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = $"按「{pdcntColumns[0].FileAttrName} {pdcntColumns[1].FileAttrName}」重命名文件"
            };
            renameBtn.Click += (_, _) =>
            {
                var val1 = GetEditValue(editBoxes[pdcntColumns[0].FileAttr]);
                var val2 = GetEditValue(editBoxes[pdcntColumns[1].FileAttr]);

                // 查找"分类"字段，判断是否为自制件
                var clsColumn = pdcntColumns.FirstOrDefault(c =>
                    string.Equals(c.FileAttrName, "分类", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.FileAttr, "分类", StringComparison.OrdinalIgnoreCase));
                bool isSelfMade = false;
                if (clsColumn != null && editBoxes.TryGetValue(clsColumn.FileAttr, out var clsCtrl))
                {
                    isSelfMade = string.Equals(GetEditValue(clsCtrl), "自制件", StringComparison.OrdinalIgnoreCase);
                }

                var ext = Path.GetExtension(filePath ?? fileName);
                // 自制件：仅用第一个字段值作为文件名
                string newName = isSelfMade
                    ? $"{val1}{ext}"
                    : $"{val1} {val2}{ext}";

                foreach (var c in Path.GetInvalidFileNameChars())
                    newName = newName.Replace(c.ToString(), "");

                // 确认前检查是否有新字段值的变更需要先保存
                if (MessageBox.Show(
                    $"确认重命名？\n\n当前: {fileName}\n新名: {newName}",
                    "重命名文件",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return;

                // 处理只读文件 — 先去除只读属性（与保存逻辑一致）
                string actualPath = filePath ?? "";
                bool tempRemovedReadOnly = false;
                if (!string.IsNullOrEmpty(actualPath) && File.Exists(actualPath))
                {
                    try
                    {
                        var fi = new FileInfo(actualPath);
                        if (fi.IsReadOnly)
                        {
                            fi.IsReadOnly = false;
                            tempRemovedReadOnly = true;
                        }
                    }
                    catch { }
                }

                var newPath = swDoc.RenameDocument(filePath, newName);
                if (newPath != null)
                {
                    // 若存在同名工程图，同步重命名并更新引用
                    string oldPathForDrw = string.IsNullOrEmpty(actualPath) ? filePath : actualPath;
                    swDoc.RenameAssociatedDrawing(oldPathForDrw, newPath);

                    // 重命名后更新 filePath 引用（用户可能继续编辑并保存）
                    filePath = newPath;
                    dlg.Title = $"属性卡片 — {Path.GetFileName(newPath)}";
                    MessageBox.Show(
                        $"文件已重命名为:\n{newPath}", "完成",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    dlg.DialogResult = true;
                }
                else
                {
                    // 恢复只读属性
                    if (tempRemovedReadOnly && !string.IsNullOrEmpty(actualPath) && File.Exists(actualPath))
                    {
                        try { new FileInfo(actualPath).IsReadOnly = true; } catch { }
                    }
                    MessageBox.Show("重命名失败，请确认文件未被其他程序占用。",
                        "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };
            btnRow.Children.Add(renameBtn);
        }

        // "从PLM复制属性" 按钮
        if (plmApi != null)
        {
            var copyBtn = new Button
            {
                Content = "📋 从PLM复制属性",
                Width = 130,
                Height = 26,
                FontSize = 11,
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = "从 PLM 中选择一个文档对象，按 PDCNT 映射\n将其属性值填入当前文件的对应字段"
            };
            copyBtn.Click += async (_, _) =>
            {
                try
                {
                    // Step 1: 选择 PLM 文档
                    var selDlg = new AieasyPlm.SwAddin.Views.SelectPlmObjectDialog(plmApi, "PDDFL");
                    selDlg.Owner = dlg;
                    if (selDlg.ShowDialog() != true || selDlg.SelectedItem == null)
                        return;

                    var sel = selDlg.SelectedItem;

                    // Step 2: 检查文件是否已在 SW 中打开 → 直接读取，无需下载
                    Dictionary<string, string> swProps;
                    string selFileName = sel.ObjectName ?? "";

                    try
                    {
                        var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                            System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
                        var docs = swApp.GetDocuments() as object[];
                        SolidWorks.Interop.sldworks.ModelDoc2 foundDoc = null;
                        if (docs != null)
                        {
                            foreach (var d in docs)
                            {
                                var doc = (SolidWorks.Interop.sldworks.ModelDoc2)d;
                                try
                                {
                                    var docPath = doc.GetPathName();
                                    if (!string.IsNullOrEmpty(docPath) &&
                                        string.Equals(Path.GetFileName(docPath), selFileName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        foundDoc = doc;
                                        break;
                                    }
                                }
                                catch { }
                            }
                        }

                        if (foundDoc != null)
                        {
                            // 已在 SW 中打开 → 直接读取属性
                            swProps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                            var swCustProp = foundDoc.Extension.CustomPropertyManager[""];
                            if (swCustProp != null)
                            {
                                var cpm = (SolidWorks.Interop.sldworks.CustomPropertyManager)swCustProp;
                                var names = cpm.GetNames() as string[];
                                if (names != null)
                                {
                                    foreach (var name in names)
                                    {
                                        try
                                        {
                                            string val, resVal;
                                            cpm.Get2(name, out val, out resVal);
                                            if (!string.IsNullOrEmpty(val)) swProps[name] = val;
                                        }
                                        catch { }
                                    }
                                }
                            }
                            log?.Info($"从PLM复制属性: {selFileName} 已在 SW 中打开，直接读取 {swProps.Count} 项");
                        }
                        else
                        {
                            // 未打开 → 下载后静默读取
                            var localPath = await plmApi.DownloadPdflFileAsync(sel.ObjectId);
                            if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath))
                            {
                                MessageBox.Show("无法从 PLM 下载该文件。\n请确认服务器连接正常且文件存在。",
                                    "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                                return;
                            }
                            swProps = swDoc.OpenSilentAndReadProperties(localPath);
                            try { File.Delete(localPath); } catch { }
                        }
                    }
                    catch
                    {
                        // 回退：下载读取
                        var localPath = await plmApi.DownloadPdflFileAsync(sel.ObjectId);
                        if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath)) return;
                        swProps = swDoc.OpenSilentAndReadProperties(localPath);
                        try { File.Delete(localPath); } catch { }
                    }

                    if (swProps.Count == 0)
                    {
                        MessageBox.Show("该文件没有自定义属性。",
                            "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    // Step 3: 按 FileAttr（SW 属性名）填充编辑控件
                    int filled = 0;
                    foreach (var col in pdcntColumns)
                    {
                        if (string.IsNullOrEmpty(col.FileAttr)) continue;
                        if (!editBoxes.TryGetValue(col.FileAttr, out var ctrl)) continue;
                        if (!swProps.TryGetValue(col.FileAttr, out var val)) continue;
                        if (string.IsNullOrEmpty(val)) continue;

                        if (ctrl is ComboBox cb)
                        {
                            if (cb.ItemsSource is IEnumerable items)
                            {
                                bool matched = false;
                                foreach (var item in items)
                                {
                                    if (item is AdicsItem adic && adic.DicName == val)
                                    {
                                        cb.SelectedValue = val;
                                        matched = true;
                                        break;
                                    }
                                }
                                if (!matched) cb.Text = val;
                            }
                            else { cb.Text = val; }
                        }
                        else if (ctrl is TextBox tb)
                        {
                            tb.Text = val;
                        }
                        filled++;
                    }

                    log?.Info($"从PLM复制属性: {sel.ObjectName} → 下载并读取 SW 属性 {swProps.Count} 项，填充 {filled} 个字段");
                    MessageBox.Show(
                        $"已从 PLM 复制属性。\n对象: {sel.ObjectName}\nSW 属性: {swProps.Count} 项\n填充字段: {filled} 个",
                        "完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    log?.Error($"从PLM复制属性失败: {ex}");
                    MessageBox.Show($"操作失败:\n{ex.Message}",
                        "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };
            btnRow.Children.Add(copyBtn);
        }

        // "删除SW标准件属性" 按钮（仅标准件显示）
        if (isStdPart)
        {
            var delStdBtn = new Button
            {
                Content = "🗑 删除SW标准件属性",
                Width = 160,
                Height = 26,
                FontSize = 11,
                Background = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 0),
                ToolTip = "删除 SolidWorks Toolbox 标准件生成的属性\n（IsFastener、StockTool、SW-Box 等）"
            };
            delStdBtn.Click += (_, _) =>
            {
                var confirm = MessageBox.Show(
                    $"确认删除标准件属性？\n文件: {fileName}\n\n将删除 SW Toolbox 相关属性（IsFastener、StockNum、SW-Box 等），\n此操作不可撤销。",
                    "删除标准件属性",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (confirm == MessageBoxResult.Yes)
                {
                    if (swDoc.DeleteStandardPartProperties(filePath ?? ""))
                    {
                        MessageBox.Show("标准件属性已删除。", "完成",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                        dlg.DialogResult = true;
                    }
                    else
                    {
                        MessageBox.Show("删除失败，请确认文件未被其他程序占用。",
                            "错误",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                }
            };
            btnRow.Children.Add(delStdBtn);
        }

        toolbar.Children.Add(btnRow);

        Grid.SetRow(toolbar, 0);
        outerGrid.Children.Add(toolbar);

        // ── Row 1: 编辑区域（可滚动） ──
        var scroll = new ScrollViewer
        { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var panel = new StackPanel();

        // 第一个字段为空时，自动填入文件名（不带扩展名）
        if (pdcntColumns.Count > 0)
        {
            var firstAttr = pdcntColumns[0].FileAttr;
            if (!currentProps.TryGetValue(firstAttr, out var firstVal) || string.IsNullOrWhiteSpace(firstVal))
            {
                var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
                currentProps[firstAttr] = nameWithoutExt;
            }
        }

        foreach (var col in pdcntColumns)
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 4, 0, 0)
            };
            var label = new TextBlock
            {
                Text = col.FileAttrName,
                Width = 90,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12
            };

            currentProps.TryGetValue(col.FileAttr, out var currentVal);

            Control editCtrl;

            // PDCNT.defaultValue → ADIC 下拉框（从 ADIC 表按 dicClass=defaultValue 取选项）
            if (!string.IsNullOrEmpty(col.DefaultValue) &&
                dicCache.TryGetValue(col.DefaultValue, out var dicItems) && dicItems.Count > 0)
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
                    IsEditable = true,
                    Tag = col.DefaultValue  // 记录 dicClass 便于调试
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
                    // 显式设置 Text：IsEditable ComboBox 的 SelectedIndex 不保证立即更新 Text 属性
                    cb.Text = (dicItems[0] as AdicsItem)?.DicName ?? "";
                }
                editCtrl = cb;
            }
            else
            {
                editCtrl = new TextBox
                {
                    Text = currentVal ?? "",
                    Width = 280,
                    Height = 24,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    FontSize = 12
                };
            }

            row.Children.Add(label);
            row.Children.Add(editCtrl);
            panel.Children.Add(row);
            editBoxes[col.FileAttr] = editCtrl;
        }

        scroll.Content = panel;
        Grid.SetRow(scroll, 1);
        outerGrid.Children.Add(scroll);

        // ── Row 2: 覆盖属性 + 按钮（左右分布）──
        var bottomGrid = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var overwriteChk = new CheckBox
        {
            Content = "覆盖属性（先删除所有属性再写入）",
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            ToolTip = "勾选后，写入前会先删除文件中已有的所有自定义属性，\n然后仅写入本页面中显示的属性。"
        };
        Grid.SetColumn(overwriteChk, 0);
        bottomGrid.Children.Add(overwriteChk);

        var btnRowPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        Grid.SetColumn(btnRowPanel, 1);
        bottomGrid.Children.Add(btnRowPanel);

        var cancelBtn = new Button
        {
            Content = "取消",
            Width = 70,
            Height = 28,
            Margin = new Thickness(0, 0, 8, 0)
        };
        cancelBtn.Click += (_, _) => dlg.DialogResult = false;

        var saveBtn = new Button
        {
            Content = "写入文件",
            Width = 90,
            Height = 28,
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x40, 0xAF)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0)
        };
        saveBtn.Click += (_, _) =>
        {
            // 收集编辑后的属性（统一使用 GetEditValue）
            var props = new Dictionary<string, string>();
            foreach (var kv in editBoxes)
            {
                var val = GetEditValue(kv.Value);
                props[kv.Key] = val;
                log?.Info($"属性卡片保存: [{kv.Key}] = \"{val}\"");
            }

            // 处理只读文件 — 先去除只读属性
            string actualPath = filePath ?? "";
            bool tempRemovedReadOnly = false;
            if (!string.IsNullOrEmpty(actualPath) && File.Exists(actualPath))
            {
                try
                {
                    var fi = new FileInfo(actualPath);
                    if (fi.IsReadOnly)
                    {
                        fi.IsReadOnly = false;
                        tempRemovedReadOnly = true;
                        log?.Info($"临时去除只读属性: {actualPath}");
                    }
                }
                catch (Exception ex)
                {
                    log?.Warn($"去除只读属性失败: {ex.Message}");
                }
            }

            bool success;
            if (overwriteChk.IsChecked == true)
            {
                log?.Info($"覆盖属性模式: 先删除所有属性...");
                if (swDoc.DeleteAllCustomProperties(actualPath))
                {
                    success = swDoc.WriteCustomProperties(actualPath, props);
                }
                else
                {
                    success = false;
                }
            }
            else
            {
                success = swDoc.WriteCustomProperties(actualPath, props);
            }

            // 恢复只读属性（保持原状）
            if (tempRemovedReadOnly && !string.IsNullOrEmpty(actualPath) && File.Exists(actualPath))
            {
                try
                {
                    var fi = new FileInfo(actualPath);
                    fi.IsReadOnly = true;
                    log?.Info($"已恢复只读属性: {actualPath}");
                }
                catch { }
            }

            if (success)
                dlg.DialogResult = true;
            else
                MessageBox.Show("写入失败，请确认文件未被其他程序占用。",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
        };

        btnRowPanel.Children.Add(cancelBtn);
        btnRowPanel.Children.Add(saveBtn);
        Grid.SetRow(bottomGrid, 2);
        outerGrid.Children.Add(bottomGrid);

        dlg.Content = outerGrid;
        return dlg;
    }

    /// <summary>从编辑控件（ComboBox 或 TextBox）中提取文本值</summary>
    public static string GetEditValue(Control ctrl)
    {
        if (ctrl is ComboBox cb) return cb.Text ?? "";
        if (ctrl is TextBox tb) return tb.Text ?? "";
        return "";
    }
}
