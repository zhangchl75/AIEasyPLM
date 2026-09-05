using AieasyPlm.SwAddin.Core.Models;
using AieasyPlm.SwAddin.Core.Services;
using AieasyPlm.SwAddin.Properties;
using AieasyPlm.SwAddin.Views;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Xarial.XCad.Base.Attributes;
using Xarial.XCad.SolidWorks;
using Xarial.XCad.SolidWorks.Documents;
using Xarial.XCad.UI.Commands.Attributes;
using Xarial.XCad.UI.Commands.Enums;
using Xarial.XCad.UI.Commands.Structures;

namespace AieasyPlm.SwAddIn.AddInEntry;

[CommandGroupInfo(24173, "AIEasyPLM")]
public enum AIEasyPLM
{
    Login,
    Settings,
    FileLocation,
    PropertyEdit,
    PropertyCard,
    AiDrawing,
        CreateDrwFromTemplate,
    ExportProperties,
    DrawingTool,
    GrooveExternal,  // 外沟槽
    GrooveInternal,  // 内沟槽
    GrooveFace,      // 端面槽
    ShaftKeyway,     // 轴键槽
    HoleKeyway       // 孔键槽
}



[Title("AIEasyPLM")]
[Description("AIEasyPLM SolidWorks 集成 — 装配体提交 / BOM / AI助手")]
public class PlmSwAddin : SwAddInEx
{
    private AuthService _authService;
    private PlmApiService _plmApiService;
    private SwDocumentService _swDocService;
    private SyncService _syncService;
    private ConfigService _configService;
    private LogService _logService;
    private GrooveFeatureService _grooveService;
    private KeywayFeatureService _keywayService;
    private PlmTaskPane _taskPane;

    #region 生命周期

    public override void OnConnect()
    {
        _logService = new LogService();

        try
        {
            _logService.Info("=== AIEasyPLM SwAddin 启动 ===");

            _configService = new ConfigService(_logService);
            _configService.Load();

            _authService = new AuthService(_configService, _logService);
            _plmApiService = new PlmApiService(_configService, _authService, _logService);
            _swDocService = new SwDocumentService(Application, _logService);
            _grooveService = new GrooveFeatureService(_logService);
            _keywayService = new KeywayFeatureService(_logService);
            _syncService = new SyncService(_plmApiService, _logService, _configService);

            SwServices.Initialize(_authService, _plmApiService, _swDocService,
                _syncService, _configService, _logService, Application);

            var taskPaneHost = this.CreateTaskPane<PlmTaskPane>();
            _taskPane = taskPaneHost.Control;

            // 主命令组：AIEasyPLM（子命令将在下方一并注册）

            // 在主命令组 AIEasyPLM 中加入割槽/键槽命令，使其在菜单中作为子项出现
            // 割槽：外沟槽 / 内沟槽 / 端面槽
            // 键槽：轴键槽 / 孔键槽
            // 将这些命令并入主组，保持图标与布局策略由 BuildCommandSpec 控制。
            // 通过将它们注册为主组的一部分，可在 Tools -> AIEasyPLM 菜单下看到这些子菜单项。
            // （原先为独立命令组，现并入主组）
            // 追加命令到主组：GrooveExternal, GrooveInternal, GrooveFace, ShaftKeyway, HoleKeyway
            // 注册 AIEasyPLM 主菜单（仅保留主功能项，割槽/键槽由独立组注册以显示在工具面板）
            RegisterCommandGroup(24173, "AIEasyPLM", new[] {
                (AIEasyPLM.Login,    "login",   "登录PLM",   "登录AIEasyPLM系统"),
                (AIEasyPLM.Settings, "settings","设置",      "服务器地址、AI模型参数"),
                (AIEasyPLM.FileLocation, "filelocation","文件位置","在资源管理器打开当前文件目录"),
                (AIEasyPLM.PropertyEdit, "propertyedit","BOM","查看装配体BOM及子件属性"),
                (AIEasyPLM.PropertyCard, "propertycard","属性卡片","查看/编辑当前文档属性"),
                (AIEasyPLM.AiDrawing,   "aidrawing","AI工程图","AI自动生成工程图"),
                (AIEasyPLM.CreateDrwFromTemplate, "aidrawing","从模板创建工程图","从指定模板复制并替换模型，打开工程图"),
                (AIEasyPLM.ExportProperties, "export","导出属性文本","导出固定格式结构文本"),
                (AIEasyPLM.DrawingTool, "drawingtool","工程图工具","标注文字/公差/粗糙度/技术要求"),
            });

            // 割槽独立命令组：外沟槽 / 内沟槽 / 端面槽（在工具面板显示，不在 Tools 菜单中）
            RegisterCommandGroup(24174, "割槽", new[] {
                (AIEasyPLM.GrooveExternal, "grooveouter","外沟槽","在轴类零件外圆柱面创建环形沟槽（轴用挡圈 GB/T 894）"),
                (AIEasyPLM.GrooveInternal, "grooveinner","内沟槽","在孔内壁创建环形沟槽（孔用挡圈 GB/T 893）"),
                (AIEasyPLM.GrooveFace,     "grooveface","端面槽","在零件端面创建环形沟槽"),
            });

            // 键槽独立命令组：轴键槽 / 孔键槽（在工具面板显示，不在 Tools 菜单中）
            RegisterCommandGroup(24175, "键槽", new[] {
                (AIEasyPLM.ShaftKeyway, "keyshaft","轴键槽","在轴的外圆柱面创建普通平键键槽（GB/T 1096）"),
                (AIEasyPLM.HoleKeyway,  "keyhole", "孔键槽","在孔壁（轮毂）创建普通平键键槽（GB/T 1096）"),
            });

            _logService.Info("AIEasyPLM SwAddin 启动成功");
        }
        catch (Exception ex)
        {
            _logService.Error($"插件启动失败: {ex}");
            MessageBox.Show($"AIEasyPLM 插件启动失败:\n{ex.Message}",
                "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public override void OnDisconnect()
    {
        try { _syncService?.Stop(); _syncService?.Dispose(); _logService.Info("AIEasyPLM SwAddin 已卸载"); }
        catch { }
    }

    /// <summary>构建单个命令 Spec（图标 / 标题 / 提示 / 布局）</summary>
    private static CommandSpec BuildCommandSpec((AIEasyPLM, string, string, string) def)
    {
        var (cmdEnum, iconName, cmdTitle, tooltip) = def;
        var bmp = (System.Drawing.Bitmap)typeof(AieasyPlm.SwAddin.Properties.Resources)
            .GetProperty(iconName)?.GetValue(null);
        var cmdSpec = new CommandSpec((int)cmdEnum);
        cmdSpec.Title = cmdTitle;
        cmdSpec.Tooltip = tooltip;
        // 割槽/键槽/工程图工具命令不需要出现在 Tools 菜单中，只在工具面板/工具栏显示
        bool isFeaturePanelCommand = cmdEnum == AIEasyPLM.GrooveExternal || cmdEnum == AIEasyPLM.GrooveInternal ||
                                     cmdEnum == AIEasyPLM.GrooveFace || cmdEnum == AIEasyPLM.ShaftKeyway ||
                                     cmdEnum == AIEasyPLM.HoleKeyway || cmdEnum == AIEasyPLM.DrawingTool;
        cmdSpec.HasMenu = !isFeaturePanelCommand;
        cmdSpec.HasToolbar = true;
        cmdSpec.HasRibbon = true;
        // 对割槽命令（外沟槽/内沟槽/端面槽）使用图标左、文字右的布局以和图示一致
        if (cmdEnum == AIEasyPLM.GrooveExternal || cmdEnum == AIEasyPLM.GrooveInternal || cmdEnum == AIEasyPLM.GrooveFace)
            cmdSpec.RibbonTextStyle = RibbonTabTextDisplay_e.TextHorizontal;
        else
            cmdSpec.RibbonTextStyle = RibbonTabTextDisplay_e.TextBelow;
        cmdSpec.SupportedWorkspace = cmdEnum == AIEasyPLM.ExportProperties
            ? WorkspaceTypes_e.Assembly : WorkspaceTypes_e.All;
        if (bmp != null)
            using (var ms = new MemoryStream())
            { bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
              cmdSpec.Icon = new Xarial.XCad.UI.BaseImage(ms.ToArray()); }
        return cmdSpec;
    }

    /// <summary>注册一组命令（title 为命令组标题，Ribbon 选项卡统一为 AIEasyPLM）</summary>
    private void RegisterCommandGroup(int userId, string title, (AIEasyPLM, string, string, string)[] cmds)
    {
        var spec = new CommandGroupSpec(userId);
        spec.Title = title;
        spec.RibbonTabName = "AIEasyPLM";
        spec.Commands = cmds.Select<(AIEasyPLM, string, string, string), CommandSpec>(BuildCommandSpec).ToArray();

        var cmdGroup = this.CommandManager.AddCommandGroup(spec);
        cmdGroup.CommandClick += (cmdSpec) =>
        {
            foreach (var (cmdEnum, _, cmdTitle, _) in cmds)
                if (cmdSpec.Title == cmdTitle) { OnCommandClick(cmdEnum); return; }
        };
    }

    #endregion

    #region 命令处理

    private void OnCommandClick(AIEasyPLM cmd)
    {
        switch (cmd)
        {
            case AIEasyPLM.Login: OnLogin(); break;
            case AIEasyPLM.Settings: OnSettings(); break;
            case AIEasyPLM.FileLocation: OnFileLocation(); break;
            case AIEasyPLM.PropertyEdit: OnPropertyEdit(); break;
            case AIEasyPLM.PropertyCard: OnPropertyCard(); break;
            case AIEasyPLM.AiDrawing: OnAiDrawing(); break;
            case AIEasyPLM.CreateDrwFromTemplate: OnCreateDrawingFromTemplate(); break;
            case AIEasyPLM.ExportProperties: OnExportProperties(); break;
            case AIEasyPLM.DrawingTool: OnDrawingTool(); break;
            case AIEasyPLM.GrooveExternal: OnGrooveFeature(GrooveKind.External); break;
            case AIEasyPLM.GrooveInternal: OnGrooveFeature(GrooveKind.Internal); break;
            case AIEasyPLM.GrooveFace: OnGrooveFeature(GrooveKind.Face); break;
            case AIEasyPLM.ShaftKeyway: OnKeywayFeature(isShaft: true); break;
            case AIEasyPLM.HoleKeyway: OnKeywayFeature(isShaft: false); break;
        }
    }

    // 登录PLM（弹窗登录）
    private void OnLogin()
    {
        if (_authService.IsLoggedIn)
        {
            var reLogin = MessageBox.Show(
                $"当前已登录: {_authService.CurrentDisplayName}\n\n是否重新登录？",
                "AIEasyPLM — 重新登录",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (reLogin != MessageBoxResult.Yes)
                return;
        }

        var loginDlg = new LoginWindow(_authService, _configService, _logService);
        var result = loginDlg.ShowDialog();
        if (result == true)
        {
            MessageBox.Show($"登录成功，欢迎 {_authService.CurrentDisplayName}！",
                "AIEasyPLM", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // 设置
    private void OnSettings()
    {
        var dlg = new SettingsWindow(_configService, _logService);
        dlg.ShowDialog();
        _syncService?.Stop();
        if (_configService.Settings.Sync.AutoSync) _syncService?.Start();
    }

    // 文件位置
    private void OnFileLocation()
    {
        try
        {
            var doc = Application.Documents?.Active;
            if (doc?.Path != null && File.Exists(doc.Path))
                Process.Start("explorer.exe", $"/select,\"{doc.Path}\"");
            else
                MessageBox.Show("请先打开一个SolidWorks文件", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            _logService.Error($"打开文件位置失败: {ex.Message}");
        }
    }

    // 属性编辑（弹出独立窗口）
    private void OnPropertyEdit()
    {
        try
        {
            // 验证：必须有打开的文档且为装配体
            var activeDoc = Application.Documents?.Active;
            if (activeDoc == null)
            {
                MessageBox.Show("请先打开一个 SolidWorks 装配体文件", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (!(activeDoc is ISwAssembly))
            {
                MessageBox.Show("BOM 仅支持装配体文件（.sldasm），当前打开的是零件或工程图。",
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 确保 WPF Application 已初始化（非独立 WPF 进程需手动保障）
            EnsureWpfApplication();

            var swDoc = new SwDocumentService(Application, _logService);
            var dlg = new PropertyEditorWindow(swDoc, _plmApiService, _logService);

            // 设置 Owner 防止非模态窗口 Z-order 异常
            try
            {
                var wpfApp = System.Windows.Application.Current;
                if (wpfApp != null)
                {
                    dlg.Owner = wpfApp.Windows.OfType<System.Windows.Window>().FirstOrDefault();
                }
            }
            catch { }

            _logService.Info("PropertyEditor: 调用 Show()...");
            dlg.Show();
            _logService.Info("PropertyEditor: Show() 完成");
        }
        catch (Exception ex)
        {
            _logService.Error($"打开属性编辑窗口失败: {ex}");
            MessageBox.Show($"打开窗口失败:\n{ex.Message}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>确保 WPF Application 存在并配置为适合非模态窗口</summary>
    private static void EnsureWpfApplication()
    {
        if (System.Windows.Application.Current != null) return;

        new System.Windows.Application
        {
            // OnExplicitShutdown: 非模态窗口关闭时不会终止整个 WPF 子系统
            ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown
        };
    }

    /// <summary>直接替换工程图引用（不打开工程图）</summary>
    private bool TryReplaceReferencesDirectly(SolidWorks.Interop.sldworks.SldWorks swApp, string destDrw, string templatePath, string docPath)
    {
        try
        {
            _logService.Info("方法1: 尝试直接替换工程图引用");

            // 生成候选旧模型路径
            var oldModelCandidates = GenerateOldModelCandidates(templatePath);
            var newModelFull = Path.GetFullPath(docPath);

            foreach (var oldModel in oldModelCandidates)
            {
                var oldModelFull = Path.GetFullPath(oldModel);
                if (!File.Exists(oldModelFull)) continue;

                _logService.Info($"尝试替换: {Path.GetFileName(destDrw)} 中 {Path.GetFileName(oldModelFull)} -> {Path.GetFileName(newModelFull)}");

                bool replaced = TrySingleReplace(swApp, destDrw, oldModelFull, newModelFull);
                if (replaced)
                {
                    _logService.Info($"直接替换成功: {Path.GetFileName(oldModelFull)} -> {Path.GetFileName(newModelFull)}");
                    return true;
                }
            }

            return false;
        }
        catch (Exception ex)
        {
            _logService.Warn($"直接替换引用失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>通过打开工程图视图替换引用</summary>
    private bool TryReplaceReferencesViaViews(SolidWorks.Interop.sldworks.SldWorks swApp, string destDrw, string templatePath, string docPath)
    {
        try
        {
            _logService.Info("方法2: 通过打开工程图视图替换引用");

            int openErrors = 0, openWarnings = 0;
            var drwDoc = swApp.OpenDoc6(Path.GetFullPath(destDrw),
                (int)SolidWorks.Interop.swconst.swDocumentTypes_e.swDocDRAWING,
                (int)SolidWorks.Interop.swconst.swOpenDocOptions_e.swOpenDocOptions_Silent,
                "", ref openErrors, ref openWarnings);

            if (drwDoc == null)
            {
                _logService.Warn($"无法打开工程图: errors={openErrors}, warnings={openWarnings}");
                return false;
            }

            var openedDoc = (SolidWorks.Interop.sldworks.ModelDoc2)swApp.ActiveDoc;
            if (openedDoc == null || !string.Equals(openedDoc.GetPathName(), destDrw, StringComparison.InvariantCultureIgnoreCase))
            {
                _logService.Warn("打开的文档不是目标工程图");
                return false;
            }

            var drawing = openedDoc as SolidWorks.Interop.sldworks.DrawingDoc;
            if (drawing == null)
            {
                _logService.Warn("无法获取 DrawingDoc 接口");
                return false;
            }

            // 获取所有视图的引用
            var views = drawing.GetViews() as object[];
            var viewRefItems = new System.Collections.Generic.List<ReplaceReferenceDialog.RefItem>();

            if (views != null)
            {
                foreach (var v in views)
                {
                    try
                    {
                        var view = (SolidWorks.Interop.sldworks.View)v;
                        var refName = view.GetReferencedModelName();
                        if (string.IsNullOrEmpty(refName)) continue;

                        // 解析引用路径
                        string displayRef = refName;
                        if (!Path.IsPathRooted(refName))
                            refName = Path.Combine(Path.GetDirectoryName(templatePath) ?? "", refName);

                        if (!Path.HasExtension(refName))
                        {
                            var cand1 = refName + ".sldprt";
                            var cand2 = refName + ".sldasm";
                            if (File.Exists(Path.GetFullPath(cand1))) displayRef = Path.GetFullPath(cand1);
                            else if (File.Exists(Path.GetFullPath(cand2))) displayRef = Path.GetFullPath(cand2);
                            else displayRef = Path.GetFullPath(refName);
                        }
                        else displayRef = Path.GetFullPath(refName);

                        viewRefItems.Add(new ReplaceReferenceDialog.RefItem
                        {
                            Selected = false,
                            ViewName = view.Name ?? "",
                            Reference = displayRef
                        });
                    }
                    catch { }
                }
            }

            // 如果没有找到引用，使用候选路径
            if (viewRefItems.Count == 0)
            {
                var oldModelCandidates = GenerateOldModelCandidates(templatePath);
                foreach (var candidate in oldModelCandidates)
                {
                    if (File.Exists(candidate))
                    {
                        viewRefItems.Add(new ReplaceReferenceDialog.RefItem
                        {
                            Selected = false,
                            ViewName = "候选模型",
                            Reference = Path.GetFullPath(candidate)
                        });
                    }
                }
            }

            // 自动替换所有找到的引用（不弹窗）
            bool replacedAny = false;
            var newModelFull = Path.GetFullPath(docPath);

            foreach (var it in viewRefItems)
            {
                try
                {
                    var oldPath = it.Reference;
                    if (!File.Exists(oldPath)) continue;

                    bool replaced = TrySingleReplace(swApp, destDrw, oldPath, newModelFull);

                    if (replaced)
                    {
                        replacedAny = true;
                        _logService.Info($"视图替换成功: {Path.GetFileName(oldPath)} -> {Path.GetFileName(newModelFull)}");
                    }
                }
                catch (Exception ex) { _logService.Warn($"视图替换失败: {ex.Message}"); }
            }

            return replacedAny;
        }
        catch (Exception ex)
        {
            _logService.Warn($"通过视图替换引用失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>生成候选旧模型路径</summary>
    private List<string> GenerateOldModelCandidates(string templatePath)
    {
        var candidates = new List<string>();
        var templateDir = Path.GetDirectoryName(templatePath) ?? "";
        var templateBase = Path.GetFileNameWithoutExtension(templatePath);

        // 添加各种可能的组合
        candidates.Add(Path.Combine(templateDir, templateBase + ".SLDPRT"));
        candidates.Add(Path.Combine(templateDir, templateBase + ".SLDASM"));
        candidates.Add(Path.Combine(templateDir, templateBase + ".sldprt"));
        candidates.Add(Path.Combine(templateDir, templateBase + ".sldasm"));

        // 尝试从模板文件名中提取可能的模型名（去掉后缀）
        var cleanedBase = templateBase
            .Replace("_drw", "")
            .Replace("_drawing", "")
            .Replace("-drw", "")
            .Replace("-drawing", "")
            .Trim();

        if (cleanedBase != templateBase)
        {
            candidates.Add(Path.Combine(templateDir, cleanedBase + ".SLDPRT"));
            candidates.Add(Path.Combine(templateDir, cleanedBase + ".SLDASM"));
            candidates.Add(Path.Combine(templateDir, cleanedBase + ".sldprt"));
            candidates.Add(Path.Combine(templateDir, cleanedBase + ".sldasm"));
        }

        return candidates;
    }

    /// <summary>尝试单个引用替换</summary>
    private bool TrySingleReplace(SolidWorks.Interop.sldworks.SldWorks swApp, string drawingPath, string oldModelPath, string newModelPath)
    {
        bool replaced = false;

        // 尝试1: 绝对路径
        try
        {
            replaced = swApp.ReplaceReferencedDocument(Path.GetFullPath(drawingPath), oldModelPath, newModelPath);
            _logService.Info($"ReplaceReferencedDocument (绝对路径) = {replaced}");
        }
        catch (Exception ex1)
        {
            _logService.Warn($"ReplaceReferencedDocument (绝对路径) 异常: {ex1.Message}");
        }

        // 尝试2: 相对路径/文件名
        if (!replaced)
        {
            try
            {
                var oldModelName = Path.GetFileName(oldModelPath);
                replaced = swApp.ReplaceReferencedDocument(Path.GetFullPath(drawingPath), oldModelName, newModelPath);
                _logService.Info($"ReplaceReferencedDocument (文件名) = {replaced}");
            }
            catch (Exception ex2)
            {
                _logService.Warn($"ReplaceReferencedDocument (文件名) 异常: {ex2.Message}");
            }
        }

        return replaced;
    }

    /// <summary>关闭文档（如果已打开）</summary>
    private bool CloseDocumentIfOpen(SolidWorks.Interop.sldworks.SldWorks swApp, string docPath, string docType)
    {
        try
        {
            var docs = swApp.GetDocuments() as object[];
            if (docs == null) return true;

            foreach (var d in docs)
            {
                try
                {
                    var doc = (SolidWorks.Interop.sldworks.ModelDoc2)d;
                    var currentPath = doc.GetPathName();
                    if (!string.IsNullOrEmpty(currentPath) && string.Equals(
                        Path.GetFullPath(currentPath), Path.GetFullPath(docPath), StringComparison.OrdinalIgnoreCase))
                    {
                        var title = doc.GetTitle();
                        var result = MessageBox.Show(
                            $"{docType}文件已在 SolidWorks 中打开:\n{currentPath}\n\n是否关闭此文档以继续？未保存的更改将丢失。",
                            "AIEasyPLM — 关闭已打开文档",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning);

                        if (result == MessageBoxResult.Yes)
                        {
                            swApp.CloseDoc(title);
                            _logService.Info($"已关闭{docType}: {Path.GetFileName(currentPath)}");
                            return true;
                        }
                        else
                        {
                            _logService.Info($"用户拒绝关闭{docType}: {Path.GetFileName(currentPath)}");
                            return false;
                        }
                    }
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            _logService.Warn($"关闭{docType}时出错: {ex.Message}");
        }

        return true;
    }

    /// <summary>
    /// 如果 newModelPath 在当前已打开文档中，则提示用户是否先关闭它以便替换引用。
    /// 返回 true 表示可以继续替换（已关闭或未打开或用户允许自动关闭），false 表示应跳过替换。
    /// </summary>
    private bool EnsureCloseIfModelOpen(SolidWorks.Interop.sldworks.SldWorks swApp, string newModelPath)
    {
        try
        {
            var docs = swApp.GetDocuments() as object[];
            if (docs == null) return true;
            foreach (var d in docs)
            {
                try
                {
                    var md = (SolidWorks.Interop.sldworks.ModelDoc2)d;
                    var p = md.GetPathName();
                    if (string.IsNullOrEmpty(p)) continue;
                    if (string.Equals(Path.GetFullPath(p), Path.GetFullPath(newModelPath), StringComparison.OrdinalIgnoreCase))
                    {
                        var msg = $"目标模型已在 SolidWorks 中打开:\n{p}\n\n关闭此文档以继续替换引用？未保存的更改将丢失。";
                        var res = MessageBox.Show(msg, "AIEasyPLM — 关闭已打开文档以替换引用", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                        if (res != MessageBoxResult.Yes) return false;
                        try
                        {
                            // CloseDoc 接受文档标题（GetTitle）或文件名
                            swApp.CloseDoc(md.GetTitle());
                            _logService.Info($"已关闭打开的目标文档: {p}");
                        }
                        catch (Exception ex)
                        {
                            _logService.Warn($"关闭已打开目标文档失败: {ex.Message}");
                            return false;
                        }
                        // 关闭后继续
                        return true;
                    }
                }
                catch { }
            }
        }
        catch { }
        return true;
    }

    // 属性卡片（弹出编辑窗口，显示/编辑当前文档属性）
    private async void OnPropertyCard()
    {
        try
        {
            // 验证：必须有打开的活动文档
            var activeDoc = Application.Documents?.Active;
            if (activeDoc == null)
            {
                MessageBox.Show("请先打开一个 SolidWorks 文件", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var swDoc = new SwDocumentService(Application, _logService);

            // 获取当前文档信息
            var docInfo = swDoc.GetActiveDocument();
            if (docInfo == null)
            {
                MessageBox.Show("无法读取当前文档信息", "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // 读取文档的自定义属性
            var props = swDoc.GetCustomProperties();
            _logService.Info($"属性卡片: 读取到 {props.Count} 个属性");

            // 根据文件后缀确定 PDCNT 查询关键字
            var ext = System.IO.Path.GetExtension(docInfo.Path ?? "")?.TrimStart('.').ToUpper();
            var fileType = !string.IsNullOrEmpty(ext) ? ext : docInfo.Type;

            // 加载 PDCNT 属性列定义
            List<AieasyPlm.SwAddin.Core.Models.PdcntColumn> pdcntColumns = null;
            try
            {
                pdcntColumns = await _plmApiService.GetPdcntColumnsAsync(fileType);
            }
            catch (Exception ex)
            {
                _logService.Warn($"加载 PDCNT 列定义失败: {ex.Message}");
            }

            if (pdcntColumns == null || pdcntColumns.Count == 0)
            {
                // 回退：尝试不带关键字加载
                try { pdcntColumns = await _plmApiService.GetPdcntColumnsAsync(null); }
                catch { }
            }

            if (pdcntColumns == null || pdcntColumns.Count == 0)
            {
                // 使用默认列
                pdcntColumns = new List<AieasyPlm.SwAddin.Core.Models.PdcntColumn>
                {
                    new() { FileAttr = "Number", FileAttrName = "图号" },
                    new() { FileAttr = "Material", FileAttrName = "材料" },
                    new() { FileAttr = "Description", FileAttrName = "描述" },
                };
            }

            _logService.Info($"属性卡片: 加载 {pdcntColumns.Count} 个属性列");

            // 加载字典数据（从 ADICS 表预加载所有需要下拉的列）
            var dicColumns = pdcntColumns
                .Where(c => !string.IsNullOrEmpty(c.DefaultValue))
                .ToList();
            var dicCache = new Dictionary<string, List<AieasyPlm.SwAddin.Core.Services.AdicsItem>>();

            if (dicColumns.Count > 0)
            {
                foreach (var dc in dicColumns)
                {
                    try
                    {
                        var items = await _plmApiService.GetAdicsByClassAsync(dc.DefaultValue!);
                        dicCache[dc.DefaultValue!] = items ?? new List<AieasyPlm.SwAddin.Core.Services.AdicsItem>();
                    }
                    catch { }
                }
            }

            // 确保 WPF Application 已初始化
            EnsureWpfApplication();

            // 构建并显示属性编辑弹窗
            var filePath = docInfo.Path;
            var dlg = PropertyCardHelper.BuildDialog(docInfo.Title, filePath, props, pdcntColumns, dicCache, swDoc, _logService, _plmApiService);

            try
            {
                var wpfApp = System.Windows.Application.Current;
                if (wpfApp != null)
                {
                    dlg.Owner = wpfApp.Windows.OfType<System.Windows.Window>().FirstOrDefault();
                }
            }
            catch { }

            _logService.Info($"属性卡片: 显示 — {docInfo.Title}");
            dlg.ShowDialog();
            _logService.Info("属性卡片: 关闭");
        }
        catch (Exception ex)
        {
            _logService.Error($"打开属性卡片失败: {ex}");
            MessageBox.Show($"打开属性卡片失败:\n{ex.Message}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>构建属性卡片编辑弹窗（委托到 PropertyCardHelper）</summary>
    public static System.Windows.Window BuildPropertyCardDialog(
        string fileName,
        string filePath,
        Dictionary<string, string> currentProps,
        List<AieasyPlm.SwAddin.Core.Models.PdcntColumn> pdcntColumns,
        Dictionary<string, List<AdicsItem>> dicCache,
        SwDocumentService swDoc,
        LogService log,
        PlmApiService plmApi = null)
    {
        return PropertyCardHelper.BuildDialog(fileName, filePath, currentProps, pdcntColumns, dicCache, swDoc, log, plmApi);
    }

    /// <summary>从编辑控件中提取文本值（委托到 PropertyCardHelper）</summary>
    public static string GetEditValue(System.Windows.Controls.Control ctrl)
        => PropertyCardHelper.GetEditValue(ctrl);
    // AI工程图
    private void OnAiDrawing()
    {
        try
        {
            // 验证：必须有打开的活动文档
            var activeDoc = Application.Documents?.Active;
            if (activeDoc == null)
            {
                MessageBox.Show("请先打开一个 SolidWorks 零件或装配体文件", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 获取文档信息
            var docPath = activeDoc.Path;
            if (string.IsNullOrEmpty(docPath) || !System.IO.File.Exists(docPath))
            {
                MessageBox.Show("请先保存当前文件后再生成工程图", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string modelName = System.IO.Path.GetFileNameWithoutExtension(docPath);
            bool isAssembly = activeDoc is ISwAssembly;

            // 确保 WPF Application 已初始化
            EnsureWpfApplication();

            // 创建服务
            var drawingService = new SwDrawingService(_logService);

            // 打开配置对话框
            var dlg = new AiDrawingWindow(
                drawingService, _plmApiService, _swDocService, _logService,
                docPath, modelName, isAssembly);

            // 设置 Owner
            try
            {
                var wpfApp = System.Windows.Application.Current;
                if (wpfApp != null)
                {
                    dlg.Owner = wpfApp.Windows.OfType<System.Windows.Window>().FirstOrDefault();
                }
            }
            catch { }

            _logService.Info($"AI工程图: 打开配置对话框, 模型={modelName}");
            var dialogResult = dlg.ShowDialog();

            if (dialogResult == true && dlg.GeneratedFilePath != null)
            {
                // 自动在 SW 中打开工程图（不询问）
                try
                {
                    var rawSwApp = System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
                    rawSwApp.GetType().InvokeMember("OpenDoc7",
                        System.Reflection.BindingFlags.InvokeMethod, null, rawSwApp,
                        new object[] {
                            dlg.GeneratedFilePath,
                            (int)SolidWorks.Interop.swconst.swDocumentTypes_e.swDocDRAWING,
                            "", 0, 0, 0, 0, null
                        });
                }
                catch (Exception openEx)
                {
                    _logService.Warn($"打开工程图失败: {openEx.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            _logService.Error($"AI工程图异常: {ex}");
            MessageBox.Show($"生成失败: {ex.Message}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // 从模板创建工程图：
    // 1) 弹窗选择工程图模板（默认目录为当前模型所在目录），
    // 2) 将模板拷贝到当前模型目录并重命名为 当前模型名.SLDDRW，
    // 3) 尝试更新工程图中引用到当前模型，并打开该工程图文件。
    private void OnCreateDrawingFromTemplate()
    {
        try
        {
            var activeDoc = Application.Documents?.Active;
            if (activeDoc == null)
            {
                MessageBox.Show("请先打开一个 SolidWorks 零件或装配体文件", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var docPath = activeDoc.Path;
            if (string.IsNullOrEmpty(docPath) || !File.Exists(docPath))
            {
                MessageBox.Show("请先保存当前模型文件后再从模板创建工程图", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string modelDir = Path.GetDirectoryName(docPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string modelName = Path.GetFileNameWithoutExtension(docPath);

            var dlg = new Microsoft.Win32.OpenFileDialog()
            {
                Title = "选择工程图模板",
                Filter = "SolidWorks Drawing (*.slddrw)|*.slddrw|所有文件 (*.*)|*.*",
                InitialDirectory = modelDir,
                CheckFileExists = true
            };
            if (dlg.ShowDialog() != true) return;

            string templatePath = dlg.FileName;
            string destDrw = Path.Combine(modelDir, modelName + ".SLDDRW");

            try { File.Copy(templatePath, destDrw, true); }
            catch (Exception ex) { MessageBox.Show($"复制模板失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error); return; }

            // 尝试用 ReplaceReferencedDocument 更新工程图的引用（优先在打开的工程图中根据视图引用替换）
            try
            {
                var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                    System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");

                bool opened = false;
                bool preReplaced = false;
                bool replacedAny = false;
                try
                {
                    // 先尝试在文件层面直接替换（不打开工程图），类似属性卡片的 RenameAssociatedDrawing 工作流
                    try
                    {
                        var tplBase = Path.GetFileNameWithoutExtension(templatePath);
                        var tplDir = Path.GetDirectoryName(templatePath) ?? "";
                        var candidates = new List<string>()
                        {
                            Path.Combine(tplDir, tplBase + ".SLDPRT"),
                            Path.Combine(tplDir, tplBase + ".SLDASM"),
                            Path.Combine(tplDir, tplBase + ".sldprt"),
                            Path.Combine(tplDir, tplBase + ".sldasm")
                        };

                        var destDrwFull = Path.GetFullPath(destDrw);
                        var newFull = Path.GetFullPath(docPath);

                        _logService.Info($"尝试文件级替换（不打开工程图）：目标工程图={destDrwFull}, 新模型={newFull}");

                        foreach (var cand in candidates)
                        {
                            try
                            {
                                var fullOld = cand;
                                try { fullOld = Path.GetFullPath(cand); } catch { }
                                var oldName = Path.GetFileName(fullOld);

                                if (!File.Exists(fullOld) && string.IsNullOrEmpty(oldName))
                                {
                                    _logService.Info($"候选模型不存在: {cand}");
                                    continue;
                                }

                                // 若 new 模型已打开，提示或关闭
                                if (!EnsureCloseIfModelOpen(swApp, newFull))
                                {
                                    _logService.Info($"用户拒绝在文件级替换前关闭目标模型: {newFull}");
                                    continue;
                                }

                                bool replaced = false;

                                try
                                {
                                    if (File.Exists(fullOld))
                                    {
                                        replaced = swApp.ReplaceReferencedDocument(destDrwFull, fullOld, newFull);
                                        _logService.Info($"文件级替换尝试(绝对): {fullOld} -> {newFull} = {replaced}");
                                    }

                                    if (!replaced && !string.IsNullOrEmpty(oldName))
                                    {
                                        replaced = swApp.ReplaceReferencedDocument(destDrwFull, oldName, newFull);
                                        _logService.Info($"文件级替换尝试(文件名): {oldName} -> {newFull} = {replaced}");
                                    }
                                }
                                catch (Exception ex)
                                {
                                    _logService.Warn($"文件级替换异常: {ex.Message}");
                                }

                                if (replaced)
                                {
                                    preReplaced = true;
                                    replacedAny = true;
                                    _logService.Info($"文件级替换成功，后续将打开工程图以显示：{destDrwFull}");
                                    break;
                                }
                            }
                            catch { }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logService.Warn($"文件级替换阶段异常: {ex.Message}");
                    }

                    // 继续打开工程图以供查看和（如未替换）进行视图级替换
                    try
                    {
                        int openErrors = 0, openWarnings = 0;
                        var drwDoc = swApp.OpenDoc6(Path.GetFullPath(destDrw), (int)SolidWorks.Interop.swconst.swDocumentTypes_e.swDocDRAWING,
                            (int)SolidWorks.Interop.swconst.swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref openErrors, ref openWarnings);
                        if (drwDoc != null) opened = true;
                        else _logService.Warn($"OpenDoc6 返回 null, file={destDrw}, errors={openErrors}, warnings={openWarnings}");
                    }
                    catch (Exception ex) { _logService.Warn($"打开工程图失败: {ex.Message}"); }
                }
                catch (Exception ex) { _logService.Warn($"准备/打开工程图阶段失败: {ex.Message}"); }
                try
                {
                    // 获取当前活动文档，若是我们刚打开的工程图则解析视图的引用并替换为当前模型
                    var openedDoc = (SolidWorks.Interop.sldworks.ModelDoc2)swApp.ActiveDoc;
                    if (openedDoc != null && string.Equals(openedDoc.GetPathName(), destDrw, StringComparison.InvariantCultureIgnoreCase))
                    {
                        var drawing = openedDoc as SolidWorks.Interop.sldworks.DrawingDoc;
                        if (drawing != null)
                        {
                            var views = drawing.GetViews() as object[];
                            var viewRefItems = new System.Collections.Generic.List<ReplaceReferenceDialog.RefItem>();
                            if (views != null)
                            {
                                foreach (var v in views)
                                {
                                    try
                                    {
                                        var view = (SolidWorks.Interop.sldworks.View)v;
                                        var refName = view.GetReferencedModelName();
                                        if (string.IsNullOrEmpty(refName)) continue;
                                        // 若返回的是文件名则尝试与模板目录组合
                                        // 保存原始引用字符串（便于诊断）
                                        var rawRef = refName;
                                        if (!Path.IsPathRooted(refName))
                                            refName = Path.Combine(Path.GetDirectoryName(templatePath) ?? "", refName);

                                        // 生成候选全路径并选择第一个存在的作为显示引用
                                        string displayRef = refName;
                                        if (!Path.HasExtension(refName))
                                        {
                                            var cand1 = refName + ".sldprt";
                                            var cand2 = refName + ".sldasm";
                                            if (File.Exists(Path.GetFullPath(cand1))) displayRef = Path.GetFullPath(cand1);
                                            else if (File.Exists(Path.GetFullPath(cand2))) displayRef = Path.GetFullPath(cand2);
                                            else
                                            {
                                                try { displayRef = Path.GetFullPath(refName); } catch { }
                                            }
                                        }
                                        else { try { displayRef = Path.GetFullPath(refName); } catch { } }

                                        viewRefItems.Add(new ReplaceReferenceDialog.RefItem
                                        {
                                            Selected = false,
                                            ViewName = view.Name ?? "",
                                            Reference = displayRef,
                                            OriginalRef = rawRef
                                        });
                                    }
                                    catch { }
                                }
                            }

                            // 自动替换所有找到的引用（不弹窗）
                            if (viewRefItems.Count > 0)
                            {
                                try
                                {
                                    // 在调用 ReplaceReferencedDocument 前确保工程图为激活状态并给 SolidWorks 少量时间释放文件句柄
                                    try
                                    {
                                        swApp.ActivateDoc3(Path.GetFileName(destDrw), true, 0, 0);
                                        _logService.Info($"已激活工程图: {Path.GetFileName(destDrw)}");
                                    }
                                    catch (Exception ex) { _logService.Warn($"激活工程图失败: {ex.Message}"); }
                                    System.Threading.Thread.Sleep(300);

                                    // 选择第一个视图作为主视图（SolidWorks 要求选择主视图才能替换引用）
                                    try
                                    {
                                        var mainViews = drawing.GetViews() as object[];
                                        if (mainViews != null && mainViews.Length > 0)
                                        {
                                            var firstView = mainViews[0] as SolidWorks.Interop.sldworks.View;
                                            if (firstView != null)
                                            {
                                                ((dynamic)firstView).Select(true);  // true = append to selection, false = clear selection
                                                _logService.Info($"已选择主视图: {firstView.Name ?? "未命名视图"}");
                                                System.Threading.Thread.Sleep(100);
                                            }
                                        }
                                    }
                                    catch (Exception ex) { _logService.Warn($"选择主视图失败: {ex.Message}"); }

                                    var newModelFull = Path.GetFullPath(docPath);
                                    _logService.Info($"目标新模型路径: {newModelFull}, exists={File.Exists(newModelFull)}");

                                    foreach (var it in viewRefItems)
                                    {
                                        try
                                        {
                                            var oldPath = it.Reference;
                                            var rawRef = (it as ReplaceReferenceDialog.RefItem)?.OriginalRef ?? it.Reference;
                                            // 记录原始引用字符串
                                            _logService.Info($"视图 {it.ViewName}: GetReferencedModelName 原始值 = '{rawRef}'");
                                            if (!File.Exists(oldPath))
                                            {
                                                _logService.Warn($"旧模型不存在: {oldPath}");
                                                continue;
                                            }

                                            _logService.Info($"自动替换引用: {Path.GetFileName(oldPath)} -> {Path.GetFileName(newModelFull)}");
                                            _logService.Info($"  旧模型完整路径: {Path.GetFullPath(oldPath)}, exists={File.Exists(oldPath)}");

                                            // 尝试多种替换形式：绝对路径 -> 仅文件名 -> 相对路径
                                            var attemptOldFull = Path.GetFullPath(oldPath);
                                            var attemptOldName = Path.GetFileName(attemptOldFull);
                                            var destDrwFull = Path.GetFullPath(destDrw);

                                            bool replaced = false;

                                            // 尝试1：绝对路径
                                            try
                                            {
                                                replaced = swApp.ReplaceReferencedDocument(destDrwFull, attemptOldFull, newModelFull);
                                                _logService.Info($"尝试1-绝对路径: dest={Path.GetFileName(destDrwFull)}, old={Path.GetFileName(attemptOldFull)} -> new={Path.GetFileName(newModelFull)} = {replaced}");
                                            }
                                            catch (Exception ex) { _logService.Warn($"尝试1异常: {ex.Message}"); }

                                            // 尝试2：仅文件名
                                            if (!replaced && !string.Equals(attemptOldFull, attemptOldName, StringComparison.OrdinalIgnoreCase))
                                            {
                                                try
                                                {
                                                    replaced = swApp.ReplaceReferencedDocument(destDrwFull, attemptOldName, newModelFull);
                                                    _logService.Info($"尝试2-文件名: dest={Path.GetFileName(destDrwFull)}, old={Path.GetFileName(attemptOldName)} -> new={Path.GetFileName(newModelFull)} = {replaced}");
                                                }
                                                catch (Exception ex) { _logService.Warn($"尝试2异常: {ex.Message}"); }
                                            }

                                            // 注：.NET Framework 4.8 不支持相对路径计算，跳过此步骤

                                            if (replaced)
                                            {
                                                replacedAny = true;
                                                _logService.Info($"替换成功: {Path.GetFileName(oldPath)} -> {Path.GetFileName(newModelFull)}");
                                            }
                                        }
                                        catch (Exception ex) { _logService.Warn($"自动替换引用失败: {ex.Message}"); }
                                    }
                                }
                                catch (Exception ex) { _logService.Warn($"自动替换引用失败: {ex.Message}"); }
                            }
                        }
                    }
                }
                catch (Exception ex) { _logService.Warn($"解析打开的工程图视图失败: {ex.Message}"); }

                // 回退策略：如果未替换出结果，尝试用常见候选旧模型路径直接替换（使用绝对路径）
                if (!replacedAny)
                {
                    _logService.Info("自动替换失败，进入回退策略");
                    try
                    {
                        var docsAll = swApp.GetDocuments() as object[];
                        if (docsAll != null)
                        {
                            _logService.Info($"当前已打开文档(回退替换前): count={docsAll.Length}");
                            foreach (var d in docsAll)
                            {
                                try { var md = (SolidWorks.Interop.sldworks.ModelDoc2)d; _logService.Info($"  open: {md.GetPathName()}"); } catch { }
                            }
                        }
                    }
                    catch { }

                    var candidates = new List<string>();
                    var tplBase = Path.GetFileNameWithoutExtension(templatePath);
                    candidates.Add(Path.Combine(Path.GetDirectoryName(templatePath) ?? "", tplBase + ".SLDPRT"));
                    candidates.Add(Path.Combine(Path.GetDirectoryName(templatePath) ?? "", tplBase + ".SLDASM"));
                    candidates.Add(Path.Combine(Path.GetDirectoryName(templatePath) ?? "", tplBase + ".sldprt"));
                    candidates.Add(Path.Combine(Path.GetDirectoryName(templatePath) ?? "", tplBase + ".sldasm"));

                    _logService.Info($"候选旧模型路径: {string.Join(", ", candidates.Select(c => Path.GetFileName(c)))}");

                    foreach (var oldModel in candidates)
                    {
                        try
                        {
                            var fullOld = oldModel;
                            try { fullOld = Path.GetFullPath(oldModel); } catch { }

                            if (!File.Exists(fullOld))
                            {
                                _logService.Info($"候选模型不存在: {Path.GetFileName(fullOld)}");
                                continue;
                            }

                            _logService.Info($"尝试候选模型: {Path.GetFileName(fullOld)}");

                            // 不关闭目标模型，直接尝试替换
                            try { swApp.ActivateDoc3(Path.GetFileName(destDrw), true, 0, 0); } catch { }
                            System.Threading.Thread.Sleep(300);

                            // 选择第一个视图作为主视图（SolidWorks 要求选择主视图才能替换引用）
                            try
                            {
                                var backupDoc = (SolidWorks.Interop.sldworks.ModelDoc2)swApp.ActiveDoc;
                                if (backupDoc != null && string.Equals(backupDoc.GetPathName(), destDrw, StringComparison.InvariantCultureIgnoreCase))
                                {
                                    var backupDrawing = backupDoc as SolidWorks.Interop.sldworks.DrawingDoc;
                                    if (backupDrawing != null)
                                    {
                                        var backupViews = backupDrawing.GetViews() as object[];
                                        if (backupViews != null && backupViews.Length > 0)
                                        {
                                            var firstView = backupViews[0] as SolidWorks.Interop.sldworks.View;
                                            if (firstView != null)
                                            {
                                                ((dynamic)firstView).Select(true);
                                                _logService.Info($"回退策略-已选择主视图: {firstView.Name ?? "未命名视图"}");
                                                System.Threading.Thread.Sleep(100);
                                            }
                                        }
                                    }
                                }
                            }
                            catch (Exception ex) { _logService.Warn($"回退策略-选择主视图失败: {ex.Message}"); }

                            var newFull = Path.GetFullPath(docPath);
                            var destDrwFull = Path.GetFullPath(destDrw);
                            bool replaced = false;

                            // 尝试1：绝对路径
                            try
                            {
                                replaced = swApp.ReplaceReferencedDocument(destDrwFull, fullOld, newFull);
                                _logService.Info($"回退-绝对路径: {Path.GetFileName(fullOld)} -> {Path.GetFileName(newFull)} = {replaced}");
                            }
                            catch (Exception ex) { _logService.Warn($"回退-绝对路径异常: {ex.Message}"); }

                            // 尝试2：仅文件名
                            if (!replaced)
                            {
                                var oldName = Path.GetFileName(fullOld);
                                if (!string.IsNullOrEmpty(oldName))
                                {
                                    try
                                    {
                                        replaced = swApp.ReplaceReferencedDocument(destDrwFull, oldName, newFull);
                                        _logService.Info($"回退-文件名: {Path.GetFileName(oldName)} -> {Path.GetFileName(newFull)} = {replaced}");
                                    }
                                    catch (Exception ex) { _logService.Warn($"回退-文件名异常: {ex.Message}"); }
                                }
                            }

                            // 注：.NET Framework 4.8 不支持相对路径计算，跳过此步骤

                            if (replaced)
                            {
                                replacedAny = true;
                                _logService.Info($"回退替换成功: {Path.GetFileName(fullOld)} -> {Path.GetFileName(newFull)}");
                                break;
                            }
                        }
                        catch (Exception ex) { _logService.Warn($"ReplaceReferencedDocument 尝试失败: {ex.Message}"); }
                    }

                    if (!replacedAny)
                    {
                        _logService.Warn("所有回退策略均失败");
                    }
                }

                // 若打开并替换成功，则保存工程图并激活
                try
                {
                    var swModel = (SolidWorks.Interop.sldworks.ModelDoc2)swApp.ActiveDoc;
                    if (swModel != null && string.Equals(swModel.GetPathName(), destDrw, StringComparison.InvariantCultureIgnoreCase))
                    {
                        if (replacedAny)
                        {
                            try { swModel.Save(); } catch { }
                        }
                    }
                }
                catch { }

                // 只有在替换失败时才显示提示，否则不弹出提示
                if (!replacedAny)
                {
                    MessageBox.Show($"工程图模板已复制，但未能自动替换模型引用。\n\n目标工程图: {Path.GetFileName(destDrw)}\n当前模型: {Path.GetFileName(docPath)}\n\n请手动在工程图中替换引用。",
                        "引用替换失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"处理工程图模板失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"从模板创建工程图失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // 导出属性文本（调用 SWInteropPDM.dll，与 PLM 解析格式完全一致）
    private void OnExportProperties()
    {
        try
        {
            // 获取原生 SolidWorks COM 对象
            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                Marshal.GetActiveObject("SldWorks.Application");
            var swModel = (SolidWorks.Interop.sldworks.ModelDoc2)swApp.ActiveDoc;

            if (swModel == null)
            {
                MessageBox.Show("请先打开 SolidWorks 装配体", "提示");
                return;
            }

            // 调用已验证的 VB DLL，输出格式: ID&OldPath&NewPath&DrwCode
            var pdm = new SWInteropPDM.SWInteropPDM();
            var result = pdm.getPDMStructure(swModel);

            if (string.IsNullOrEmpty(result))
            {
                MessageBox.Show("未获取到装配体结构数据", "提示");
                return;
            }

            // 弹窗选择保存位置
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "导出属性文本",
                Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                DefaultExt = ".txt",
                FileName = $"{(string.IsNullOrEmpty(swModel.GetTitle()) ? "Assembly" : swModel.GetTitle())}结构.txt"
            };
            if (dlg.ShowDialog() != true) return;

            File.WriteAllText(dlg.FileName, result, Encoding.UTF8);

            MessageBox.Show($"属性文本已导出到:\n{dlg.FileName}", "导出成功",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Process.Start("notepad.exe", dlg.FileName);
        }
        catch (Exception ex)
        {
            _logService.Error($"导出属性文本失败: {ex}");
            MessageBox.Show($"导出失败: {ex.Message}", "错误");
        }
    }

    // 工程图工具（标注文字/公差编辑/粗糙度符号/技术要求）——单例窗口
    private void OnDrawingTool()
    {
        try
        {
            // 已有窗口打开 → 激活
            if (DrawingToolWindow.ActivateExisting())
            {
                _logService.Info("工程图工具: 窗口已打开，激活");
                return;
            }

            // 验证：必须有打开的文档
            var activeDoc = Application.Documents?.Active;
            if (activeDoc == null)
            {
                MessageBox.Show("请先打开一个 SolidWorks 文件", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 确保 WPF Application 已初始化
            EnsureWpfApplication();

            var dlg = new DrawingToolWindow(_plmApiService);
            try
            {
                var wpfApp = System.Windows.Application.Current;
                if (wpfApp != null)
                    dlg.Owner = wpfApp.Windows.OfType<System.Windows.Window>().FirstOrDefault();
            }
            catch { }

            _logService.Info("工程图工具: 打开窗口");
            dlg.Show();
        }
        catch (Exception ex)
        {
            _logService.Error($"工程图工具异常: {ex}");
            MessageBox.Show($"打开工程图工具失败:\n{ex.Message}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // 割槽类型：外沟槽 / 内沟槽 / 端面槽
    // Placeholder: confirm location for GrooveKind enum
    private enum GrooveKind { External, Internal, Face }

    /// <summary>割槽类型 → 匹配沟槽标准 Type 字段的关键字（见 Config/features/groove-standards.json）</summary>
    private static readonly Dictionary<GrooveKind, string[]> GrooveTypeKeywords = new()
    {
        [GrooveKind.External] = new[] { "outer" },  // 轴用（外圆柱面）→ 外沟槽
        [GrooveKind.Internal] = new[] { "inner" },  // 孔用（内孔壁）→ 内沟槽
        [GrooveKind.Face]     = new[] { "face" },   // 端面 → 端面槽
    };

    private static string GrooveKindTitle(GrooveKind kind) => kind switch
    {
        GrooveKind.External => "外沟槽",
        GrooveKind.Internal => "内沟槽",
        GrooveKind.Face     => "端面槽",
        _                   => "割槽",
    };

    /// <summary>按割槽类型过滤沟槽标准（保留顺序）</summary>
    private static List<GrooveFeatureService.GrooveStandard> FilterGrooveStandards(
        List<GrooveFeatureService.GrooveStandard> all, GrooveKind kind)
    {
        if (!GrooveTypeKeywords.TryGetValue(kind, out var keywords) || keywords == null)
            return all;
        return all.Where(s => keywords.Any(k =>
            !string.IsNullOrEmpty(s.Type) && s.Type.ToLowerInvariant().Contains(k))).ToList();
    }

    // 割槽（外沟槽 / 内沟槽 / 端面槽，按类型过滤沟槽标准后打开参数对话框）
    private void OnGrooveFeature(GrooveKind kind)
    {
        try
        {
            // 验证：必须有打开的文档
            var activeDoc = Application.Documents?.Active;
            if (activeDoc == null)
            {
                MessageBox.Show("请先打开一个 SolidWorks 零件或装配体文件", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var standards = _grooveService.LoadStandards();
            if (standards.Count == 0)
            {
                MessageBox.Show("未加载到沟槽标准，请检查 Config/features/groove-standards.json",
                    "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var filtered = FilterGrooveStandards(standards, kind);
            if (filtered.Count == 0)
            {
                // 对于端面槽（Face），允许无标准并仍然打开参数对话框（使用内置 O 型圈 和 自定义 选项）
                if (kind != GrooveKind.Face)
                {
                    MessageBox.Show(
                        $"「{GrooveKindTitle(kind)}」暂无可用沟槽标准，\n" +
                        "请在 Config/features/groove-standards.json 中为该类型添加标准。",
                        "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                // 若为端面槽，继续并传入空 filtered（对话框会在顶部提供 O 型圈/自定义）
            }

            // 在打开对话框前检测选中的圆柱面，提取几何数据
            var faceInfo = _grooveService.TryDetectSelectedCylinderFace();

            // 确保 WPF Application 已初始化
            EnsureWpfApplication();

            var dlg = PropertyEditorWindow.BuildGrooveDialog(
                _grooveService, filtered, faceInfo,
                title: $"{GrooveKindTitle(kind)} — 沟槽参数",
                grooveKind: kind.ToString());
            try
            {
                var wpfApp = System.Windows.Application.Current;
                if (wpfApp != null)
                    dlg.Owner = wpfApp.Windows.OfType<System.Windows.Window>().FirstOrDefault();
            }
            catch { }

            _logService.Info($"{GrooveKindTitle(kind)}: 打开参数对话框（{filtered.Count} 个标准）");
            dlg.ShowDialog();
        }
        catch (Exception ex)
        {
            _logService.Error($"{GrooveKindTitle(kind)}异常: {ex}");
            MessageBox.Show($"{GrooveKindTitle(kind)}功能异常:\n{ex.Message}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // 键槽（轴键槽/孔键槽，按 GB/T 1096 查表后打开参数对话框）
    private void OnKeywayFeature(bool isShaft)
    {
        try
        {
            // 验证：必须有打开的文档
            var activeDoc = Application.Documents?.Active;
            if (activeDoc == null)
            {
                MessageBox.Show("请先打开一个 SolidWorks 零件文件", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 确保 WPF Application 已初始化
            EnsureWpfApplication();

            // 在打开对话框前检测选中的圆柱面
            var faceInfo = _keywayService.TryDetectSelectedCylinderFace();
            double diameter = faceInfo?.DiameterMm ?? 0;
            // 如果检测到圆柱面且类型不匹配，提示但不阻止
            if (faceInfo != null)
            {
                if (isShaft && faceInfo.IsInner)
                {
                    var ans = MessageBox.Show(
                        "当前选中的看起来是内圆柱面（孔），但您点击的是【轴键槽】。\n是否继续？（若选错，请点“否”并选择外圆柱面后重新点击孔键槽）",
                        "面类型不匹配", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (ans != MessageBoxResult.Yes) return;
                }
                else if (!isShaft && !faceInfo.IsInner)
                {
                    var ans = MessageBox.Show(
                        "当前选中的看起来是外圆柱面（轴），但您点击的是【孔键槽】。\n是否继续？",
                        "面类型不匹配", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (ans != MessageBoxResult.Yes) return;
                }
            }

            // 查表
            KeywayFeatureService.KeywayDimensions dim = null;
            if (diameter > 0) dim = _keywayService.Lookup(diameter, isShaft);
            if (dim == null)
            {
                // 默认值（适用于直径 ~20mm 的轴/孔）
                dim = new KeywayFeatureService.KeywayDimensions
                {
                    KeyWidth = 6,
                    KeyHeight = 6,
                    GrooveDepth = isShaft ? 3.5 : 2.8,
                    KeyLength = Math.Round(Math.Max(diameter, 20) * 1.5, 1),
                    StandardLabel = "默认尺寸（请按需修改）"
                };
            }

            string kindTitle = isShaft ? "轴键槽" : "孔键槽";
            var dlg = PropertyEditorWindow.BuildKeywayDialog(
                _keywayService, dim, faceInfo, isShaft,
                title: $"{kindTitle} — 键槽参数");

            try
            {
                var wpfApp = System.Windows.Application.Current;
                if (wpfApp != null)
                    dlg.Owner = wpfApp.Windows.OfType<System.Windows.Window>().FirstOrDefault();
            }
            catch { }

            _logService.Info($"{kindTitle}: 打开参数对话框 (d={diameter:F2})");
            dlg.ShowDialog();
        }
        catch (Exception ex)
        {
            string kindTitle = isShaft ? "轴键槽" : "孔键槽";
            _logService.Error($"{kindTitle}异常: {ex}");
            MessageBox.Show($"{kindTitle}功能异常:\n{ex.Message}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion
}
