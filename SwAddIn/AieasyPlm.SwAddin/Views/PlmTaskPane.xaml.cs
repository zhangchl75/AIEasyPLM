using AieasyPlm.SwAddin.Core.Converters;
using AieasyPlm.SwAddin.Core.Models;
using AieasyPlm.SwAddin.Core.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xarial.XCad.Base.Attributes;
using Xarial.XCad.SolidWorks;
using Button = System.Windows.Controls.Button;

namespace AieasyPlm.SwAddin.Views;

[Title("AIEasyPLM")]
public partial class PlmTaskPane : UserControl, INotifyPropertyChanged
{
    private readonly AuthService _auth;
    private readonly PlmApiService _api;
    private readonly SwDocumentService _swDoc;
    private readonly SyncService _sync;
    private readonly ConfigService _config;
    private readonly LogService _log;
    private readonly ISwApplication _swApp;

    private readonly ObservableCollection<ChatMessageItem> _chatMessages = new();
    private readonly DispatcherTimer _statusTimer;
    private string _activeTab = "Assembly";

    // PLM 对象信息（在当前文档中查询到的）
    private PlmDocInfo? _docInfo;
    private PlmPartInfo? _partInfo;
    // 生命周期状态中文映射（从 ADIC API 加载）
    private Dictionary<string, string> _stateNames = new(StringComparer.OrdinalIgnoreCase);
    // 文档库拖拽
    private Point _docLibDragStart;
    private PlmDocInfo? _dragTarget;
    private string? _dragDownloadDir;
    // DDTP 图标缓存 (后缀 → ImageSource)
    private readonly Dictionary<string, ImageSource> _ddtpIconCache = new(StringComparer.OrdinalIgnoreCase);

    public PlmTaskPane() : this(
        SwServices.Auth, SwServices.Api, SwServices.SwDoc,
        SwServices.Sync, SwServices.Config, SwServices.Log, SwServices.SwApp)
    { }

    public PlmTaskPane(
        AuthService auth, PlmApiService api, SwDocumentService swDoc,
        SyncService sync, ConfigService config, LogService log,
        ISwApplication swApp)
    {
        _auth = auth;
        _api = api;
        _swDoc = swDoc;
        _sync = sync;
        _config = config;
        _log = log;
        _swApp = swApp;

        try
        {
            _log.Info("PlmTaskPane: InitializeComponent...");
            InitializeComponent();
            _log.Info("PlmTaskPane: InitializeComponent OK");

            _log.Info("PlmTaskPane: DataContext...");
            DataContext = this;
            _log.Info("PlmTaskPane: DataContext OK");

            _log.Info("PlmTaskPane: ItemsSource...");
            ChatMessages.ItemsSource = _chatMessages;
            _log.Info("PlmTaskPane: ItemsSource OK");

            _log.Info("PlmTaskPane: events...");
            _auth.LoginStateChanged += OnLoginStateChanged;
            _sync.QueueChanged += OnQueueChanged;
            _sync.OnlineStateChanged += OnOnlineStateChanged;
            _log.Info("PlmTaskPane: events OK");

            _log.Info("PlmTaskPane: UpdateStatusBar...");
            UpdateStatusBar();
            _log.Info("PlmTaskPane: UpdateStatusBar OK");

            _log.Info("PlmTaskPane: HighlightActiveTab...");
            HighlightActiveTab();
            _log.Info("PlmTaskPane: HighlightActiveTab OK");

            Loaded += (s, e) =>
            {
                try { _log.Info("PlmTaskPane: Loaded -> RefreshDocumentInfo"); RefreshDocumentInfo(); }
                catch (Exception ex) { _log.Error($"Loaded RefreshDocumentInfo 异常: {ex}"); }
                // 预加载生命周期状态中文名（fire-and-forget，Assembly tab 也会 await）
                _ = LoadStateNamesAsync();
            };

            try
            {
                _swApp.Documents.DocumentActivated += (doc) =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            if (_activeTab == "Assembly") RefreshDocumentInfo();
                        }
                        catch (Exception ex) { _log.Error($"文档切换刷新失败: {ex.Message}"); }
                    }));
                };
            }
            catch { _log.Info("PlmTaskPane: DocumentActivated 注册失败（xCAD版本差异）"); }

            _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _statusTimer.Tick += async (s, e) =>
            {
                try
                {
                    var isOnline = await _api.PingAsync();
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            if (_auth.IsLoggedIn && isOnline)
                            {
                                StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
                                StatusText.Text = "已连接";
                            }
                            else if (isOnline)
                            {
                                StatusDot.Fill = new SolidColorBrush(Colors.Orange);
                                StatusText.Text = "未登录";
                            }
                            else
                            {
                                StatusDot.Fill = new SolidColorBrush(Colors.Red);
                                StatusText.Text = "离线";
                            }
                        }
                        catch { }
                    }));
                }
                catch { }
            };
            _statusTimer.Start();

            _log.Info("PlmTaskPane: 构造完成");
        }
        catch (Exception ex)
        {
            _log.Error($"PlmTaskPane 构造崩溃: {ex}");
            throw;
        }
    }

    #region Tab 切换

    public void ShowLoginTab() => SwitchTab("Login");
    public void ShowAssemblyTab() => SwitchTab("Assembly");

    private async void SwitchTab(string tag)
    {
        LoginPanel.Visibility = Visibility.Collapsed;
        AssemblyPanel.Visibility = Visibility.Collapsed;
        WorkspacePanel.Visibility = Visibility.Collapsed;
        DocLibPanel.Visibility = Visibility.Collapsed;
        AiChatPanel.Visibility = Visibility.Collapsed;

        _activeTab = tag;

        switch (tag)
        {
            case "Login":
                LoginPanel.Visibility = Visibility.Visible;
                LoginServerUrl.Text = _config.Settings.PlmServer.BaseUrl;
                break;
            case "Assembly":
                AssemblyPanel.Visibility = Visibility.Visible;
                await LoadStateNamesAsync();
                RefreshDocumentInfo();
                break;
            case "Workspace":
                WorkspacePanel.Visibility = Visibility.Visible;
                _ = LoadWorkspaceTreeAsync();
                UpdateSyncStatus();
                break;
            case "DocLib":
                DocLibPanel.Visibility = Visibility.Visible;
                _ = LoadDocLibTreeAsync();
                break;
            case "AiChat":
                AiChatPanel.Visibility = Visibility.Visible;
                break;
        }

        HighlightActiveTab();
    }

    private void HighlightActiveTab()
    {
        var buttons = new[] { TabAssembly, TabWorkspace, TabDocLib, TabAi };
        foreach (var btn in buttons) btn.Style = (Style)FindResource("TabButtonStyle");

        Button activeBtn = _activeTab switch
        {
            "Assembly" => TabAssembly, "Workspace" => TabWorkspace,
            "DocLib" => TabDocLib, "AiChat" => TabAi,
            _ => TabAssembly
        };
        activeBtn.Style = (Style)FindResource("TabButtonActiveStyle");
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tag) SwitchTab(tag);
    }

    #endregion

    #region 状态栏

    private void UpdateStatusBar()
    {
        if (_auth.IsLoggedIn)
        {
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
            StatusText.Text = "已连接";
            UserText.Text = _auth.CurrentDisplayName;
            CreateDocBtn.IsEnabled = true;
            UpdateOperationButtons();
        }
        else
        {
            StatusDot.Fill = new SolidColorBrush(Colors.Gray);
            StatusText.Text = "未登录";
            UserText.Text = "";
            CreateDocBtn.IsEnabled = false;
            CheckInBtn.IsEnabled = false;
            CheckOutBtn.IsEnabled = false;
            UndoCheckOutBtn.IsEnabled = false;
        }
    }

    /// <summary>根据 PLM 检出状态启用/禁用操作按钮</summary>
    private void UpdateOperationButtons()
    {
        // 创建文档：仅在 PLM 中不存在该文档时才允许创建
        CreateDocBtn.IsEnabled = _auth.IsLoggedIn && _docInfo == null;

        // 检入/检出/撤销检出：需要已存在 PLM 对象
        var hasDoc = _docInfo != null;
        var hasPart = _partInfo != null;
        var anyExists = hasDoc || hasPart;

        // 检出状态: false=检入, true=检出
        var docCheckedOut = _docInfo?.CheckoutStatus == true;
        var partCheckedOut = _partInfo?.CheckoutStatus == true;
        var anyCheckedOut = docCheckedOut || partCheckedOut;

        CheckInBtn.IsEnabled = anyExists && anyCheckedOut;
        CheckOutBtn.IsEnabled = anyExists && !anyCheckedOut;
        UndoCheckOutBtn.IsEnabled = anyExists && anyCheckedOut;
    }

    private void OnLoginStateChanged(bool loggedIn) => UpdateStatusBar();
    private void OnOnlineStateChanged(bool online) => UpdateStatusBar();

    #endregion

    #region 登录

    private async void OnLoginClick(object sender, RoutedEventArgs e)
    {
        // 已登录时提示是否重新登录
        if (_auth.IsLoggedIn)
        {
            var reLogin = MessageBox.Show(
                "当前已登录，是否重新登录？\n\n重新登录将替换当前登录会话。",
                "重新登录", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (reLogin != MessageBoxResult.Yes)
                return;
        }

        LoginStatus.Text = "登录中...";
        var account = LoginAccount.Text.Trim();
        var password = LoginPassword.Password;

        if (string.IsNullOrEmpty(account) || string.IsNullOrEmpty(password))
        {
            LoginStatus.Text = "请输入账号和密码";
            return;
        }

        var baseUrl = LoginServerUrl.Text.Trim();
        if (!string.IsNullOrEmpty(baseUrl))
        {
            _config.Settings.PlmServer.BaseUrl = baseUrl;
            _config.SaveSettings();
        }

        var (result, error) = await _auth.LoginAsync(account, password);
        if (result != null)
        {
            LoginStatus.Text = "登录成功";
            SwitchTab("Assembly");
        }
        else
        {
            LoginStatus.Text = error ?? "登录失败，请检查账号密码和服务器地址";
        }
    }

    #endregion

    #region 文档信息

    private async void RefreshDocumentInfo()
    {
        var doc = _swDoc.GetActiveDocument();
        if (doc == null)
        {
            DocName.Text = "(未打开文档)";
            DocPath.Text = ""; DocType.Text = ""; DocStats.Text = ""; DocProps.Text = "";
            ClearPlmInfo();
            return;
        }
        DocName.Text = doc.Title;
        DocPath.Text = doc.Path ?? "";
        DocType.Text = doc.Type;
        DocStats.Text = doc.IsAssembly ? "(装配体)" : "";
        var props = _swDoc.GetCustomProperties();
        var propTexts = props.Take(5).Select(kv => $"{kv.Key}: {kv.Value}");
        DocProps.Text = string.Join(" | ", propTexts);

        // 异步加载 PLM 状态
        _ = LoadPlmStatusAsync(doc.Title);
    }

    /// <summary>从 ADIC 加载生命周期状态中文名映射（与产品库模块一致）</summary>
    private async Task LoadStateNamesAsync()
    {
        if (_stateNames.Count > 0) return; // 已加载
        try
        {
            var items = await _api.GetDicsByClassAsync("生命周期状态");
            _log.Info($"LoadStateNamesAsync: 获取到 {(items?.Count ?? 0)} 个生命周期状态");
            if (items != null && items.Count > 0)
            {
                _stateNames.Clear();
                foreach (var item in items)
                {
                    if (!string.IsNullOrEmpty(item.DicCode))
                    {
                        _stateNames[item.DicCode] = item.DicName ?? item.DicCode;
                        _log.Info($"  状态: {item.DicCode} → {item.DicName}");
                    }
                }
            }
            else
            {
                // 重试：清除计数标记，下次可重新加载
                _log.Warn("LoadStateNamesAsync: 未获取到生命周期状态数据，将在下次重试");
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"加载生命周期状态失败: {ex.Message}");
        }
    }

    private void ClearPlmInfo()
    {
        _docInfo = null; _partInfo = null;
        DocInfoNone.Visibility = Visibility.Visible;
        DocInfoGrid.Visibility = Visibility.Collapsed;
        PartInfoNone.Visibility = Visibility.Visible;
        PartInfoGrid.Visibility = Visibility.Collapsed;
        UpdateOperationButtons();
    }

    /// <summary>按当前文档文件名查询 PLM 中的文档和零部件信息</summary>
    private async Task LoadPlmStatusAsync(string fileName)
    {
        if (!_auth.IsLoggedIn) return;

        try
        {
            OpStatusText.Text = "正在查询 PLM 状态...";

            // 确保状态字典已加载（如果之前加载失败则重试）
            if (_stateNames.Count == 0)
                await LoadStateNamesAsync();

            // Step 1: 查询 PDDFL 文档
            _docInfo = await _api.GetDocInfoByFileNameAsync(fileName);
            if (_docInfo != null)
            {
                DocInfoNone.Visibility = Visibility.Collapsed;
                DocInfoGrid.Visibility = Visibility.Visible;
                DocCode.Text = _docInfo.FileNo ?? "-";
                DocName2.Text = _docInfo.FileName ?? "-";
                DocVersion.Text = _docInfo.LastVersion ?? "-";
                DocCheckout.Text = _docInfo.CheckoutStatus == true ? "🔴 检出" : "🟢 检入";
                DocCheckout.Foreground = _docInfo.CheckoutStatus == true
                    ? new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26))
                    : new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A));
                var docStateRaw = _docInfo.State;
                if (!string.IsNullOrEmpty(docStateRaw) && _stateNames.TryGetValue(docStateRaw, out var stateCn))
                    DocState.Text = stateCn;
                else
                {
                    DocState.Text = docStateRaw ?? "-";
                    if (!string.IsNullOrEmpty(docStateRaw))
                        _log.Info($"DocState 未匹配: raw={docStateRaw}, 字典中有 {_stateNames.Count} 条: [{string.Join(", ", _stateNames.Take(5).Select(kv => $"{kv.Key}={kv.Value}"))}...]");
                }
                DocCreator.Text = _docInfo.Creator ?? "-";
                DocCreateDate.Text = _docInfo.CreateDate?.Split('T')[0] ?? "-";

                // Step 2: 查询关联的零部件
                var parts = await _api.GetPartsByDocIdAsync(_docInfo.Id);
                _partInfo = (parts != null && parts.Count > 0) ? parts[0] : null;

                // 如果直接查零部件没找到，尝试按无后缀名查询 PDMAT
                if (_partInfo == null)
                {
                    var code = Path.GetFileNameWithoutExtension(fileName);
                    _partInfo = await _api.GetPartInfoByCodeAsync(code);
                }
            }
            else
            {
                DocInfoNone.Visibility = Visibility.Visible;
                DocInfoGrid.Visibility = Visibility.Collapsed;

                // 没有文档时，尝试按编号直接查零部件
                var code = Path.GetFileNameWithoutExtension(fileName);
                _partInfo = await _api.GetPartInfoByCodeAsync(code);
            }

            // 显示零部件信息
            if (_partInfo != null)
            {
                PartInfoNone.Visibility = Visibility.Collapsed;
                PartInfoGrid.Visibility = Visibility.Visible;
                PartCode.Text = _partInfo.ICode ?? "-";
                PartName.Text = _partInfo.IName ?? "-";
                PartVersion.Text = _partInfo.LastVersion ?? "-";
                PartCheckout.Text = _partInfo.CheckoutStatus == true ? "🔴 检出" : "🟢 检入";
                PartCheckout.Foreground = _partInfo.CheckoutStatus == true
                    ? new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26))
                    : new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A));
                PartState.Text = (_partInfo.State != null && _stateNames.TryGetValue(_partInfo.State, out var ps)) ? ps : (_partInfo.State ?? "-");
                PartCreator.Text = _partInfo.Creator ?? "-";
                PartCreateDate.Text = _partInfo.CreateDate?.Split('T')[0] ?? "-";
            }
            else
            {
                PartInfoNone.Visibility = Visibility.Visible;
                PartInfoGrid.Visibility = Visibility.Collapsed;
            }

            OpStatusText.Text = "就绪";
            UpdateOperationButtons();
        }
        catch (Exception ex)
        {
            _log.Error($"加载 PLM 状态失败: {ex.Message}");
            OpStatusText.Text = $"查询失败: {ex.Message}";
        }
    }

    #endregion

    #region PLM 操作（创建文档 / 检入 / 检出 / 撤销检出）

    /// <summary>创建文档：先弹窗选择工作位置（PDDIR 目录树），然后上传文件创建 PDDFL</summary>
    private async void OnCreateDocClick(object sender, RoutedEventArgs e)
    {
        var doc = _swDoc.GetActiveDocument();
        if (doc == null)
        {
            OpStatusText.Text = "请先打开 SolidWorks 文档";
            return;
        }

        var filePath = doc.Path;
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
        {
            OpStatusText.Text = "请先保存当前文档";
            return;
        }

        // 如果已存在 PLM 文档，提示
        if (_docInfo != null)
        {
            var overwrite = MessageBox.Show(
                $"文档 \"{doc.Title}\" 已在 PLM 中存在（编号：{_docInfo.FileNo}）。\n\n是否仍要创建新文档？",
                "文档已存在", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (overwrite != MessageBoxResult.Yes) return;
        }

        // Step 1: 弹出 PDDIR 目录树选择对话框
        var dirDialog = new SelectDirectoryDialog(_api);
        try { dirDialog.Owner = Application.Current?.MainWindow; } catch { }
        var result = dirDialog.ShowDialog();
        if (result != true || dirDialog.SelectedDirectory == null)
            return;

        var pddirId = dirDialog.SelectedDirectory.Id;
        var dirName = dirDialog.SelectedDirectory.DirName;
        var dirCode = dirDialog.SelectedDirectory.DirCode;

        // Step 2: 先保存 SW 文档（确保最新内容写入磁盘）
        try
        {
            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
            var swModel = (SolidWorks.Interop.sldworks.ModelDoc2)swApp.ActiveDoc;
            if (swModel != null)
            {
                int saveErrors = 0, saveWarnings = 0;
                swModel.Save3((int)SolidWorks.Interop.swconst.swSaveAsOptions_e.swSaveAsOptions_Silent, ref saveErrors, ref saveWarnings);
            }
        }
        catch (Exception ex) { _log.Warn($"保存文档失败: {ex.Message}"); }

        // Step 3: 上传文件并创建 PDDFL 记录
        CreateDocBtn.IsEnabled = false;
        CreateDocBtn.Content = "⏳ 创建中...";
        OpStatusText.Text = $"正在上传 {doc.Title} 到 {dirName} ...";

        try
        {
            // 自动导入 SW 文件属性（ASYS AllowImportFileAttr=1 时，按 PDCNT DocAttr 映射）
            Dictionary<string, string>? extraProps = null;
            try
            {
                var allowImport = await _api.GetAsysValueAsync("AllowImportFileAttr");
                _log.Info($"创建文档 AllowImportFileAttr={allowImport ?? "null"}");
                if (allowImport == "1")
                {
                    var ext = Path.GetExtension(filePath).TrimStart('.').ToUpper();
                    var pdcntCols = await _api.GetPdcntColumnsAsync(ext);
                    _log.Info($"PDCNT 查询: ext={ext}, 返回{(pdcntCols?.Count ?? 0)}条");
                    if (pdcntCols != null && pdcntCols.Count > 0)
                    {
                        var swProps = _swDoc.OpenSilentAndReadProperties(filePath);
                        _log.Info($"SW属性: {swProps.Count}项, keys=[{string.Join(",", swProps.Keys.Take(10))}]");
                        if (swProps.Count > 0)
                        {
                            extraProps = new Dictionary<string, string>();
                            foreach (var col in pdcntCols)
                            {
                                if (string.IsNullOrEmpty(col.FileAttr) || string.IsNullOrEmpty(col.DocAttr)) continue;
                                if (swProps.TryGetValue(col.FileAttr, out var val) && !string.IsNullOrEmpty(val))
                                {
                                    extraProps[col.DocAttr] = val;
                                    _log.Info($"  PDCNT映射: SW[{col.FileAttr}]=\"{val}\" → PDDFL[{col.DocAttr}]");
                                }
                                else
                                {
                                    _log.Info($"  跳过映射: SW[{col.FileAttr}] 未在文件属性中找到 (DocAttr={col.DocAttr})");
                                }
                            }
                            _log.Info($"PDCNT 属性映射完成: {extraProps.Count}个字段");
                        }
                    }
                }
            }
            catch (Exception ex) { _log.Warn($"自动导入属性失败: {ex.Message}"); }

            var createResult = await _api.CreateDocWithFileAsync(filePath, pddirId, dirCode, _auth.CurrentAccount, extraProps);
            if (createResult.Success)
            {
                OpStatusText.Text = $"✅ 文档创建成功：{doc.Title} → {dirName}";
                _ = LoadPlmStatusAsync(doc.Title);

                // 检查同目录是否存在同名工程图（.slddrw），自动创建工程图文档
                var baseName = Path.GetFileNameWithoutExtension(filePath);
                var dirPath = Path.GetDirectoryName(filePath) ?? "";
                var drawingPath = Path.Combine(dirPath, baseName + ".slddrw");
                if (File.Exists(drawingPath))
                {
                    OpStatusText.Text = $"正在创建关联工程图: {baseName}.slddrw ...";
                    // 工程图不导入属性（与前端一致，.slddrw 除外）
                    var drwResult = await _api.CreateDocWithFileAsync(drawingPath, pddirId, dirCode, _auth.CurrentAccount, null);
                    if (drwResult.Success)
                    {
                        OpStatusText.Text = $"✅ 文档 + 工程图创建成功：{doc.Title} → {dirName}";
                        _log.Info($"自动创建工程图文档: {drawingPath}");
                    }
                    else
                    {
                        _log.Warn($"自动创建工程图文档失败: {drwResult.Error}");
                    }
                }
            }
            else
            {
                var errMsg = createResult.Error ?? "未知错误";
                _log.Error($"创建文档失败: {errMsg}");
                OpStatusText.Text = $"创建失败: {errMsg}";
                MessageBox.Show($"创建文档失败\n\n{errMsg}\n\n请检查：\n• PLM 服务器是否运行\n• 文件是否已存在\n• 文件扩展名是否在 DDTP 中已配置",
                    "创建失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            _log.Error($"创建文档异常: {ex}");
            OpStatusText.Text = $"创建失败: {ex.Message}";
        }
        finally
        {
            CreateDocBtn.IsEnabled = _auth.IsLoggedIn;
            CreateDocBtn.Content = "📄 创建文档";
        }
    }

    /// <summary>检入</summary>
    private async void OnCheckInClick(object sender, RoutedEventArgs e)
    {
        var (ddfLIDS, dmatPIDS) = BuildOperationIds();
        if (ddfLIDS.Count == 0 && dmatPIDS.Count == 0)
        {
            OpStatusText.Text = "未找到可检入的 PLM 对象";
            return;
        }

        var confirm = MessageBox.Show(
            $"确认检入？\n文档: {ddfLIDS.Count} 个，零部件: {dmatPIDS.Count} 个",
            "检入确认", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.OK) return;

        CheckInBtn.IsEnabled = false;
        CheckInBtn.Content = "⏳ ...";
        OpStatusText.Text = "正在检入...";

        try
        {
            var success = await _api.CheckInAsync(ddfLIDS, dmatPIDS);
            if (success)
            {
                OpStatusText.Text = "✅ 检入成功";
                await LoadPlmStatusAsync(DocName.Text);
            }
            else
            {
                OpStatusText.Text = "检入失败";
            }
        }
        catch (Exception ex)
        {
            _log.Error($"检入异常: {ex}");
            OpStatusText.Text = $"检入失败: {ex.Message}";
        }
        finally
        {
            CheckInBtn.Content = "🔓 检入";
            UpdateOperationButtons();
        }
    }

    /// <summary>检出</summary>
    private async void OnCheckOutClick(object sender, RoutedEventArgs e)
    {
        var (ddfLIDS, dmatPIDS) = BuildOperationIds();
        if (ddfLIDS.Count == 0 && dmatPIDS.Count == 0)
        {
            OpStatusText.Text = "未找到可检出的 PLM 对象";
            return;
        }

        var confirm = MessageBox.Show(
            $"确认检出？\n文档: {ddfLIDS.Count} 个，零部件: {dmatPIDS.Count} 个",
            "检出确认", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.OK) return;

        CheckOutBtn.IsEnabled = false;
        CheckOutBtn.Content = "⏳ ...";
        OpStatusText.Text = "正在检出...";

        try
        {
            var success = await _api.CheckOutAsync(ddfLIDS, dmatPIDS);
            if (success)
            {
                OpStatusText.Text = "✅ 检出成功";
                await LoadPlmStatusAsync(DocName.Text);
            }
            else
            {
                OpStatusText.Text = "检出失败";
            }
        }
        catch (Exception ex)
        {
            _log.Error($"检出异常: {ex}");
            OpStatusText.Text = $"检出失败: {ex.Message}";
        }
        finally
        {
            CheckOutBtn.Content = "🔒 检出";
            UpdateOperationButtons();
        }
    }

    /// <summary>撤销检出</summary>
    private async void OnUndoCheckOutClick(object sender, RoutedEventArgs e)
    {
        var (ddfLIDS, dmatPIDS) = BuildOperationIds();
        if (ddfLIDS.Count == 0 && dmatPIDS.Count == 0)
        {
            OpStatusText.Text = "未找到可撤销检出的 PLM 对象";
            return;
        }

        var confirm = MessageBox.Show(
            $"确认撤销检出？此操作将丢弃检出后的所有修改。\n文档: {ddfLIDS.Count} 个，零部件: {dmatPIDS.Count} 个",
            "撤销检出确认", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.OK) return;

        UndoCheckOutBtn.IsEnabled = false;
        UndoCheckOutBtn.Content = "⏳ ...";
        OpStatusText.Text = "正在撤销检出...";

        try
        {
            var success = await _api.CancelCheckOutAsync(ddfLIDS, dmatPIDS);
            if (success)
            {
                OpStatusText.Text = "✅ 撤销检出成功";
                await LoadPlmStatusAsync(DocName.Text);
            }
            else
            {
                OpStatusText.Text = "撤销检出失败";
            }
        }
        catch (Exception ex)
        {
            _log.Error($"撤销检出异常: {ex}");
            OpStatusText.Text = $"撤销检出失败: {ex.Message}";
        }
        finally
        {
            UndoCheckOutBtn.Content = "↩ 撤销检出";
            UpdateOperationButtons();
        }
    }

    /// <summary>构建检入/检出/撤销检出操作所需的 ID 列表</summary>
    private (List<int> ddfLIDS, List<int> dmatPIDS) BuildOperationIds()
    {
        var ddfLIDS = new List<int>();
        var dmatPIDS = new List<int>();

        if (_docInfo != null) ddfLIDS.Add(_docInfo.Id);
        if (_partInfo != null) dmatPIDS.Add(_partInfo.Id);

        return (ddfLIDS, dmatPIDS);
    }

    #endregion

    #region 工作区

    private List<WorkspaceInfo> _workspaces = new();
    private int? _activeWorkspaceId;

    /// <summary>加载工作区树：一级工作区名称，二级磁盘文件列表</summary>
    private async Task LoadWorkspaceTreeAsync()
    {
        try
        {
            WorkspaceTree.Items.Clear();
            _workspaces.Clear();
            _activeWorkspaceId = null;

            if (!_auth.IsLoggedIn)
            {
                WorkspaceInfo.Text = "请先登录";
                return;
            }

            var workspaces = await _api.GetWorkspacesAsync();
            if (workspaces == null || workspaces.Count == 0)
            {
                WorkspaceInfo.Text = "无工作区";
                return;
            }

            _workspaces = workspaces;
            WorkspaceInfo.Text = $"共 {workspaces.Count} 个工作区";

            // 确保 DDTP 图标已加载（与文档库页签共用缓存）
            await EnsureDdtpIconsLoadedAsync();

            // 获取当前 SW 文档路径，用于自动匹配
            string? currentDocPath = null;
            try
            {
                var doc = _swDoc.GetActiveDocument();
                currentDocPath = doc?.Path;
            }
            catch { }

            foreach (var ws in workspaces)
            {
                // 一级节点：工作区名称
                var wsNode = new TreeViewItem
                {
                    Header = $"📂 {ws.WorkName ?? ws.Id.ToString()}",
                    Tag = ws,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    IsExpanded = false
                };

                // 加载二级节点：磁盘文件列表
                var files = await _api.GetWorkspaceFilesAsync(ws.Id);
                if (files != null)
                {
                    foreach (var f in files)
                    {
                        var fileNode = new TreeViewItem
                        {
                            Header = BuildWorkspaceFileHeader(f),
                            Tag = new WorkspaceFileTag { Workspace = ws, File = f },
                            FontSize = 11,
                            ToolTip = f.Type == "file"
                                ? $"{f.Name}\n大小: {FormatFileSize(f.Size)}\n修改: {f.LastWrite}"
                                : f.Name
                        };
                        wsNode.Items.Add(fileNode);
                    }
                }

                WorkspaceTree.Items.Add(wsNode);

                // 自动匹配：当前文档路径在工作区磁盘目录下 → 自动选中
                if (!string.IsNullOrEmpty(currentDocPath) && !string.IsNullOrEmpty(ws.WorkDir))
                {
                    var workFolder = System.IO.Path.Combine(ws.WorkDir, ws.Id.ToString());
                    if (currentDocPath.StartsWith(workFolder, StringComparison.OrdinalIgnoreCase))
                    {
                        _activeWorkspaceId = ws.Id;
                        wsNode.IsExpanded = true;
                        wsNode.IsSelected = true;
                        wsNode.Background = new SolidColorBrush(Color.FromRgb(0xDD, 0xE4, 0xF0));
                        WorkspaceInfo.Text = $"📌 {ws.WorkName}";
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _log.Error($"加载工作区树失败: {ex.Message}");
            WorkspaceInfo.Text = $"加载失败: {ex.Message}";
        }
    }

    /// <summary>双击工作区文件 → 在 SW 中打开</summary>
    private void OnWorkspaceTreeDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var item = WpfHelper.FindAncestor<TreeViewItem>((DependencyObject)e.OriginalSource);
        if (item?.Tag is WorkspaceFileTag tag && tag.File.Type == "file" && tag.Workspace.WorkDir != null)
        {
            var filePath = System.IO.Path.Combine(tag.Workspace.WorkDir, tag.Workspace.Id.ToString(), tag.File.Name);
            if (System.IO.File.Exists(filePath))
            {
                try
                {
                    var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                        System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
                    var ext = System.IO.Path.GetExtension(filePath).ToLower();
                    int docType = ext == ".sldasm" ? 2 : ext == ".slddrw" ? 3 : 1;
                    int errors = 0, warnings = 0;
                    swApp.OpenDoc6(filePath, docType, 0, "", ref errors, ref warnings);
                }
                catch (Exception ex)
                {
                    _log.Error($"打开工作区文件失败: {ex.Message}");
                }
            }
        }
    }

    /// <summary>确保 DDTP 图标缓存已加载</summary>
    private async Task EnsureDdtpIconsLoadedAsync()
    {
        if (_ddtpIconCache.Count > 0) return;
        try
        {
            var ddtpList = await _api.GetDdtpListAsync();
            if (ddtpList == null) return;
            foreach (var ddtp in ddtpList)
            {
                if (string.IsNullOrEmpty(ddtp.Suffix)) continue;
                var suffix = ddtp.Suffix.TrimStart('.').ToLower();
                if (!string.IsNullOrEmpty(ddtp.TypPic) && !_ddtpIconCache.ContainsKey(suffix))
                {
                    var img = ConvertBase64ToImageSource(ddtp.TypPic);
                    if (img != null) _ddtpIconCache[suffix] = img;
                }
            }
        }
        catch { }
    }

    /// <summary>构建工作区文件节点 Header（DDTP 图标 + 文件名，与文档库页签一致）</summary>
    private StackPanel BuildWorkspaceFileHeader(WorkspaceFileItem f)
    {
        var headerPanel = new StackPanel { Orientation = Orientation.Horizontal };

        if (f.Type == "dir")
        {
            headerPanel.Children.Add(new TextBlock { Text = "📁", FontSize = 11, Margin = new Thickness(0, 0, 4, 0) });
        }
        else
        {
            var ext = System.IO.Path.GetExtension(f.Name)?.TrimStart('.').ToLower() ?? "";
            if (_ddtpIconCache.TryGetValue(ext, out var icon))
            {
                headerPanel.Children.Add(new System.Windows.Controls.Image
                {
                    Source = icon,
                    Width = 14,
                    Height = 14,
                    Margin = new Thickness(0, 0, 4, 0),
                    Stretch = Stretch.Uniform,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            else
            {
                // DDTP 无图标时回退 emoji
                var fallback = ext switch
                {
                    "sldasm" => "📦", "sldprt" => "🔧", "slddrw" => "📐",
                    "pdf" => "📄", "docx" or "doc" => "📝", "xlsx" or "xls" => "📊",
                    "step" or "stp" or "igs" => "🔷", "dwg" or "dxf" => "📏",
                    "jpg" or "png" or "bmp" => "🖼", "txt" => "📃",
                    "zip" or "rar" => "📦",
                    _ => "📄"
                };
                headerPanel.Children.Add(new TextBlock { Text = fallback, FontSize = 11, Margin = new Thickness(0, 0, 4, 0) });
            }
        }

        headerPanel.Children.Add(new TextBlock
        {
            Text = f.Name,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        return headerPanel;
    }

    private static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
        return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
    }

    /// <summary>工作区文件 Tag</summary>
    private class WorkspaceFileTag
    {
        public WorkspaceInfo Workspace { get; set; } = null!;
        public WorkspaceFileItem File { get; set; } = null!;
    }

    #endregion

    #region 同步

    private void UpdateSyncStatus()
    {
        SyncPendingText.Text = $"待同步: {_sync.PendingCount} 条";
        SyncFailedText.Text = $"失败: {_sync.FailedCount} 条";
    }

    private void OnQueueChanged() => UpdateSyncStatus();

    private async void OnSyncNowClick(object sender, RoutedEventArgs e)
    {
        SyncNowBtn.IsEnabled = false; SyncNowBtn.Content = "⏳ 同步中..."; SyncResultText.Text = "";
        try { await _sync.SyncNowAsync(); SyncResultText.Text = "同步完成"; }
        catch (Exception ex) { SyncResultText.Text = $"同步失败: {ex.Message}"; }
        finally { SyncNowBtn.IsEnabled = true; SyncNowBtn.Content = "🔄 立即同步"; }
    }

    #endregion

    #region 文档库

    private DocLibData? _docLibData;

    /// <summary>加载文档库树：PDDIR 目录 + PDDFL 对象（按 PDDIROBJ 表关联挂载）</summary>
    private async Task LoadDocLibTreeAsync()
    {
        try
        {
            DocLibTree.Items.Clear();
            _docLibData = await _api.GetDocLibDataAsync();
            if (_docLibData == null) return;

            // 确保状态名已加载
            if (_stateNames.Count == 0)
                await LoadStateNamesAsync();

            // 并行加载 DDTP 图标和文件夹类型
            var folderTypesTask = _api.GetFolderTypeNamesAsync();
            var ddtpTask = _api.GetDdtpListAsync();
            await Task.WhenAll(folderTypesTask, ddtpTask);

            var folderTypes = (await folderTypesTask) ?? new Dictionary<string, string>();

            // 构建 DDTP 图标缓存
            _ddtpIconCache.Clear();
            var ddtpList = await ddtpTask;
            if (ddtpList != null)
            {
                foreach (var ddtp in ddtpList)
                {
                    if (string.IsNullOrEmpty(ddtp.Suffix)) continue;
                    var suffix = ddtp.Suffix.TrimStart('.').ToLower();
                    if (!string.IsNullOrEmpty(ddtp.TypPic) && !_ddtpIconCache.ContainsKey(suffix))
                    {
                        var img = ConvertBase64ToImageSource(ddtp.TypPic);
                        if (img != null) _ddtpIconCache[suffix] = img;
                    }
                }
            }

            var data = _docLibData;

            // 建立 id→dir 映射 + 父子关系
            var dirMap = new Dictionary<int, PddirTreeNode>();
            foreach (var d in data.Directories) { d.Children = new List<PddirTreeNode>(); dirMap[d.Id] = d; }
            foreach (var d in data.Directories)
                if (d.PId.HasValue && d.PId != 0 && dirMap.TryGetValue(d.PId.Value, out var p))
                    p.Children.Add(d);

            // 按 folderType 分组根节点
            var roots = data.Directories.Where(d => d.PId == null || d.PId == 0 || !dirMap.ContainsKey(d.PId ?? 0)).ToList();
            var groups = new Dictionary<string, List<PddirTreeNode>>();
            foreach (var r in roots)
            {
                var ft = r.FolderType ?? "";
                if (!groups.ContainsKey(ft)) groups[ft] = new List<PddirTreeNode>();
                groups[ft].Add(r);
            }

            // 构建分类树
            foreach (var kv in groups.OrderBy(g => g.Key))
            {
                var catName = folderTypes.TryGetValue(kv.Key, out var cn) ? cn : (string.IsNullOrEmpty(kv.Key) ? "未分类" : kv.Key);
                var catItem = new TreeViewItem
                {
                    Header = catName,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x37, 0x41, 0x51)),
                    IsExpanded = true,
                    Tag = null
                };
                foreach (var dir in kv.Value.OrderBy(d => d.DirName))
                    catItem.Items.Add(BuildDocLibDirNode(dir, data.DirObjects));
                DocLibTree.Items.Add(catItem);
            }
        }
        catch (Exception ex)
        {
            _log.Error($"加载文档库失败: {ex.Message}");
        }
    }

    private TreeViewItem BuildDocLibDirNode(PddirTreeNode dir, Dictionary<int, List<PlmDocInfo>> dirObjects)
    {
        var dirNode = new TreeViewItem
        {
            Header = $"📁 {dir.DirName}",
            Tag = dir,
            FontSize = 12,
            IsExpanded = false
        };

        // 从 PDDIROBJ 关联中获取该目录下的对象
        if (dirObjects.TryGetValue(dir.Id, out var objects))
        {
            foreach (var doc in objects.OrderBy(d => d.FileName))
            {
                var ext = Path.GetExtension(doc.FileName ?? "").TrimStart('.').ToLower();
                var headerPanel = new StackPanel { Orientation = Orientation.Horizontal };

                // DDTP 图标
                if (_ddtpIconCache.TryGetValue(ext, out var icon))
                {
                    headerPanel.Children.Add(new System.Windows.Controls.Image
                    {
                        Source = icon,
                        Width = 14,
                        Height = 14,
                        Margin = new Thickness(0, 0, 4, 0),
                        Stretch = Stretch.Uniform,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
                else
                {
                    // 回退 emoji
                    var fallback = ext switch { "sldasm" => "📦", "slddrw" => "📐", _ => "🔧" };
                    headerPanel.Children.Add(new TextBlock { Text = fallback, FontSize = 11, Margin = new Thickness(0, 0, 4, 0) });
                }

                // 文件名
                headerPanel.Children.Add(new TextBlock
                {
                    Text = doc.FileName,
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });

                // 版本号
                var verText = doc.LastVersion ?? "";
                if (!string.IsNullOrEmpty(verText))
                {
                    headerPanel.Children.Add(new TextBlock
                    {
                        Text = $" [{verText}]",
                        FontSize = 10,
                        Foreground = new SolidColorBrush(Color.FromRgb(0x1E, 0x40, 0xAF)),
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(2, 0, 0, 0)
                    });
                }

                // 生命周期状态
                var stateRaw = doc.State ?? "";
                var stateDisplay = !string.IsNullOrEmpty(stateRaw) && _stateNames.TryGetValue(stateRaw, out var sn) ? sn : stateRaw;
                if (!string.IsNullOrEmpty(stateDisplay))
                {
                    headerPanel.Children.Add(new TextBlock
                    {
                        Text = $" {stateDisplay}",
                        FontSize = 10,
                        Foreground = new SolidColorBrush(Color.FromRgb(0x05, 0x96, 0x69)),
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(4, 0, 0, 0)
                    });
                }

                var objNode = new TreeViewItem
                {
                    Header = headerPanel,
                    Tag = doc,
                    ToolTip = $"编号: {doc.FileNo}\n版本: {doc.LastVersion}\n状态: {doc.State}\n创建人: {doc.Creator}\n创建日期: {doc.CreateDate}"
                };
                dirNode.Items.Add(objNode);
            }
        }

        // 递归子目录
        foreach (var child in dir.Children)
            dirNode.Items.Add(BuildDocLibDirNode(child, dirObjects));

        return dirNode;
    }

    #region 拖拽到 SW / 双击打开

    /// <summary>查找本地是否已有该文件：SW 已打开文档 + 当前文档目录下</summary>
    private string? FindLocalFile(string fileName)
    {
        try
        {
            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");

            // 1) 遍历 SW 已打开文档
            var docs = swApp.GetDocuments() as object[];
            if (docs != null)
            {
                foreach (var d in docs)
                {
                    try
                    {
                        var doc = (SolidWorks.Interop.sldworks.ModelDoc2)d;
                        var path = doc.GetPathName();
                        if (!string.IsNullOrEmpty(path) &&
                            string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase))
                        {
                            _log.Info($"FindLocalFile: SW已打开 → {path}");
                            return path;
                        }
                    }
                    catch { }
                }
            }

            // 2) 当前文档所在目录及上级目录（向上搜3层）
            var swModel = (SolidWorks.Interop.sldworks.ModelDoc2)swApp.ActiveDoc;
            if (swModel != null)
            {
                var docPath = swModel.GetPathName();
                if (!string.IsNullOrEmpty(docPath))
                {
                    var dir = Path.GetDirectoryName(docPath) ?? "";
                    for (int i = 0; i <= 3 && !string.IsNullOrEmpty(dir); i++)
                    {
                        var candidate = Path.Combine(dir, fileName);
                        if (File.Exists(candidate))
                        {
                            _log.Info($"FindLocalFile: 目录扫描 → {candidate}");
                            return candidate;
                        }
                        dir = Path.GetDirectoryName(dir) ?? "";
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"FindLocalFile 异常: {ex.Message}");
        }
        return null;
    }

    /// <summary>获取下载目标目录：当前 SW 文档所在目录下的 PLM 子文件夹，无则创建；无 SW 文档则弹窗选择</summary>
    private string GetDownloadDir()
    {
        try
        {
            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
            var swModel = (SolidWorks.Interop.sldworks.ModelDoc2)swApp.ActiveDoc;
            if (swModel != null)
            {
                var docPath = swModel.GetPathName();
                if (!string.IsNullOrEmpty(docPath))
                {
                    var dir = Path.Combine(Path.GetDirectoryName(docPath) ?? "", "PLM");
                    Directory.CreateDirectory(dir);
                    return dir;
                }
            }
        }
        catch { }

        // SW 未打开文件 → 直接使用临时目录
        var fallback = Path.Combine(Path.GetTempPath(), "AIEasyPLM", "DocLib");
        Directory.CreateDirectory(fallback);
        return fallback;
    }

    /// <summary>获取文档的本地路径（优先本地已有，否则下载）</summary>
    private async Task<string?> GetOrDownloadFileAsync(PlmDocInfo doc)
    {
        var fileName = doc.FileName ?? "";
        // 优先查找本地已有
        var localPath = FindLocalFile(fileName);
        if (!string.IsNullOrEmpty(localPath))
        {
            _log.Info($"使用本地文件: {localPath}");
            return localPath;
        }
        // 下载到 PLM 目录
        var downloadDir = GetDownloadDir();
        _log.Info($"本地未找到 {fileName}，从 PLM 下载到 {downloadDir}");
        return await _api.DownloadPdflFileAsync(doc.Id, downloadDir);
    }

    private async void OnDocLibDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var item = WpfHelper.FindAncestor<TreeViewItem>((DependencyObject)e.OriginalSource);
        if (item?.Tag is not PlmDocInfo doc) return;

        var fileName = doc.FileName ?? "";
        OpStatusText.Text = $"正在打开 {fileName} ...";
        var localPath = await GetOrDownloadFileAsync(doc);
        if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath))
        {
            OpStatusText.Text = $"获取文件失败: {fileName}";
            return;
        }

        try
        {
            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
            var ext = Path.GetExtension(localPath).ToLower();
            int docType = ext == ".sldasm" ? 2 : ext == ".slddrw" ? 3 : 1;
            int errors = 0, warnings = 0;
            swApp.OpenDoc6(localPath, docType, 0, "", ref errors, ref warnings);
            OpStatusText.Text = $"已打开: {fileName}";
        }
        catch (Exception ex)
        {
            OpStatusText.Text = $"打开失败: {ex.Message}";
        }
    }

    // MouseDown 时锁定拖拽目标和下载目录（在 UI 线程确定目录）
    private void OnDocLibMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _docLibDragStart = e.GetPosition(null);
        _dragTarget = null;
        _dragDownloadDir = null;

        var item = WpfHelper.FindAncestor<TreeViewItem>((DependencyObject)e.OriginalSource);
        if (item?.Tag is PlmDocInfo doc)
        {
            _dragTarget = doc;
            _dragDownloadDir = GetDownloadDir();
            _log.Info($"DocLib drag target: {doc.FileName}, dir={_dragDownloadDir}");
        }
        else
        {
            _log.Info($"DocLib mouse down on non-file: {e.OriginalSource?.GetType().Name}");
        }
    }

    // PreviewMouseMove 超过阈值时发起下载 + FileDrop 拖拽
    private async void OnDocLibMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return;
        if (_dragTarget == null) return;

        var pos = e.GetPosition(null);
        var diff = _docLibDragStart - pos;
        if (Math.Abs(diff.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(diff.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var doc = _dragTarget;
        _dragTarget = null;
        _dragDownloadDir = null;
        e.Handled = true;

        var fileName = doc.FileName ?? "";
        _log.Info($"DocLib drag start: {fileName}");
        OpStatusText.Text = $"正在获取 {fileName} ...";

        var localPath = await GetOrDownloadFileAsync(doc);
        if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath))
        {
            _log.Warn($"DocLib get file failed: {fileName}");
            OpStatusText.Text = $"获取文件失败: {fileName}";
            return;
        }

        _log.Info($"DocLib downloaded: {localPath}, starting FileDrop");
        OpStatusText.Text = $"拖放 {fileName} 到 SW 窗口";
        var paths = new System.Collections.Specialized.StringCollection { localPath };
        var dataObj = new DataObject();
        dataObj.SetFileDropList(paths);
        DragDrop.DoDragDrop(DocLibTree, dataObj, DragDropEffects.Copy);
        _log.Info($"DocLib drag completed: {fileName}");
        OpStatusText.Text = "就绪";
    }

    #endregion

    #endregion

    #region AI 助手

    private async void OnSendChat(object sender, RoutedEventArgs e)
    {
        var msg = ChatInput.Text.Trim();
        if (string.IsNullOrEmpty(msg)) return;
        ChatInput.Text = "";
        _chatMessages.Add(new ChatMessageItem { Sender = "👤 我", Content = msg, Background = "#E8F0FE" });
        try
        {
            object ctx = null;
            var doc = _swDoc.GetActiveDocument();
            if (doc != null)
            {
                var bom = _swDoc.GetBomTree();
                var props = _swDoc.GetCustomProperties();
                ctx = new { assemblyName = doc.Title, partProperties = props };
            }
            var reply = await _api.ChatAsync(msg, null, ctx);
            _chatMessages.Add(new ChatMessageItem { Sender = "🤖 AI", Content = reply ?? "(无响应)", Background = "#F0FDF4" });
        }
        catch (Exception ex) { _chatMessages.Add(new ChatMessageItem { Sender = "⚠", Content = $"错误: {ex.Message}", Background = "#FEF2F2" }); }
    }

    private void OnChatInputKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    { if (e.Key == System.Windows.Input.Key.Enter) OnSendChat(sender, e); }

    #endregion

    #region 辅助

    /// <summary>将 base64 字符串转换为 WPF BitmapImage（与 BOM 属性编辑器一致的 DDTP 图标处理）</summary>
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
            img.Freeze();
            return img;
        }
        catch { return null; }
    }

    #endregion

    #region 杂项

    public event PropertyChangedEventHandler PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    #endregion
}

public class ChatMessageItem { public string Sender { get; set; } = ""; public string Content { get; set; } = ""; public string Background { get; set; } = "#FFFFFF"; }

/// <summary>WPF 辅助：向上查找指定类型的祖先元素</summary>
public static class WpfHelper
{
    public static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T t) return t;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}

/// <summary>选择工作位置弹窗 — PDDIR 目录树选择器（按文件夹类型分类，与工作区模块一致）</summary>
public class SelectDirectoryDialog : Window
{
    private readonly PlmApiService _api;
    private TreeView _treeView;
    private TextBlock _selectedHint;
    private Button _okBtn;
    /// <summary>记住上次选择的目录 ID，下次打开自动导航</summary>
    private static int? _lastSelectedDirId;

    public PddirTreeNode? SelectedDirectory { get; private set; }

    public SelectDirectoryDialog(PlmApiService api)
    {
        _api = api;

        Title = "选择工作位置";
        Width = 450;
        Height = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        MinWidth = 340;
        MinHeight = 340;
        Loaded += async (_, _) => await BuildAndLoadAsync();
    }

    private async Task BuildAndLoadAsync()
    {
        var mainGrid = new Grid { Margin = new Thickness(10) };
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 当前选择提示
        _selectedHint = new TextBlock
        {
            Text = "请展开目录树并选择目标位置",
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)),
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap
        };
        Grid.SetRow(_selectedHint, 0);
        mainGrid.Children.Add(_selectedHint);

        // 目录树
        var treeBorder = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xDC, 0xDF, 0xE6)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3)
        };
        _treeView = new TreeView { FontSize = 13, BorderThickness = new Thickness(0), Margin = new Thickness(4) };
        _treeView.SelectedItemChanged += (_, e) =>
        {
            if (e.NewValue is TreeViewItem tvi && tvi.Tag is PddirTreeNode node)
            {
                SelectedDirectory = node;
                _lastSelectedDirId = node.Id;
                _selectedHint.Text = $"已选择：{node.DirName}";
                _selectedHint.Foreground = new SolidColorBrush(Color.FromRgb(0x1E, 0x40, 0xAF));
                _okBtn.IsEnabled = true;
            }
        };
        _treeView.MouseDoubleClick += (_, _) => ConfirmAndClose();
        treeBorder.Child = _treeView;
        Grid.SetRow(treeBorder, 1);
        mainGrid.Children.Add(treeBorder);

        // 按钮行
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
        _okBtn.Click += (_, _) => ConfirmAndClose();
        btnRow.Children.Add(cancelBtn);
        btnRow.Children.Add(_okBtn);
        Grid.SetRow(btnRow, 2);
        mainGrid.Children.Add(btnRow);

        Content = mainGrid;

        // 加载目录树
        try
        {
            // 并行加载 PDDIR 列表和文件夹类型名称
            var allDirsTask = _api.GetAllPddirItemsAsync();
            var folderTypesTask = _api.GetFolderTypeNamesAsync();

            var allDirs = (await allDirsTask) ?? new List<PddirTreeNode>();
            var folderTypeNames = (await folderTypesTask) ?? new Dictionary<string, string>();

            // 构建父子关系
            var idMap = new Dictionary<int, PddirTreeNode>();
            foreach (var d in allDirs) { d.Children = new List<PddirTreeNode>(); idMap[d.Id] = d; }
            foreach (var d in allDirs)
            {
                if (d.PId.HasValue && d.PId != 0 && idMap.TryGetValue(d.PId.Value, out var parent))
                    parent.Children.Add(d);
            }

            // 找根节点并按 folderType 分组
            var roots = allDirs.Where(d => d.PId == null || d.PId == 0 || !idMap.ContainsKey(d.PId.Value)).ToList();
            var groups = new Dictionary<string, List<PddirTreeNode>>();
            foreach (var r in roots)
            {
                var ft = r.FolderType ?? "";
                if (!groups.ContainsKey(ft)) groups[ft] = new List<PddirTreeNode>();
                groups[ft].Add(r);
            }

            // 构建分类树
            _treeView.Items.Clear();
            foreach (var kv in groups.OrderBy(g => g.Key))
            {
                var categoryName = folderTypeNames.TryGetValue(kv.Key, out var cn) ? cn : (string.IsNullOrEmpty(kv.Key) ? "未分类" : kv.Key);

                var categoryItem = new TreeViewItem
                {
                    Header = categoryName,
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x37, 0x41, 0x51)),
                    IsExpanded = true,
                    Tag = null // 分类标题不可选
                };

                foreach (var dir in kv.Value.OrderBy(d => d.DirName))
                    categoryItem.Items.Add(CreateDirTreeItem(dir));

                _treeView.Items.Add(categoryItem);
            }

            // 自动导航到上次选择的目录
            if (_lastSelectedDirId.HasValue)
                Dispatcher.BeginInvoke(new Action(() => SelectDirNodeById(_lastSelectedDirId!.Value)));
        }
        catch { }
    }

    /// <summary>递归查找并选中指定 ID 的目录节点</summary>
    private void SelectDirNodeById(int pddirId)
    {
        foreach (TreeViewItem catItem in _treeView.Items)
        {
            if (FindDirNode(catItem, pddirId))
            {
                catItem.IsExpanded = true;
                return;
            }
        }
    }

    private static bool FindDirNode(TreeViewItem parent, int targetId)
    {
        foreach (TreeViewItem child in parent.Items)
        {
            if (child.Tag is PddirTreeNode node && node.Id == targetId)
            {
                child.IsSelected = true;
                child.BringIntoView();
                return true;
            }
            if (FindDirNode(child, targetId))
            {
                child.IsExpanded = true;
                return true;
            }
        }
        return false;
    }

    private void ConfirmAndClose()
    {
        if (SelectedDirectory == null) return;
        DialogResult = true;
        Close();
    }

    private static TreeViewItem CreateDirTreeItem(PddirTreeNode node)
    {
        var item = new TreeViewItem
        {
            Header = node.DirName,
            Tag = node,
            FontSize = 13,
            IsExpanded = false
        };
        foreach (var child in node.Children)
            item.Items.Add(CreateDirTreeItem(child));
        return item;
    }
}
