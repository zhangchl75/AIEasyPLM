using AieasyPlm.SwAddin.Core.Models;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using Xarial.XCad.Data;
using Xarial.XCad.Documents;
using Xarial.XCad.SolidWorks;
using Xarial.XCad.SolidWorks.Documents;
using Xarial.XCad.SolidWorks.Enums;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>SolidWorks 文档服务：读取属性、遍历 BOM、导出缩略图</summary>
public class SwDocumentService
{
    private readonly ISwApplication _swApp;
    private readonly LogService _log;

    public SwDocumentService(ISwApplication swApp, LogService log)
    {
        _swApp = swApp;
        _log = log;
    }

    /// <summary>获取当前激活的文档信息</summary>
    public SwDocInfo? GetActiveDocument()
    {
        try
        {
            var doc = _swApp.Documents.Active;
            if (doc == null) return null;

            return new SwDocInfo
            {
                Title = doc.Title,
                Path = doc.Path,
                // TODO: Verify against xCAD 0.8.3 API reference
                Type = doc is ISwAssembly ? "ASSEMBLY" :
                       doc is ISwDrawing ? "DRAWING" : "PART",
                IsAssembly = doc is ISwAssembly,
                
            };
        }
        catch (Exception ex)
        {
            _log.Error($"读取文档信息失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>获取文件信息列表</summary>
    public List<SwFileInfo> GetFileInfos(string rootPath)
    {
        var files = new List<SwFileInfo>();

        try
        {
            // 根文件
            if (File.Exists(rootPath))
            {
                var fi = new FileInfo(rootPath);
                files.Add(new SwFileInfo
                {
                    FileName = fi.Name,
                    FilePath = fi.FullName,
                    FileSize = fi.Length,
                    ObjectCode = Path.GetFileNameWithoutExtension(fi.Name)
                });
            }

            // 收集引用文件（装配体依赖的零件/子装配体/工程图）
            // 注：xCAD API 通过文档依赖获取引用文件
            try
            {
                var doc = _swApp.Documents.Active;
                if (doc is ISwAssembly assy)
                {
                    CollectComponentFiles(assy, files);
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"收集引用文件时出错: {ex.Message}");
            }
        }
        catch (Exception ex)
        {
            _log.Error($"获取文件信息失败: {ex.Message}");
        }

        return files;
    }

    private void CollectComponentFiles(ISwAssembly assy, List<SwFileInfo> files)
    {
        try
        {
            var components = assy.Configurations.Active.Components;
            foreach (var comp in components)
            {
                try
                {
                    var compDoc = comp.ReferencedDocument;
                    if (compDoc == null) continue;

                    var fi = new FileInfo(compDoc.Path);
                    if (!files.Any(f => f.FilePath == fi.FullName))
                    {
                        files.Add(new SwFileInfo
                        {
                            FileName = fi.Name,
                            FilePath = fi.FullName,
                            FileSize = fi.Length,
                            ObjectCode = Path.GetFileNameWithoutExtension(fi.Name)
                        });
                    }

                    // 递归子装配体
                    // TODO: Verify against xCAD 0.8.3 API reference
                    if (compDoc is ISwAssembly subAssy)
                    {
                        CollectComponentFiles(subAssy, files);
                    }
                }
                catch
                {
                    // 跳过不可访问的组件（如压缩/轻化状态）
                }
            }
        }
        catch { }
    }

    /// <summary>读取自定义属性（xCAD IPropertiesOwner API）</summary>
    public Dictionary<string, string> GetCustomProperties()
    {
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var doc = _swApp.Documents.Active;
            if (doc == null) return props;
            ReadPropsFromDocument(doc, props);
        }
        catch (Exception ex)
        {
            _log.Warn($"读取自定义属性失败: {ex.Message}");
        }
        return props;
    }

    /// <summary>从文档读取当前配置的自定义属性（使用原生 COM，仅读当前配置，不遍历所有配置）</summary>
    private static void ReadPropsFromDocument(IXDocument doc, Dictionary<string, string> props)
    {
        try
        {
            // 优先使用原生 COM CustomPropertyManager[""]，仅读取当前配置的属性，
            // 避免 xCAD IPropertiesOwner.Properties 可能遍历所有配置导致多配置文件卡死
            if (doc is ISwDocument swDoc && swDoc.Dispatch != null)
            {
                var swModel = (SolidWorks.Interop.sldworks.ModelDoc2)swDoc.Dispatch;
                var swCustProp = swModel.Extension.CustomPropertyManager[""];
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
                                if (!string.IsNullOrEmpty(val))
                                    props[name] = val.Replace("\r", "").Replace("\n", "");
                            }
                            catch { }
                        }
                    }
                }
                return;
            }

            // 回退：xCAD IPropertiesOwner（非 ISwDocument 场景）
            if (doc is IPropertiesOwner owner)
            {
                foreach (var prop in owner.Properties)
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(prop.Name) && prop.Value != null)
                            props[prop.Name] = prop.Value.ToString().Replace("\r", "").Replace("\n", "");
                    }
                    catch { }
                }
            }
        }
        catch { }
    }

    /// <summary>遍历装配体 BOM 树（迭代方式，防栈溢出 + 安全上限）</summary>
    public BomNode? GetBomTree()
    {
        const int MAX_DEPTH = 50;
        const int MAX_NODES = 10000;

        try
        {
            var doc = _swApp.Documents.Active;
            if (doc == null || !(doc is ISwAssembly))
            {
                _log.Warn("GetBomTree: 当前无打开的装配体文档");
                return null;
            }

            // 还原所有轻化组件：轻化状态下 SW 不会将自定义属性加载到内存，
            // 导致 xCAD IPropertiesOwner.Properties 返回空集合，BOM 树文件属性列为空。
            // 必须在构建 BOM 树之前全部还原，确保每个组件的属性可读取。
            try
            {
                if (doc is ISwDocument swDoc && swDoc.Dispatch != null)
                {
                    var swModel = (SolidWorks.Interop.sldworks.ModelDoc2)swDoc.Dispatch;
                    var assyDoc = (SolidWorks.Interop.sldworks.AssemblyDoc)swModel;
                    // false = 还原全部轻化组件（不仅是可见的）
                    assyDoc.ResolveAllLightWeightComponents(false);
                    _log.Info("已还原所有轻化组件，属性可正常读取");
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"还原轻化组件失败: {ex.Message}");
            }

            var root = new BomNode
            {
                Name = doc.Title,
                Code = Path.GetFileNameWithoutExtension(doc.Path ?? doc.Title),
                Type = "ASSEMBLY",
                Level = 0,
                FilePath = doc.Path,
                CustomProperties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            };

            // 读取根节点自定义属性
            try { ReadPropsFromDocument(doc, root.CustomProperties); }
            catch (Exception ex) { _log.Warn($"读取根节点属性失败: {ex.Message}"); }

            // 迭代队列代替递归，避免深层装配体导致栈溢出
            var queue = new Queue<(ISwAssembly Assy, BomNode ParentNode)>();
            queue.Enqueue(((ISwAssembly)doc, root));

            int totalNodes = 1; // root

            while (queue.Count > 0 && totalNodes < MAX_NODES)
            {
                var (assy, parentNode) = queue.Dequeue();
                int childLevel = parentNode.Level + 1;

                if (childLevel > MAX_DEPTH)
                {
                    _log.Warn($"BOM 达到最大深度 {MAX_DEPTH}，跳过 [{parentNode.Name}] 的子件");
                    continue;
                }

                // 立即物化组件列表，避免 xCAD 惰性 COM 枚举中途崩溃
                List<Xarial.XCad.Documents.IXComponent> compList;
                try
                {
                    compList = assy.Configurations.Active.Components.ToList();
                }
                catch (Exception ex)
                {
                    _log.Warn($"无法枚举组件 [{parentNode.Name}]: {ex.Message}");
                    continue;
                }

                foreach (var comp in compList)
                {
                    if (totalNodes >= MAX_NODES)
                    {
                        _log.Warn($"BOM 节点数已达上限 {MAX_NODES}，停止遍历");
                        break;
                    }

                    try
                    {
                        // ReferencedDocument 可能因压缩/轻化/断链而崩溃，单独保护
                        Xarial.XCad.Documents.IXDocument? compDoc = null;
                        try
                        {
                            compDoc = comp.ReferencedDocument;
                        }
                        catch (Exception ex)
                        {
                            _log.Warn($"无法获取引用文档 [{comp.Name}]: {ex.Message}");
                        }

                        var node = new BomNode
                        {
                            Name = compDoc?.Title ?? comp.Name,
                            Code = Path.GetFileNameWithoutExtension(compDoc?.Path ?? comp.Name),
                            Type = compDoc is ISwAssembly ? "ASSEMBLY" : "PART",
                            Configuration = SafeGetReferencedConfig(comp),
                            Quantity = 1,
                            Level = childLevel,
                            FilePath = compDoc?.Path,
                            CustomProperties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        };

                        // 读取组件自定义属性到 CustomProperties
                        if (compDoc != null)
                        {
                            try { ReadPropsFromDocument(compDoc, node.CustomProperties); }
                            catch (Exception ex) { _log.Warn($"读取属性失败 [{comp.Name}]: {ex.Message}"); }
                        }

                        parentNode.Children.Add(node);
                        totalNodes++;

                        // 将子装配体加入队列继续遍历
                        if (compDoc is ISwAssembly subAssy)
                        {
                            queue.Enqueue((subAssy, node));
                        }
                    }
                    catch (Exception ex)
                    {
                        _log.Warn($"跳过不可访问的组件: {ex.Message}");
                    }
                }
            }

            if (totalNodes >= MAX_NODES)
                _log.Warn($"BOM 遍历达到节点上限 {MAX_NODES}，结果可能不完整");

            _log.Info($"BOM 遍历完成: {totalNodes} 个节点");
            return root;
        }
        catch (Exception ex)
        {
            _log.Error($"遍历 BOM 失败: {ex}");
            return null;
        }
    }

    /// <summary>安全获取引用配置名</summary>
    private static string SafeGetReferencedConfig(Xarial.XCad.Documents.IXComponent comp)
    {
        try { return comp.ReferencedConfiguration?.Name ?? ""; }
        catch { return ""; }
    }

    /// <summary>将 BOM 树扁平化为列表（用于提交）</summary>
    public List<BomNode> FlattenBomTree(BomNode root)
    {
        var flat = new List<BomNode>();
        FlattenRecursive(root, flat);
        return flat;
    }

    private void FlattenRecursive(BomNode node, List<BomNode> list)
    {
        list.Add(node);
        foreach (var child in node.Children)
            FlattenRecursive(child, list);
    }

    /// <summary>导出缩略图（PNG）</summary>
    public string? ExportThumbnail(string? outputDir = null)
    {
        try
        {
            var doc = _swApp.Documents.Active;
            if (doc == null) return null;

            outputDir ??= Path.Combine(Path.GetTempPath(), "AIEasyPLM", "Thumbnails");
            Directory.CreateDirectory(outputDir);

            var fileName = $"{Path.GetFileNameWithoutExtension(doc.Title)}_{DateTime.Now:yyyyMMddHHmmss}.png";
            var outputPath = Path.Combine(outputDir, fileName);

            // xCAD 方式：通过 ISwDocument3D 的 Preview 导出
            if (doc is ISwDocument3D doc3D)
            {
                // 注：具体导出方式依赖 xCAD/SW API 版本
                // 此处为示意结构，实际需调用 SW IModelDocExtension::SaveBMP 或类似方法
                _log.Info($"缩略图导出: {outputPath}");
            }

            return File.Exists(outputPath) ? outputPath : null;
        }
        catch (Exception ex)
        {
            _log.Warn($"缩略图导出失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>将属性字典写入指定路径的 SW 文件（使用原生 COM），文件未打开时静默打开</summary>
    public bool WriteCustomProperties(string filePath, Dictionary<string, string> properties)
    {
        bool needClose = false;
        try
        {
            if (string.IsNullOrEmpty(filePath))
            {
                _log.Warn("WriteCustomProperties: filePath 为空");
                return false;
            }

            if (!File.Exists(filePath))
            {
                _log.Warn($"WriteCustomProperties: 文件不存在 {filePath}");
                return false;
            }

            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");

            var (swModel, _) = GetSwModel(filePath);

            // 文件未在 SW 中打开 → 静默打开
            if (swModel == null)
            {
                var ext = Path.GetExtension(filePath).ToLower();
                int docType = ext == ".sldasm" ? (int)swDocumentTypes_e.swDocASSEMBLY
                    : ext == ".slddrw" ? (int)swDocumentTypes_e.swDocDRAWING
                    : (int)swDocumentTypes_e.swDocPART;

                int errors = 0, warnings = 0;
                swModel = swApp.OpenDoc6(filePath, docType,
                    (int)swOpenDocOptions_e.swOpenDocOptions_Silent,
                    "", ref errors, ref warnings);

                if (swModel == null)
                {
                    _log.Warn($"WriteCustomProperties: 无法打开文件 {filePath}, errors={errors}");
                    return false;
                }
                needClose = true;
                _log.Info($"静默打开文件用于写入属性: {filePath}");
            }

            var swCustProp = swModel.Extension.CustomPropertyManager[""];
            if (swCustProp == null)
            {
                _log.Warn("WriteCustomProperties: 无法获取 CustomPropertyManager");
                if (needClose) TryCloseSilent(swApp, filePath);
                return false;
            }

            var cpm = (SolidWorks.Interop.sldworks.CustomPropertyManager)swCustProp;

            foreach (var kv in properties)
            {
                try
                {
                    // 优先用 Set2 更新已有属性
                    int result = cpm.Set2(kv.Key, kv.Value ?? "");
                    // 若属性不存在 (result != 0)，用 Add2 创建新属性
                    if (result != 0)
                    {
                        int addResult = cpm.Add2(kv.Key, 30, kv.Value ?? ""); // 30 = swCustomInfoText
                        if (addResult != 0)
                            _log.Warn($"写入属性失败 [{kv.Key}]: Set2={result}, Add2={addResult}");
                    }
                }
                catch (Exception ex)
                {
                    _log.Warn($"写入属性失败 [{kv.Key}]: {ex.Message}");
                }
            }

            swModel.ForceRebuild3(false);

            // 始终保存（无论是否静默打开），否则已打开的组件属性不会持久化到磁盘
            try
            {
                int saveErrors = 0, saveWarnings = 0;
                bool saved = swModel.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref saveErrors, ref saveWarnings);
                _log.Info($"{(needClose ? "静默" : "已打开")}文档保存{(saved ? "成功" : "失败")}: {Path.GetFileName(filePath)}, errors={saveErrors}, warnings={saveWarnings}");
            }
            catch (Exception ex)
            {
                _log.Warn($"保存文档异常: {ex.Message}");
            }

            // 仅静默打开的文档才关闭；已打开的由 SW 自行管理
            if (needClose)
            {
                try { swApp.CloseDoc(swModel.GetTitle()); }
                catch { }
            }

            _log.Info($"属性已写入: {filePath} ({properties.Count} 项)");
            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"WriteCustomProperties 失败 [{filePath}]: {ex.Message}");
            return false;
        }
    }

    /// <summary>写入单个自定义属性到文件</summary>
    public void WriteSingleCustomProperty(string filePath, string propName, string propValue)
    {
        WriteCustomProperties(filePath, new Dictionary<string, string> { [propName] = propValue });
    }

    /// <summary>关闭静默打开的文档（不保存）</summary>
    private static void TryCloseSilent(SolidWorks.Interop.sldworks.SldWorks swApp, string filePath)
    {
        try
        {
            var docs = swApp.GetDocuments() as object[];
            if (docs != null)
            {
                foreach (var d in docs)
                {
                    var doc = (SolidWorks.Interop.sldworks.ModelDoc2)d;
                    try
                    {
                        if (string.Equals(doc.GetPathName(), filePath, StringComparison.OrdinalIgnoreCase))
                        {
                            swApp.CloseDoc(doc.GetTitle());
                            return;
                        }
                    }
                    catch { }
                }
            }
        }
        catch { }
    }

    /// <summary>删除指定文件的所有自定义属性（包括配置特定属性），文件未打开时静默打开</summary>
    public bool DeleteAllCustomProperties(string filePath)
    {
        bool needClose = false;
        try
        {
            if (string.IsNullOrEmpty(filePath))
            {
                _log.Warn("DeleteAllCustomProperties: filePath 为空");
                return false;
            }

            if (!File.Exists(filePath))
            {
                _log.Warn($"DeleteAllCustomProperties: 文件不存在 {filePath}");
                return false;
            }

            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");

            var (swModel, _) = GetSwModel(filePath);

            // 文件未在 SW 中打开 → 静默打开
            if (swModel == null)
            {
                var ext = Path.GetExtension(filePath).ToLower();
                int docType = ext == ".sldasm" ? (int)swDocumentTypes_e.swDocASSEMBLY
                    : ext == ".slddrw" ? (int)swDocumentTypes_e.swDocDRAWING
                    : (int)swDocumentTypes_e.swDocPART;

                int errors = 0, warnings = 0;
                swModel = swApp.OpenDoc6(filePath, docType,
                    (int)swOpenDocOptions_e.swOpenDocOptions_Silent,
                    "", ref errors, ref warnings);

                if (swModel == null)
                {
                    _log.Warn($"DeleteAllCustomProperties: 无法打开文件 {filePath}");
                    return false;
                }
                needClose = true;
            }

            // 删除默认配置的自定义属性
            var swCustProp = swModel.Extension.CustomPropertyManager[""];
            if (swCustProp != null)
            {
                var cpm = (SolidWorks.Interop.sldworks.CustomPropertyManager)swCustProp;
                var names = cpm.GetNames() as string[];
                if (names != null)
                {
                    foreach (var name in names)
                    {
                        try { cpm.Delete2(name); }
                        catch (Exception ex) { _log.Warn($"删除属性失败 [{name}]: {ex.Message}"); }
                    }
                }
            }

            // 删除所有配置的自定义属性
            try
            {
                var configNames = swModel.GetConfigurationNames() as string[];
                if (configNames != null)
                {
                    foreach (var cfgName in configNames)
                    {
                        try
                        {
                            var cfgCustProp = swModel.Extension.CustomPropertyManager[cfgName];
                            if (cfgCustProp != null)
                            {
                                var cpmCfg = (SolidWorks.Interop.sldworks.CustomPropertyManager)cfgCustProp;
                                var cfgNames = cpmCfg.GetNames() as string[];
                                if (cfgNames != null)
                                {
                                    foreach (var name in cfgNames)
                                    {
                                        try { cpmCfg.Delete2(name); }
                                        catch { }
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }

            swModel.ForceRebuild3(false);

            // 始终保存（无论是否静默打开），否则已打开文档的修改不会持久化
            try
            {
                int saveErrors = 0, saveWarnings = 0;
                swModel.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref saveErrors, ref saveWarnings);
            }
            catch { }

            // 仅静默打开的文档才关闭
            if (needClose)
            {
                try { swApp.CloseDoc(swModel.GetTitle()); }
                catch { }
            }

            _log.Info($"已删除所有自定义属性: {filePath}");
            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"DeleteAllCustomProperties 失败 [{filePath}]: {ex.Message}");
            return false;
        }
    }

    /// <summary>检查是否为 SW Toolbox 标准件</summary>
    public bool IsStandardPart(string filePath)
    {
        try
        {
            // 获取原生 ModelDoc2（优先 xCAD Dispatch，回退原生 COM）
            SolidWorks.Interop.sldworks.ModelDoc2 swModel = null;

            try
            {
                var activeDoc = _swApp.Documents.Active;
                if (activeDoc is ISwDocument swDoc && swDoc.Dispatch != null)
                    swModel = (SolidWorks.Interop.sldworks.ModelDoc2)swDoc.Dispatch;
            }
            catch { }

            if (swModel == null)
                (swModel, _) = GetSwModel(filePath);

            if (swModel == null)
                return false;

            // 方式1: Extension.ToolboxPartType（dynamic 运行时绑定，兼容各 SW 版本）
            try
            {
                dynamic docExt = swModel.Extension;
                int toolboxType = docExt.ToolboxPartType;
                // 0 = swToolboxPartType_NotAToolboxPart，非0即为标准件
                if (toolboxType != 0)
                {
                    _log.Info($"IsStandardPart: ToolboxPartType={toolboxType} — {filePath}");
                    return true;
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"IsStandardPart ToolboxPartType 调用失败: {ex.Message}");
            }

            // 方式2: 遍历所有配置检查标准件属性
            if (HasStandardPartProperties(swModel))
            {
                _log.Info($"IsStandardPart: 属性匹配 — {filePath}");
                return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            _log.Warn($"IsStandardPart 检查失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 检查当前活跃配置中是否存在 SW Toolbox 标准件属性。
    /// 仅检查默认配置（CustomPropertyManager[""]），不遍历所有配置，
    /// 避免多配置文件因遍历所有配置而导致 UI 闪烁/死机。
    /// </summary>
    private static bool HasStandardPartProperties(SolidWorks.Interop.sldworks.ModelDoc2 swModel)
    {
        string[] stdPropNames = {
            "IsFastener", "StockNum", "StockSize", "StockTool",
            "SW-Box", "SW-BoxThickness", "SW-BoxWidth",
            "SW-Material", "SW-Mass", "SW-CreatedBy",
            "SW-Configuration-Name", "SW-Configuration-Specific-Data",
            "FastenerType", "FastenerSize", "FastenerLength",
            "DisplayState", "ToolboxType", "ToolboxStandard",
            "ComponentType", "PartNo", "Standard", "StandardType",
            "ThreadDisplay", "Length", "Size", "ThreadSize"
        };

        // 仅检查默认（当前活跃配置）的属性——不遍历所有配置，防止多配置文件卡死
        try
        {
            var swCustProp = swModel.Extension.CustomPropertyManager[""];
            if (swCustProp != null)
            {
                var cpm = (SolidWorks.Interop.sldworks.CustomPropertyManager)swCustProp;
                if (HasAnyStdProp(cpm, stdPropNames)) return true;
            }
        }
        catch { }

        return false;
    }

    /// <summary>检查 CustomPropertyManager 中是否存在任意标准件属性</summary>
    private static bool HasAnyStdProp(
        SolidWorks.Interop.sldworks.CustomPropertyManager cpm,
        string[] propNames)
    {
        foreach (var name in propNames)
        {
            try
            {
                string val; string resVal;
                cpm.Get2(name, out val, out resVal);
                if (!string.IsNullOrEmpty(val)) return true;
            }
            catch { }
        }
        return false;
    }

    /// <summary>后台静默打开文件、读取所有自定义属性、立即关闭（不显示 SW 窗口）</summary>
    /// <returns>自定义属性字典，失败返回空字典</returns>
    public Dictionary<string, string> OpenSilentAndReadProperties(string filePath)
    {
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        bool needClose = false;
        try
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                _log.Warn($"OpenSilentAndReadProperties: 文件不存在 {filePath}");
                return props;
            }

            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");

            // 先检查是否已在 SW 中打开
            var (swModel, _) = GetSwModel(filePath);

            // 文件未打开 → 静默打开
            if (swModel == null)
            {
                var ext = Path.GetExtension(filePath).ToLower();
                int docType = ext == ".sldasm" ? (int)swDocumentTypes_e.swDocASSEMBLY
                    : ext == ".slddrw" ? (int)swDocumentTypes_e.swDocDRAWING
                    : (int)swDocumentTypes_e.swDocPART;

                int errors = 0, warnings = 0;
                swModel = swApp.OpenDoc6(filePath, docType,
                    (int)swOpenDocOptions_e.swOpenDocOptions_Silent,
                    "", ref errors, ref warnings);

                if (swModel == null)
                {
                    _log.Warn($"OpenSilentAndReadProperties: OpenDoc6 返回 null, file={filePath}, errors={errors}");
                    return props;
                }
                needClose = true;
                _log.Info($"静默打开文件成功: {filePath}");
            }
            else
            {
                _log.Info($"文件已在 SW 中打开，直接读取属性: {filePath}");
            }

            // 读取默认配置的自定义属性
            ReadCustomProperties(swModel, props);

            // 仅静默打开的文档才关闭；已在 SW 中打开的保持打开
            if (needClose)
            {
                try
                {
                    swApp.CloseDoc(swModel.GetTitle());
                    _log.Info($"已关闭静默文档: {Path.GetFileName(filePath)}");
                }
                catch (Exception ex)
                {
                    _log.Warn($"关闭静默文档失败 [{filePath}]: {ex.Message}");
                }
            }

            _log.Info($"读取属性完成 [{Path.GetFileName(filePath)}]: {props.Count} 项");
            return props;
        }
        catch (Exception ex)
        {
            _log.Error($"OpenSilentAndReadProperties 失败 [{filePath}]: {ex.Message}");
            return props;
        }
    }

    /// <summary>从已打开的文档读取自定义属性到字典</summary>
    private void ReadCustomProperties(ModelDoc2 swModel, Dictionary<string, string> props)
    {
        try
        {
            var swCustProp = swModel.Extension.CustomPropertyManager[""];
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
                            if (!string.IsNullOrEmpty(val))
                                props[name] = val;
                        }
                        catch { }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"读取文档属性失败: {ex.Message}");
        }
    }

    /// <summary>关闭由路径指定的静默打开文档（不保存）</summary>
    public void CloseSilentDocument(string filePath)
    {
        try
        {
            if (string.IsNullOrEmpty(filePath)) return;

            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");

            // 遍历所有打开的文档，找到匹配的
            var docs = swApp.GetDocuments() as object[];
            if (docs != null)
            {
                foreach (var d in docs)
                {
                    var doc = (SolidWorks.Interop.sldworks.ModelDoc2)d;
                    try
                    {
                        if (string.Equals(doc.GetPathName(), filePath, StringComparison.OrdinalIgnoreCase))
                        {
                            swApp.CloseDoc(doc.GetTitle());
                            _log.Info($"已关闭静默文档: {Path.GetFileName(filePath)}");
                            return;
                        }
                    }
                    catch { }
                }
            }

            _log.Warn($"CloseSilentDocument: 未找到已打开的文档 {filePath}");
        }
        catch (Exception ex)
        {
            _log.Error($"CloseSilentDocument 失败 [{filePath}]: {ex.Message}");
        }
    }

    /// <summary>删除 SW 标准件属性（Toolbox 相关属性）</summary>
    public bool DeleteStandardPartProperties(string filePath)
    {
        // SW Toolbox 标准件相关属性列表
        string[] stdPropNames = {
            "IsFastener", "StockNum", "StockSize", "StockTool",
            "SW-Box", "SW-BoxThickness", "SW-BoxWidth",
            "SW-Material", "SW-Mass", "SW-CreatedBy",
            "SW-Configuration-Name", "SW-Configuration-Specific-Data",
            "FastenerType", "FastenerSize", "FastenerLength",
            "DisplayState", "ToolboxType", "ToolboxStandard",
            "ComponentType", "PartNo", "Standard", "StandardType",
            "ThreadDisplay", "Length", "Size", "ThreadSize"
        };

        try
        {
            // 优先使用 xCAD Dispatch 获取原生 ModelDoc2
            var activeDoc = _swApp.Documents.Active;
            if (activeDoc != null && activeDoc is ISwDocument swDoc && swDoc.Dispatch != null)
            {
                try
                {
                    var swModel = (SolidWorks.Interop.sldworks.ModelDoc2)swDoc.Dispatch;
                    return DeleteStdPropsFromModel(swModel, stdPropNames, filePath);
                }
                catch (Exception ex)
                {
                    _log.Warn($"DeleteStandardPartProperties xCAD 方式失败: {ex.Message}");
                }
            }

            // 回退到原生 COM
            var (swModelCom, _) = GetSwModel(filePath);
            if (swModelCom == null)
            {
                _log.Warn("DeleteStandardPartProperties: 无法获取文档");
                return false;
            }

            return DeleteStdPropsFromModel(swModelCom, stdPropNames, filePath);
        }
        catch (Exception ex)
        {
            _log.Error($"DeleteStandardPartProperties 失败 [{filePath}]: {ex.Message}");
            return false;
        }
    }

    /// <summary>从 ModelDoc2 删除标准件属性（自定义属性 + ToolboxType 标记）</summary>
    private bool DeleteStdPropsFromModel(
        SolidWorks.Interop.sldworks.ModelDoc2 swModel,
        string[] stdPropNames,
        string filePath)
    {
        int deleted = 0;

        // 1) 清除 IsToolboxPart 标记（ToolboxPartType = 0）
        try
        {
            dynamic docExt = swModel.Extension;
            docExt.ToolboxPartType = 0; // 0 = swToolboxPartType_NotAToolboxPart
            _log.Info("已清除 ToolboxPartType 标记");
        }
        catch (Exception ex)
        {
            _log.Warn($"清除 ToolboxPartType 失败: {ex.Message}");
        }

        // 2) 删除默认（活跃）配置的自定义属性
        try
        {
            var swCustProp = swModel.Extension.CustomPropertyManager[""];
            if (swCustProp != null)
            {
                var cpm = (SolidWorks.Interop.sldworks.CustomPropertyManager)swCustProp;
                deleted += DeleteStdPropNames(cpm, stdPropNames);
            }
        }
        catch { }

        // 3) 遍历所有配置，删除各配置的自定义属性
        try
        {
            var configNames = swModel.GetConfigurationNames() as object[];
            if (configNames != null)
            {
                foreach (var cfgObj in configNames)
                {
                    var cfgName = cfgObj as string;
                    if (string.IsNullOrEmpty(cfgName)) continue;
                    try
                    {
                        var cfgCustProp = swModel.Extension.CustomPropertyManager[cfgName];
                        if (cfgCustProp != null)
                        {
                            var cpmCfg = (SolidWorks.Interop.sldworks.CustomPropertyManager)cfgCustProp;
                            deleted += DeleteStdPropNames(cpmCfg, stdPropNames);
                        }
                    }
                    catch { }
                }
            }
        }
        catch { }

        swModel.ForceRebuild3(false);
        _log.Info($"已删除标准件属性: {filePath} (ToolboxPartType已清除, 删除 {deleted} 个自定义属性)");
        return true;
    }

    /// <summary>删除 CustomPropertyManager 中的指定属性名列表，返回删除数量</summary>
    private static int DeleteStdPropNames(
        SolidWorks.Interop.sldworks.CustomPropertyManager cpm,
        string[] propNames)
    {
        int count = 0;
        foreach (var name in propNames)
        {
            try
            {
                string val; string resVal;
                cpm.Get2(name, out val, out resVal);
                if (!string.IsNullOrEmpty(val))
                {
                    int result = cpm.Delete2(name);
                    if (result == 0) count++;
                }
            }
            catch { }
        }
        return count;
    }

    /// <summary>
    /// 重命名当前打开的文档（SaveAs 到新路径，保留原文件备份）
    /// </summary>
    /// <param name="newFileName">不含路径的新文件名（含扩展名）</param>
    /// <returns>新文件路径，失败返回 null</returns>
    public string RenameDocument(string newFileName)
    {
        // 原重载：重命名当前活动文档
        SolidWorks.Interop.sldworks.ModelDoc2 swModel = null;
        try
        {
            var activeDoc = _swApp.Documents.Active;
            if (activeDoc is ISwDocument swDoc && swDoc.Dispatch != null)
                swModel = (SolidWorks.Interop.sldworks.ModelDoc2)swDoc.Dispatch;
        }
        catch { }
        return RenameDocumentInternal(swModel, null, newFileName);
    }

    /// <summary>重命名指定路径的文件（BOM 属性卡片中使用）</summary>
    public string RenameDocument(string currentFilePath, string newFileName)
    {
        // 在所有已打开文档中查找匹配的
        SolidWorks.Interop.sldworks.ModelDoc2 swModel = null;
        try
        {
            var allDocs = _swApp.Documents.ToArray();
            foreach (var d in allDocs)
            {
                if (d is ISwDocument swDoc && swDoc.Dispatch != null)
                {
                    var mdl = (SolidWorks.Interop.sldworks.ModelDoc2)swDoc.Dispatch;
                    try
                    {
                        var p = mdl.GetPathName();
                        if (string.Equals(p, currentFilePath, StringComparison.OrdinalIgnoreCase))
                        { swModel = mdl; break; }
                    }
                    catch { }
                }
            }
        }
        catch { }
        return RenameDocumentInternal(swModel, currentFilePath, newFileName);
    }

    private string RenameDocumentInternal(
        SolidWorks.Interop.sldworks.ModelDoc2 swModel,
        string currentPath,
        string newFileName)
    {
        try
        {
            if (swModel == null)
            {
                _log.Warn("RenameDocument: 无法获取文档");
                return null;
            }

            if (string.IsNullOrEmpty(currentPath))
            {
                try { currentPath = swModel.GetPathName(); }
                catch { }
            }

            if (string.IsNullOrEmpty(currentPath))
            {
                _log.Warn("RenameDocument: 文档路径未知");
                return null;
            }

            // 构建新路径（同目录，新文件名）
            var dir = Path.GetDirectoryName(currentPath);
            var newPath = Path.Combine(dir, newFileName);

            if (string.Equals(currentPath, newPath, StringComparison.OrdinalIgnoreCase))
            {
                _log.Info("RenameDocument: 新文件名与当前相同，无需操作");
                return currentPath;
            }

            // 使用 SW API SaveAs 重命名（SaveAs 后文档即关联到新路径）
            int errors = 0, warnings = 0;
            bool success = swModel.SaveAs4(
                newPath,
                (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                ref errors,
                ref warnings);

            if (!success || errors != 0)
            {
                _log.Error($"RenameDocument SaveAs 失败: errors={errors}, warnings={warnings}");
                return null;
            }

            // 同步配置名称：将第一个配置改为新文件名（不含扩展名）
            string newConfigName = Path.GetFileNameWithoutExtension(newFileName);
            try
            {
                var configNames = swModel.GetConfigurationNames() as string[];
                if (configNames != null && configNames.Length > 0)
                {
                    dynamic config = swModel.GetConfigurationByName(configNames[0]);
                    if (config != null && (string)config.Name != newConfigName)
                    {
                        config.Name = newConfigName;
                        _log.Info($"配置已重命名: {configNames[0]} → {newConfigName}");
                    }
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"重命名配置失败: {ex.Message}");
            }

            // 注意：不在此删除旧文件，留给 RenameAssociatedDrawing 更新工程图引用后再清理

            _log.Info($"重命名成功: {currentPath} → {newPath}");
            return newPath;
        }
        catch (Exception ex)
        {
            _log.Error($"RenameDocument 失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>重命名关联的工程图（同名 .SLDDRW），并更新其到三维文件的引用</summary>
    /// <param name="oldModelPath">重命名前的三维文件路径（如 a.sldprt）</param>
    /// <param name="newModelPath">重命名后的三维文件路径</param>
    /// <returns>true=处理成功或无需处理</returns>
    public bool RenameAssociatedDrawing(string oldModelPath, string newModelPath)
    {
        try
        {
            if (string.IsNullOrEmpty(oldModelPath) || string.IsNullOrEmpty(newModelPath))
                return true;

            string oldDrwPath = Path.ChangeExtension(oldModelPath, ".SLDDRW");
            if (!File.Exists(oldDrwPath))
            {
                // 无工程图，仅清理旧模型文件
                try
                {
                    if (File.Exists(oldModelPath))
                    {
                        var fi = new FileInfo(oldModelPath);
                        if (fi.IsReadOnly) fi.IsReadOnly = false;
                        File.Delete(oldModelPath);
                    }
                }
                catch (Exception ex) { _log.Warn($"删除旧模型失败: {ex.Message}"); }
                return true;
            }

            string newDrwPath = Path.ChangeExtension(newModelPath, ".SLDDRW");

            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                Marshal.GetActiveObject("SldWorks.Application");

            // 用 ReplaceReferencedDocument 更新工程图对旧模型的引用
            // 参数：ReferencingDocument=工程图路径, ReferencedDocument=旧模型, NewReference=新模型
            try
            {
                bool replaced = swApp.ReplaceReferencedDocument(oldDrwPath, oldModelPath, newModelPath);
                _log.Info($"ReplaceReferencedDocument 结果: {replaced}");
            }
            catch (Exception ex)
            {
                _log.Warn($"更新工程图引用失败: {ex.Message}");
            }

            // 重命名工程图文件
            try
            {
                var drwFi = new FileInfo(oldDrwPath);
                if (drwFi.IsReadOnly) drwFi.IsReadOnly = false;
                File.Move(oldDrwPath, newDrwPath);
                _log.Info($"工程图已重命名: {oldDrwPath} → {newDrwPath}");
            }
            catch (Exception ex)
            {
                _log.Warn($"重命名工程图失败: {ex.Message}");
            }

            // 删除旧模型文件
            try
            {
                if (File.Exists(oldModelPath))
                {
                    var fi2 = new FileInfo(oldModelPath);
                    if (fi2.IsReadOnly) fi2.IsReadOnly = false;
                    File.Delete(oldModelPath);
                }
            }
            catch (Exception ex) { _log.Warn($"删除旧模型失败: {ex.Message}"); }

            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"RenameAssociatedDrawing 失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>在已打开文档中查找 SW 原生 ModelDoc2，未找到返回 null（含只读检查预处理）</summary>
    private (SolidWorks.Interop.sldworks.ModelDoc2?, bool wasReadOnly) GetSwModel(string filePath)
    {
        bool wasReadOnly = false;
        try
        {
            // 处理只读文件：先去除只读属性
            if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
            {
                var fi = new FileInfo(filePath);
                if (fi.IsReadOnly)
                {
                    wasReadOnly = true;
                    fi.IsReadOnly = false;
                    _log.Info($"已去除只读属性: {filePath}");
                }
            }

            var swApp = (SolidWorks.Interop.sldworks.SldWorks)
                System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
            SolidWorks.Interop.sldworks.ModelDoc2? swModel = null;

            // 遍历所有已打开文档，按路径精确匹配
            var docs = swApp.GetDocuments() as object[];
            if (docs != null)
            {
                foreach (var d in docs)
                {
                    var doc = (SolidWorks.Interop.sldworks.ModelDoc2)d;
                    try
                    {
                        if (string.Equals(doc.GetPathName(), filePath, StringComparison.OrdinalIgnoreCase))
                        {
                            swModel = doc;
                            break;
                        }
                    }
                    catch { }
                }
            }

            return (swModel, wasReadOnly);
        }
        catch (Exception ex)
        {
            _log.Error($"GetSwModel 失败: {ex.Message}");
            return (null, wasReadOnly);
        }
    }
}

/// <summary>文档简要信息</summary>
public class SwDocInfo
{
    public string Title { get; set; } = "";
    public string? Path { get; set; }
    public string Type { get; set; } = "PART";
    public bool IsAssembly { get; set; }
    public bool IsToolboxPart { get; set; } = false;
}
