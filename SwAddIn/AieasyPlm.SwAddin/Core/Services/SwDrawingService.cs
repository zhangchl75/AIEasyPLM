using AieasyPlm.SwAddin.Views;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using System.Reflection;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>工程图自动生成服务（使用原生 SW COM Interop）</summary>
public class SwDrawingService
{
    private readonly LogService _log;

    public SwDrawingService(LogService log)
    {
        _log = log;
    }

    /// <summary>根据活动模型和配置选项生成工程图，返回保存路径</summary>
    /// <param name="options">工程图生成选项</param>
    /// <param name="progress">进度报告 (step, percent 0-100)</param>
    /// <returns>生成的工程图文件路径，失败返回 null</returns>
    public string GenerateDrawing(DrawingOptions options = null,
        IProgress<(string step, int percent)> progress = null)
    {
        options ??= new DrawingOptions
        {
            Views = new List<string> { "*Front", "*Top", "*Right", "*Isometric" }
        };

        SldWorks swApp = null;
        ModelDoc2 swModel = null;
        DrawingDoc drawDoc = null;

        try
        {
            // ---- Step 1: 获取 SW 活动文档 ----
            progress?.Report(("正在获取 SolidWorks 活动文档...", 5));

            swApp = GetSwApplication();
            if (swApp == null)
            {
                _log.Error("无法获取 SolidWorks Application 对象");
                return null;
            }

            swModel = (ModelDoc2)swApp.ActiveDoc;
            if (swModel == null)
            {
                _log.Error("无活动的 SolidWorks 文档");
                return null;
            }

            string modelPath = swModel.GetPathName();
            string modelName = Path.GetFileNameWithoutExtension(modelPath);
            string modelDir = Path.GetDirectoryName(modelPath) ?? ".";

            _log.Info($"AI工程图: 模型={modelName}, 类型={(options.IsAssembly ? "装配体" : "零件")}");

            // ---- Step 2: 自动适配比例和图纸大小 ----
            progress?.Report(("正在分析模型尺寸，自动适配图纸...", 10));

            int paperSize = options.PaperSize;
            int scaleNumerator = 1;
            int scaleDenominator = options.Scale > 0 ? options.Scale : 1;

            if (options.Scale <= 0)
            {
                (paperSize, scaleNumerator, scaleDenominator) = AutoFitPaperAndScale(swModel, options);
            }

            _log.Info($"AI工程图: 图纸={(paperSize == 0 ? "A0" : paperSize == 1 ? "A1" : paperSize == 2 ? "A2" : paperSize == 3 ? "A3" : "A4")}, 比例={scaleNumerator}:{scaleDenominator}");

            // ---- Step 3: 获取模板 ----
            progress?.Report(("正在加载工程图模板...", 15));

            string template = ResolveTemplate(swApp, options.TemplatePath);

            // ---- Step 4: 创建工程图文档 ----
            progress?.Report(("正在创建工程图文档...", 20));

            drawDoc = CreateDrawingDocument(swApp, template, paperSize, scaleNumerator, scaleDenominator);
            if (drawDoc == null)
            {
                _log.Error("创建工程图文档失败");
                return null;
            }

            _log.Info("工程图文档已创建");

            // ---- Step 5: 插入视图 ----
            // 主视图/轴测图用 CreateDrawViewFromModelView3（直接 interop vtable 调用）
            // 投影视图用 CreateUnfoldedViewAt3（参考 VB 宏，逐方向枚举，不循环）
            progress?.Report(("正在插入视图...", 30));

            var insertedViews = new List<View>();
            View mainView = null;

            // 整理视图列表：主视图 + 投影视图 + 轴测图
            string mainViewName = options.Views.FirstOrDefault(v => v != "*Isometric") ?? "*Front";
            bool hasTop = options.Views.Contains("*Top");
            bool hasBottom = options.Views.Contains("*Bottom");
            bool hasLeft = options.Views.Contains("*Left");
            bool hasRight = options.Views.Contains("*Right");
            bool hasIso = options.Views.Contains("*Isometric");

            // 视图位置
            List<(double x, double y)> viewPositions;
            if (options.ViewPlacements != null && options.ViewPlacements.Count > 0)
            {
                viewPositions = options.Views
                    .Select(vn => options.ViewPlacements.TryGetValue(vn, out var pos) ? pos : (0.03, 0.03))
                    .ToList();
            }
            else
            {
                viewPositions = CalculateViewPositions(options.Views, paperSize, options.Orientation);
            }

            // 辅助：按视图名取坐标
            int idxOf(string vn) => options.Views.IndexOf(vn);
            (double x, double y) posOf(string vn)
            {
                int i = idxOf(vn);
                return i >= 0 && i < viewPositions.Count ? viewPositions[i] : (0.03, 0.03);
            }

            // === 1. 插入主视图 ===
            {
                var (vx, vy) = posOf(mainViewName);
                progress?.Report(($"正在插入 {ViewNameToChinese(mainViewName)}...", 30));
                mainView = InsertView(drawDoc, modelPath, mainViewName, vx, vy);
                if (mainView != null)
                {
                    insertedViews.Add(mainView);
                    _log.Info($"主视图插入成功: {mainViewName}");
                }
            }

            if (mainView == null)
            {
                _log.Error("主视图插入失败");
                swApp.CloseDoc(((ModelDoc2)(object)drawDoc).GetTitle());
                return null;
            }

            // 获取主视图在 SW 中的名称（用于 SelectByID2）
            string mainViewSwName = "工程图视图1";
            try
            {
                var mvNameObj = mainView.GetType().InvokeMember("Name",
                    System.Reflection.BindingFlags.GetProperty, null, mainView, null);
                if (mvNameObj != null && !string.IsNullOrWhiteSpace(mvNameObj.ToString()))
                    mainViewSwName = mvNameObj.ToString();
            }
            catch { }
            _log.Info($"主视图 SW 名称: {mainViewSwName}");

            // === 2. 插入投影视图 ===
            // 参考 VB 宏：每次顺序 = SelectByID2 选中主视图 → CreateUnfoldedViewAt3 → ClearSelection2
            // 第一个投影视图额外需要 ActivateView
            // SelectByID2 和 ClearSelection2 在 ModelDoc2 vtable 中，直接调
            // ActivateView 和 CreateUnfoldedViewAt3 只能用 InvokeMember → IDispatch
            var modelDoc = (ModelDoc2)(object)drawDoc;
            int projStep = 0;

            void InsertOneProjection(string projVN, string label)
            {
                projStep++;
                var (vx, vy) = posOf(projVN);
                progress?.Report(($"投影视图 {label}...", 40 + projStep * 8));

                try
                {
                    // Step A: SelectByID2 选中主视图（vtable 直接调）
                    bool selOk = modelDoc.Extension.SelectByID2(
                        mainViewSwName, "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0);
                    _log.Info($"SelectByID2({mainViewSwName}) → {selOk} [{label}]");

                    // Step B: ActivateView — 仅第一个投影视图（InvokeMember）
                    if (selOk && projStep == 1)
                    {
                        var rawDoc = (object)drawDoc;
                        rawDoc.GetType().InvokeMember("ActivateView",
                            System.Reflection.BindingFlags.InvokeMethod, null, rawDoc,
                            new object[] { mainViewSwName });
                        _log.Info($"ActivateView({mainViewSwName}) [首次]");
                    }

                    // Step C: CreateUnfoldedViewAt3（绝对坐标）
                    var rawDoc2 = (object)drawDoc;
                    object result = rawDoc2.GetType().InvokeMember("CreateUnfoldedViewAt3",
                        System.Reflection.BindingFlags.InvokeMethod, null, rawDoc2,
                        new object[] { vx, vy, 0.0, false });

                    if (result is View v)
                    {
                        insertedViews.Add(v);
                        _log.Info($"投影视图插入成功: {label}");
                    }
                    else if (result != null)
                    {
                        try { insertedViews.Add((View)((object)result)); _log.Info($"投影视图插入成功(cast): {label}"); }
                        catch (Exception ex2) { _log.Warn($"投影视图转换失败 [{label}]: {ex2.Message}"); }
                    }
                    else
                    {
                        _log.Warn($"CreateUnfoldedViewAt3 [{label}] 返回 null");
                    }

                    // Step D: ClearSelection2（vtable 直接调）
                    modelDoc.ClearSelection2(true);
                }
                catch (System.Runtime.InteropServices.COMException comEx)
                {
                    _log.Warn($"投影视图 {label} COM 异常: HRESULT=0x{comEx.HResult:X}, msg={comEx.Message}");
                }
                catch (Exception ex)
                {
                    _log.Warn($"投影视图 {label} 失败: {ex.Message}");
                }
            }

            if (hasRight) InsertOneProjection("*Right", "右视图");
            if (hasLeft) InsertOneProjection("*Left", "左视图");
            if (hasTop) InsertOneProjection("*Top", "上视图");
            if (hasBottom) InsertOneProjection("*Bottom", "下视图");

            // === 3. 插入轴测图（如有）===
            if (hasIso)
            {
                var (vx, vy) = posOf("*Isometric");
                progress?.Report(("正在插入轴测图...", 70));
                var isoView = InsertView(drawDoc, modelPath, "*Isometric", vx, vy);
                if (isoView != null)
                {
                    insertedViews.Add(isoView);
                    _log.Info("轴测图插入成功");
                }
                else
                {
                    _log.Warn("轴测图插入失败");
                }
            }

            if (insertedViews.Count == 0)
            {
                _log.Error("所有视图插入均失败");
                swApp.CloseDoc(((ModelDoc2)(object)drawDoc).GetTitle());
                return null;
            }

            _log.Info($"视图插入完成: {insertedViews.Count}/{options.Views.Count} 个");

            // ---- Step 6: 强制重建（标注/BOM/序号/中心线依赖重建后的视图） ----
            progress?.Report(("正在重建工程图...", 73));
            try
            {
                ((ModelDoc2)(object)drawDoc).ForceRebuild3(false);
                ((ModelDoc2)(object)drawDoc).EditRebuild3();
                _log.Info("工程图重建完成");
            }
            catch (Exception ex)
            {
                _log.Warn($"重建工程图失败: {ex.Message}");
            }

            // ---- Step 7: 标注（自动标注长宽高 + 孔标注，不使用草图尺寸） ----
            if (options.ImportAnnotations)
            {
                progress?.Report(("正在自动标注...", 78));
                // 使用 SW 自带 InsertModelAnnotations3 导入模型标注
                try
                {
                    drawDoc.InsertModelAnnotations3(0, 32768, true, true, true, true);
                    _log.Info("InsertModelAnnotations3 完成");
                }
                catch (Exception ex)
                {
                    _log.Warn($"InsertModelAnnotations3 失败: {ex.Message}");
                    // 回退：手动标注轮廓
                    AutoDimensionViews(drawDoc, insertedViews);
                }
            }

            // ---- Step 8: BOM 表 + 气球（仅装配体） ----
            if (options.IsAssembly && options.InsertBomTable)
            {
                progress?.Report(("正在插入 BOM 表...", 84));
                string bomTemplatePath = FindBomTemplate(swApp);
                _log.Info($"BOM 模板路径: {(string.IsNullOrEmpty(bomTemplatePath) ? "(默认)" : bomTemplatePath)}");
                InsertBomTable(drawDoc, mainView, paperSize, bomTemplatePath, options.BomCornerMargin);

                // 参考 VBA 宏: BOM 插入后必须 EditRebuild3 才能填充数据，否则只有表头
                progress?.Report(("正在重建以填充 BOM 数据...", 85));
                try
                {
                    ((ModelDoc2)(object)drawDoc).EditRebuild3();
                    _log.Info("BOM 重建完成，数据已填充");
                }
                catch (Exception ex)
                {
                    _log.Warn($"BOM 重建失败: {ex.Message}");
                }
            }

            if (options.IsAssembly && options.AutoBalloon)
            {
                progress?.Report(("正在生成零件序号...", 88));
                InsertAutoBalloons(drawDoc, modelDoc, mainViewSwName);
            }

            // ---- Step 9: 中心线 ----
            if (options.InsertCenterMarks)
            {
                progress?.Report(("正在插入中心线/中心标记...", 92));
                InsertCenterMarks(drawDoc, insertedViews);
            }

            // ---- Step 10: 保存 ----
            progress?.Report(("正在保存工程图...", 96));

            string outputDir = !string.IsNullOrEmpty(options.OutputDir)
                ? options.OutputDir : modelDir;

            // 直接使用模型名，不加序号（覆盖由调用方决定）
            string outputPath = Path.Combine(outputDir, $"{modelName}.SLDDRW");

            int saveErr = 0, saveWarn = 0;
            bool saved = ((ModelDoc2)(object)drawDoc).Extension.SaveAs(outputPath,
                (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                null, ref saveErr, ref saveWarn);

            if (!saved || saveErr != 0)
            {
                _log.Error($"保存失败: saved={saved}, err={saveErr}, warn={saveWarn}");
                return null;
            }

            _log.Info($"工程图已保存: {outputPath}");
            progress?.Report(("工程图生成完成！", 100));

            return outputPath;
        }
        catch (Exception ex)
        {
            _log.Error($"GenerateDrawing 异常: {ex}");
            return null;
        }
    }

    #region 核心 COM 方法

    /// <summary>获取 SolidWorks Application 对象</summary>
    private static SldWorks GetSwApplication()
    {
        try
        {
            // 方式1: Marshal.GetActiveObject
            object rawSwApp = Marshal.GetActiveObject("SldWorks.Application");
            return (SldWorks)rawSwApp;
        }
        catch
        {
            // 方式2: 尝试通过 ProgID 创建（一般不可行，仅作后备）
            try
            {
                Type swType = Type.GetTypeFromProgID("SldWorks.Application");
                if (swType != null)
                {
                    object swObj = Activator.CreateInstance(swType);
                    return swObj as SldWorks;
                }
            }
            catch { }
            return null;
        }
    }

    /// <summary>解析工程图模板路径</summary>
    private string ResolveTemplate(SldWorks swApp, string customTemplate)
    {
        if (!string.IsNullOrEmpty(customTemplate) && File.Exists(customTemplate))
        {
            _log.Info($"使用自定义模板: {customTemplate}");
            return customTemplate;
        }

        // 使用 SW 默认模板
        try
        {
            string defaultTemplate = swApp.GetDocumentTemplate(
                (int)swDocumentTypes_e.swDocDRAWING, "", 0, 0, 0) ?? "";
            _log.Info($"SW 默认工程图模板: '{defaultTemplate}'");
            return defaultTemplate;
        }
        catch (Exception ex)
        {
            _log.Warn($"获取 SW 默认模板失败: {ex.Message}");
            return "";
        }
    }

    /// <summary>获取 SolidWorks 系统选项中设置的 BOM 模板路径</summary>
    /// <returns>BOM 模板文件完整路径，未找到时返回空字符串</returns>
    private static string FindBomTemplate(SldWorks swApp)
    {
        // 方式1: 通过 SW API GetUserPreferenceStringValue 读取文件位置设置
        string bomPath = GetBomTemplateFromSwApi(swApp);
        if (!string.IsNullOrEmpty(bomPath))
        {
            return bomPath;
        }

        // 方式2: 从 SW 注册表读取文件位置设置
        bomPath = GetBomTemplateFromRegistry();
        if (!string.IsNullOrEmpty(bomPath))
        {
            return bomPath;
        }

        // 方式3: 从 SW 工程图模板目录反推
        bomPath = GetBomTemplateFromTemplateDir(swApp);
        if (!string.IsNullOrEmpty(bomPath))
        {
            return bomPath;
        }

        return ""; // 未找到，使用 SW 默认格式（无模板）
    }

    /// <summary>通过 SW API 获取 BOM 模板文件位置（swUserPreferenceStringValue_e 中匹配 "BOM" 的枚举值）</summary>
    private static string GetBomTemplateFromSwApi(SldWorks swApp)
    {
       
        // allBomTemplates 包含全部可用模板完整路径
        try
        {
            object rawSwApp = (object)swApp;
            // 遍历 swUserPreferenceStringValue_e 所有枚举值，查找名称中包含 "BOM" 的项
            foreach (int enumVal in Enum.GetValues(typeof(swUserPreferenceStringValue_e)))
            {
                string enumName = Enum.GetName(typeof(swUserPreferenceStringValue_e), enumVal);
                if (string.IsNullOrEmpty(enumName)) continue;

                // 匹配包含 "BOM"、"bom"、"Bom" 的枚举值
                if (enumName.IndexOf("BOM", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                try
                {
                    object result = rawSwApp.GetType().InvokeMember("GetUserPreferenceStringValue",
                        System.Reflection.BindingFlags.InvokeMethod, null, rawSwApp,
                        new object[] { enumVal });

                    string path = result as string;
                    if (!string.IsNullOrEmpty(path))
                    {
                        string fullPath = ResolveBomTemplatePath(path);
                        if (!string.IsNullOrEmpty(fullPath)) return fullPath;
                    }
                }
                catch { /* 此枚举值不支持或返回空，继续尝试下一个 */ }
            }
        }
        catch { }

        return null;
    }

    /// <summary>从 SW 注册表读取 BOM 模板文件位置</summary>
    private static string GetBomTemplateFromRegistry()
    {
        try
        {
            using (var swKey = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\SolidWorks"))
            {
                if (swKey == null) return null;

                foreach (string subKeyName in swKey.GetSubKeyNames())
                {
                    // SOLIDWORKS 20XX 或 SOLIDWORKS20XX
                    if (!subKeyName.StartsWith("SOLIDWORKS", StringComparison.OrdinalIgnoreCase))
                        continue;

                    // 检查 General 子键
                    using (var generalKey = swKey.OpenSubKey(subKeyName + @"\General"))
                    {
                        if (generalKey == null) continue;

                        foreach (string valueName in generalKey.GetValueNames())
                        {
                            // 查找与 BOM 模板相关的注册表值
                            if (valueName.IndexOf("BOM", StringComparison.OrdinalIgnoreCase) < 0 &&
                                valueName.IndexOf("bom", StringComparison.OrdinalIgnoreCase) < 0)
                                continue;

                            string path = generalKey.GetValue(valueName) as string;
                            if (!string.IsNullOrEmpty(path))
                            {
                                string fullPath = ResolveBomTemplatePath(path);
                                if (!string.IsNullOrEmpty(fullPath)) return fullPath;
                            }
                        }
                    }

                    // 也检查 General\File Locations 子键（某些 SW 版本在此存储）
                    using (var flKey = swKey.OpenSubKey(subKeyName + @"\General\File Locations"))
                    {
                        if (flKey == null) continue;

                        foreach (string valueName in flKey.GetValueNames())
                        {
                            if (valueName.IndexOf("BOM", StringComparison.OrdinalIgnoreCase) < 0 &&
                                valueName.IndexOf("bom", StringComparison.OrdinalIgnoreCase) < 0)
                                continue;

                            string path = flKey.GetValue(valueName) as string;
                            if (!string.IsNullOrEmpty(path))
                            {
                                string fullPath = ResolveBomTemplatePath(path);
                                if (!string.IsNullOrEmpty(fullPath)) return fullPath;
                            }
                        }
                    }
                }
            }
        }
        catch { }

        return null;
    }

    /// <summary>从 SW 工程图模板目录反推 BOM 模板</summary>
    private static string GetBomTemplateFromTemplateDir(SldWorks swApp)
    {
        try
        {
            string drawingTemplate = swApp.GetDocumentTemplate(
                (int)swDocumentTypes_e.swDocDRAWING, "", 0, 0, 0);
            if (string.IsNullOrEmpty(drawingTemplate)) return null;

            var dir = Path.GetDirectoryName(drawingTemplate);
            for (int i = 0; i < 4 && dir != null; i++)
            {
                var candidate = Path.Combine(dir, "bom-standard.sldbomtbt");
                if (File.Exists(candidate)) return candidate;
                dir = Path.GetDirectoryName(dir);
            }
        }
        catch { }

        return null;
    }

    /// <summary>将 SW 返回的文件位置路径解析为 bom-standard.sldbomtbt 完整路径</summary>
    /// <param name="path">SW API 或注册表返回的路径（可能是目录或完整文件路径）</param>
    private static string ResolveBomTemplatePath(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;

        // 如果是完整文件路径且文件存在
        if (path.EndsWith(".sldbomtbt", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
            return path;

        // 如果是目录，拼接默认文件名
        if (Directory.Exists(path))
        {
            string combined = Path.Combine(path, "材料明细表.sldbomtbt");
            if (File.Exists(combined)) return combined;
        }

        return null;
    }

    /// <summary>创建工程图文档（参考 VB 宏：NewDocument + SetScale 不改图框）</summary>
    /// <remarks>
    /// SldWorks 是双接口 COM 对象（vtable + IDispatch），部分方法（如 INewDrawing2）
    /// 仅支持 vtable 绑定，不能通过 dynamic/IDispatch 调用，否则触发 TYPE_E_ELEMENTNOTFOUND。
    /// 因此：NewDocument 用 raw COM InvokeMember（走 IDispatch），INewDrawing2 用直接 interop 调用（vtable）。
    /// </remarks>
    private DrawingDoc CreateDrawingDocument(SldWorks swApp, string template,
        int paperSize, int scaleNum, int scaleDen)
    {
        _log.Info($"CreateDrawingDocument: template='{template}', scale={scaleNum}:{scaleDen}");

        // 获取当前模板对应的图纸尺寸（米）
        var (paperW, paperH) = GetPaperDimensions(paperSize, 1, 1);

        // 参考宏: NewDocument(template, 12=swDwgPapersUserDefined, paperW, paperH)
        // 12 表示"用户自定义尺寸"，配合实际的 paperW/paperH
        const int swDwgPapersUserDefined = 12;

        // 方式1: raw COM InvokeMember → IDispatch（匹配 VB 宏）
        try
        {
            object rawSwApp = Marshal.GetActiveObject("SldWorks.Application");
            object result = rawSwApp.GetType().InvokeMember("NewDocument",
                System.Reflection.BindingFlags.InvokeMethod, null, rawSwApp,
                new object[] { template, swDwgPapersUserDefined, paperW, paperH });

            _log.Info($"NewDocument(template, 12, {paperW}, {paperH}) 返回: {(result != null ? result.GetType().Name : "null")}");

            DrawingDoc drawDoc = TryCastToDrawingDoc(result);
            if (drawDoc != null)
            {
                _log.Info("NewDocument → DrawingDoc 创建成功");
                // 模板可能自带固定尺寸，用 COM 反射强制设置 Sheet 大小
                FixSheetSize(drawDoc, paperW, paperH);
                TrySetScale(drawDoc, scaleNum, scaleDen);
                return drawDoc;
            }
        }
        catch (Exception ex)
        {
            var inner = ex.InnerException?.Message ?? ex.Message;
            _log.Warn($"NewDocument 失败: {inner}");
        }

        // 回退: ISldWorks.INewDrawing2 — vtable 直接调用（不是 dynamic！）
        try
        {
            _log.Info("回退到 SldWorks.INewDrawing2 (vtable)...");
            // 关键：必须直接调用，不能用 dynamic（SldWorks 的 INewDrawing2 仅 vtable 绑定）
            object result = swApp.INewDrawing2(paperSize, template, scaleNum, (double)scaleDen, 0.0);

            DrawingDoc drawDoc = TryCastToDrawingDoc(result);
            if (drawDoc != null)
            {
                _log.Info("INewDrawing2 → DrawingDoc 创建成功");
                return drawDoc;
            }
        }
        catch (Exception ex) { _log.Warn($"INewDrawing2 失败: {ex.Message}"); }

        // 最后回退: raw COM InvokeMember → NewDocument2（某些 SW 版本可能支持）
        try
        {
            _log.Info("回退到 COM InvokeMember NewDocument2...");
            object rawSwApp = Marshal.GetActiveObject("SldWorks.Application");
            object result = rawSwApp.GetType().InvokeMember("NewDocument2",
                System.Reflection.BindingFlags.InvokeMethod, null, rawSwApp,
                new object[] { template, paperSize, scaleNum, (double)scaleDen, false, "", 0.0, 0.0 });

            DrawingDoc drawDoc = TryCastToDrawingDoc(result);
            if (drawDoc != null)
            {
                _log.Info("NewDocument2 → DrawingDoc 创建成功");
                return drawDoc;
            }
        }
        catch (Exception ex) { _log.Warn($"NewDocument2 失败: {ex.Message}"); }

        _log.Error("所有创建工程图文档的方式均失败");
        return null;
    }

    /// <summary>尝试将 COM 返回值转为 DrawingDoc（兼容 ModelDoc2/DrawingDoc RCW 类型差异）</summary>
    private static DrawingDoc TryCastToDrawingDoc(object result)
    {
        if (result is DrawingDoc drawDoc) return drawDoc;
        if (result is ModelDoc2 modelDoc)
        {
            try { return (DrawingDoc)(object)modelDoc; }
            catch { }
        }
        return null;
    }

    /// <summary>设置图纸比例（Sheet 支持 IDispatch，可用 dynamic）</summary>
    private void TrySetScale(DrawingDoc drawDoc, int scaleNum, int scaleDen)
    {
        try
        {
            var sheet = (Sheet)drawDoc.GetCurrentSheet();
            if (sheet != null)
            {
                dynamic dynSheet = sheet;
                dynSheet.SetScale(scaleNum, scaleDen, false, 0.0, 0.0);
                _log.Info($"图纸比例已设为 {scaleNum}:{scaleDen}");
            }
        }
        catch (Exception ex) { _log.Warn($"设置比例失败: {ex.Message}"); }
    }

    /// <summary>插入单个视图（InvokeMember → IDispatch 调用 CreateDrawViewFromModelView3）</summary>
    private View InsertView(DrawingDoc drawDoc, string modelPath,
        string viewName, double x, double y)
    {
        var viewNameCandidates = GetLocalizedViewNames(viewName);
        object rawDoc = (object)drawDoc;  // System.__ComObject

        foreach (var candidateName in viewNameCandidates)
        {
            try
            {
                object result = rawDoc.GetType().InvokeMember(
                    "CreateDrawViewFromModelView3",
                    System.Reflection.BindingFlags.InvokeMethod, null, rawDoc,
                    new object[] { modelPath, candidateName, x, y, 0.0 });

                if (result is View v) { _log.Info($"视图成功: {candidateName}"); return v; }
                if (result != null)
                {
                    try { return (View)((object)result); }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                _log.Info($"  {candidateName}: {ex.Message}");
            }
        }

        _log.Warn($"视图插入失败: {viewName}");
        return null;
    }

    /// <summary>获取本地化视图名称候选列表（参考 VB 宏：中文版 SW 使用 *前视/*上视/*右视/*上下二等角轴测）</summary>
    private static List<string> GetLocalizedViewNames(string englishName)
    {
        var names = new List<string>();

        switch (englishName)
        {
            case "*Front":
                names.Add("*前视");       // 中文版首选
                names.Add("*Front");       // 英文版回退
                break;
            case "*Top":
                names.Add("*上视");
                names.Add("*Top");
                break;
            case "*Right":
                names.Add("*右视");
                names.Add("*Right");
                break;
            case "*Left":
                names.Add("*左视");
                names.Add("*Left");
                break;
            case "*Bottom":
                names.Add("*下视");
                names.Add("*Bottom");
                break;
            case "*Back":
                names.Add("*后视");
                names.Add("*Back");
                break;
            case "*Isometric":
                names.Add("*上下二等角轴测");  // VB 宏确认可用
                names.Add("*等轴测");
                names.Add("*当前视图");
                names.Add("*Isometric");
                break;
            default:
                names.Add(englishName);
                break;
        }

        // 去重，保持顺序
        var seen = new HashSet<string>();
        var result = new List<string>();
        foreach (var n in names)
        {
            if (seen.Add(n))
                result.Add(n);
        }
        return result;
    }

    /// <summary>自动标注：通过 SelectByRay + AddDimension2 标注视图长宽高（参照 SW 宏）</summary>
    private void AutoDimensionViews(DrawingDoc drawDoc, List<View> views)
    {
        if (views == null || views.Count == 0) return;
        var modelDoc = (ModelDoc2)(object)drawDoc;
        object rawDoc = (object)drawDoc;
        int done = 0;
        const double rayZ = -4499.45; // 与 VBA 宏一致
        const double rayTol = 0.002;  // 2mm 容差

        foreach (var view in views)
        {
            if (view == null) continue;
            string viewName = GetViewSwName(view);
            if (string.IsNullOrWhiteSpace(viewName)) continue;

            // 跳过轴测图
            try
            {
                string orientStr = (string)((object)view).GetType().InvokeMember("Orientation3",
                    System.Reflection.BindingFlags.GetProperty, null, (object)view, null);
                if (orientStr != null && orientStr.Contains("Isometric")) continue;
            }
            catch { }

            try
            {
                // 激活视图 → 获取轮廓
                rawDoc.GetType().InvokeMember("ActivateView",
                    System.Reflection.BindingFlags.InvokeMethod, null, rawDoc, new object[] { viewName });

                double vx = 0, vy = 0, vw = 0.05, vh = 0.05;
                try
                {
                    var outlineObj = ((object)view).GetType().InvokeMember("GetOutline",
                        System.Reflection.BindingFlags.InvokeMethod, null, (object)view, null);
                    if (outlineObj is double[] outline && outline.Length >= 4)
                    {
                        vx = outline[0]; vy = outline[1];
                        vw = Math.Abs(outline[2] - outline[0]);
                        vh = Math.Abs(outline[3] - outline[1]);
                    }
                }
                catch { }

                double cx = vx + vw / 2.0, cy = vy + vh / 2.0;
                double textOffset = 0.013;

                // —— 水平标注: 左边缘 → 右边缘 ——
                try
                {
                    modelDoc.ClearSelection2(true);
                    modelDoc.Extension.SelectByRay(vx, cy, rayZ, 0, 0, -1, rayTol, 1, false, 0, 0);
                    modelDoc.Extension.SelectByRay(vx + vw, cy, rayZ, 0, 0, -1, rayTol, 1, true, 0, 0);
                    rawDoc.GetType().InvokeMember("AddDimension2",
                        System.Reflection.BindingFlags.InvokeMethod, null, rawDoc,
                        new object[] { cx, vy - textOffset, 0.0 });
                    modelDoc.ClearSelection2(true);
                }
                catch (Exception ex) { _log.Info($"水平标注失败 [{viewName}]: {ex.Message}"); }

                // —— 垂直标注: 下边缘 → 上边缘 ——
                try
                {
                    modelDoc.ClearSelection2(true);
                    modelDoc.Extension.SelectByRay(cx, vy, rayZ, 0, 0, -1, rayTol, 1, false, 0, 0);
                    modelDoc.Extension.SelectByRay(cx, vy + vh, rayZ, 0, 0, -1, rayTol, 1, true, 0, 0);
                    rawDoc.GetType().InvokeMember("AddDimension2",
                        System.Reflection.BindingFlags.InvokeMethod, null, rawDoc,
                        new object[] { vx - textOffset, cy, 0.0 });
                    modelDoc.ClearSelection2(true);
                }
                catch (Exception ex) { _log.Info($"垂直标注失败 [{viewName}]: {ex.Message}"); }

                done++;
                _log.Info($"长宽标注完成: {viewName}");
            }
            catch (Exception ex) { _log.Info($"标注失败 {viewName}: {ex.Message}"); }
        }

        try { modelDoc.ClearSelection2(true); } catch { }
        if (done > 0) _log.Info($"自动标注完成: {done}/{views.Count} 个视图");
        else _log.Warn("自动标注: 所有视图均失败");
    }

    /// <summary>获取 View 对象在 SW 中的名称</summary>
    private static string GetViewSwName(View view)
    {
        try
        {
            object nameObj = ((object)view).GetType().InvokeMember("Name",
                System.Reflection.BindingFlags.GetProperty, null, (object)view, null);
            return nameObj?.ToString() ?? "";
        }
        catch { return ""; }
    }

    /// <summary>插入 BOM 表（参考 VBA 宏: View.InsertBomTable4）</summary>
    /// <param name="bomTemplatePath">BOM 模板文件路径（.sldbomtbt），空字符串表示不使用模板</param>
    private void InsertBomTable(DrawingDoc drawDoc, View anchorView, int paperSize,
        string bomTemplatePath, double cornerMargin = 0.003)
    {
        try
        {
            if (anchorView == null) return;

            var (paperW, paperH) = GetPaperDimensions(paperSize, 1, 1);
            // BottomRight 锚点：表格底部锚定，自动向上生长
            double bomX = paperW - cornerMargin - 0.005; // X轴左移5mm
            double bomY = cornerMargin + 0.008 + 0.056; // 底部留 3mm + 表头约 8mm + Y轴上移56mm

            _log.Info($"BOM: 图纸={paperW * 1000:F0}×{paperH * 1000:F0}mm, 锚点=BottomRight({bomX * 1000:F0}, {bomY * 1000:F0})mm");

            string viewSwName = GetViewSwName(anchorView);
            var modelDoc = (ModelDoc2)(object)drawDoc;
            if (!string.IsNullOrEmpty(viewSwName))
            {
                modelDoc.Extension.SelectByID2(
                    viewSwName, "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0);
            }

            ((object)anchorView).GetType().InvokeMember("InsertBomTable4",
                System.Reflection.BindingFlags.InvokeMethod, null, (object)anchorView,
                new object[] {
                    false, bomX, bomY,
                    (int)swBOMConfigurationAnchorType_e.swBOMConfigurationAnchor_BottomRight,
                    (int)swBomType_e.swBomType_PartsOnly,
                    "", bomTemplatePath, false, 0, false
                });
            _log.Info("BOM 表已插入（仅限零件，BottomRight 锚点）");
        }
        catch (Exception ex)
        {
            _log.Warn($"BOM 插入失败(InsertBomTable4): {ex.Message}");

            // 回退: 尝试 InsertBomTable3（旧版 SW）
            try
            {
                var (paperW2, paperH2) = GetPaperDimensions(paperSize, 1, 1);
                double bomX2 = paperW2 * 0.545173;
                double bomY2 = paperH2 * 0.524880;

                ((object)drawDoc).GetType().InvokeMember("InsertBomTable3",
                    System.Reflection.BindingFlags.InvokeMethod, null, (object)drawDoc,
                    new object[] { bomTemplatePath, bomX2, bomY2, (int)swBOMConfigurationAnchorType_e.swBOMConfigurationAnchor_TopLeft,
                        (int)swBomType_e.swBomType_TopLevelOnly, 0, false, 0, "" });
                _log.Info("BOM 表已插入（回退:InsertBomTable3）");
            }
            catch (Exception ex2)
            {
                _log.Warn($"BOM 回退也失败: {ex2.Message}");
            }
        }
    }

    /// <summary>自动生成零件序号（参考 VBA 宏: CreateAutoBalloonOptions → AutoBalloon5）</summary>
    /// <remarks>
    /// SW2019+ 中 AutoBalloon5 接受 AutoBalloonOptions 对象（非4个独立参数）
    /// </remarks>
    /// <summary>获取 BOM 表格高度（优先 COM 属性，回退行数估算）</summary>
    private static double GetBomTableHeight(View anchorView, DrawingDoc drawDoc, double paperW)
    {
        try
        {
            // 方式1: anchorView.GetBomTable → TableAnnotation.Height
            var bomTable = ((object)anchorView).GetType().InvokeMember("GetBomTable",
                System.Reflection.BindingFlags.InvokeMethod, null, (object)anchorView, null);
            if (bomTable != null)
            {
                try
                {
                    object h = bomTable.GetType().InvokeMember("Height",
                        System.Reflection.BindingFlags.GetProperty, null, bomTable, null);
                    if (h != null) { double v = Convert.ToDouble(h); if (v > 0.001) return v; }
                }
                catch { }
                // RowCount 估算
                try
                {
                    object rc = bomTable.GetType().InvokeMember("RowCount",
                        System.Reflection.BindingFlags.GetProperty, null, bomTable, null);
                    int rows = Convert.ToInt32(rc);
                    if (rows > 0) return rows * 0.008 + 0.008;
                }
                catch { }
            }
        }
        catch { }

        // 方式2: 从 drawDoc 获取所有注解，找到 BOM 表
        try
        {
            var modelDoc = (ModelDoc2)(object)drawDoc;
            var ann = modelDoc.GetFirstAnnotation();
            while (ann != null)
            {
                try
                {
                    int annType = (int)ann.GetType().InvokeMember("GetType",
                        System.Reflection.BindingFlags.InvokeMethod, null, ann, null);
                    if (annType == 36) // swTableAnnotation = 36
                    {
                        object h = ann.GetType().InvokeMember("Height",
                            System.Reflection.BindingFlags.GetProperty, null, ann, null);
                        if (h != null) { double v = Convert.ToDouble(h); if (v > 0.001) return v; }
                    }
                }
                catch { }
                try { ann = ann.GetType().InvokeMember("GetNext", System.Reflection.BindingFlags.InvokeMethod, null, ann, null) as object; }
                catch { ann = null; }
            }
        }
        catch { }

        // 回退默认高度
        return 0;
    }

    /// <summary>调整 BOM 表格位置</summary>
    private static void RepositionBomTable(View anchorView, DrawingDoc drawDoc, double x, double y)
    {
        try
        {
            var bomTable = ((object)anchorView).GetType().InvokeMember("GetBomTable",
                System.Reflection.BindingFlags.InvokeMethod, null, (object)anchorView, null);
            if (bomTable != null)
            {
                bomTable.GetType().InvokeMember("SetPosition",
                    System.Reflection.BindingFlags.InvokeMethod, null, bomTable,
                    new object[] { x, y, 0 });
                return;
            }
        }
        catch { }
        // 回退：遍历注解找 BOM 表
        try
        {
            var modelDoc = (ModelDoc2)(object)drawDoc;
            var ann = modelDoc.GetFirstAnnotation();
            while (ann != null)
            {
                try
                {
                    int annType = (int)ann.GetType().InvokeMember("GetType",
                        System.Reflection.BindingFlags.InvokeMethod, null, ann, null);
                    if (annType == 36)
                    {
                        ann.GetType().InvokeMember("SetPosition",
                            System.Reflection.BindingFlags.InvokeMethod, null, ann,
                            new object[] { x, y, 0 });
                        return;
                    }
                }
                catch { }
                try { ann = ann.GetType().InvokeMember("GetNext", System.Reflection.BindingFlags.InvokeMethod, null, ann, null) as object; }
                catch { ann = null; }
            }
        }
        catch { }
    }

    private void InsertAutoBalloons(DrawingDoc drawDoc, ModelDoc2 modelDoc, string mainViewSwName)
    {
        try
        {
            // Step 1: 选中主视图（参考 VBA 宏: ActivateView + SelectByID2）
            if (!string.IsNullOrEmpty(mainViewSwName))
            {
                try
                {
                    ((object)drawDoc).GetType().InvokeMember("ActivateView",
                        System.Reflection.BindingFlags.InvokeMethod, null, (object)drawDoc,
                        new object[] { mainViewSwName });
                }
                catch { /* ActivateView 非关键步骤 */ }

                try
                {
                    modelDoc.Extension.SelectByID2(
                        mainViewSwName, "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0);
                }
                catch { /* SelectByID2 非关键步骤 */ }
            }

            // Step 2: 创建 AutoBalloonOptions 并配置属性（参考 VBA 宏参数）
            object balloonOpts = ((object)drawDoc).GetType().InvokeMember("CreateAutoBalloonOptions",
                System.Reflection.BindingFlags.InvokeMethod, null, (object)drawDoc, null);

            if (balloonOpts != null)
            {
                // 设置属性（与 VBA 宏一致）
                SetComProperty(balloonOpts, "Layout", 1);                  // 方形布局
                SetComProperty(balloonOpts, "ReverseDirection", false);
                SetComProperty(balloonOpts, "IgnoreMultiple", true);
                SetComProperty(balloonOpts, "InsertMagneticLine", true);
                SetComProperty(balloonOpts, "LeaderAttachmentToFaces", false);
                SetComProperty(balloonOpts, "Style", 10);                   // 默认样式
                SetComProperty(balloonOpts, "Size", 2);                     // 字号
                SetComProperty(balloonOpts, "EditBalloonOption", 1);
                SetComProperty(balloonOpts, "EditBalloons", 1);
                SetComProperty(balloonOpts, "UpperTextContent", 1);
                SetComProperty(balloonOpts, "UpperText", "");
                SetComProperty(balloonOpts, "Layername", "FORMAT");
                SetComProperty(balloonOpts, "ItemNumberStart", 1);
                SetComProperty(balloonOpts, "ItemNumberIncrement", 1);
                SetComProperty(balloonOpts, "ItemOrder", 0);

                // Step 3: 调用 AutoBalloon5（SW2019+ 接受 options 对象）
                ((object)drawDoc).GetType().InvokeMember("AutoBalloon5",
                    System.Reflection.BindingFlags.InvokeMethod, null, (object)drawDoc,
                    new object[] { balloonOpts });
            }

            // Step 4: 清除选择
            try { modelDoc.ClearSelection2(true); } catch { }

            _log.Info("零件序号已生成");
        }
        catch (Exception ex)
        {
            _log.Warn($"零件序号生成失败(options方式): {ex.Message}");

            // 回退: SW2013-2018 旧版 API（4个独立参数）
            try
            {
                ((object)drawDoc).GetType().InvokeMember("AutoBalloon5",
                    System.Reflection.BindingFlags.InvokeMethod, null, (object)drawDoc,
                    new object[] { 0, 1, false, "" });
                _log.Info("零件序号已生成（回退:4参数方式）");
            }
            catch (Exception ex2)
            {
                _log.Warn($"零件序号回退也失败(4参数): {ex2.Message}");
            }
        }
    }

    /// <summary>通过 COM IDispatch 设置属性值</summary>
    private static void SetComProperty(object target, string name, object value)
    {
        try
        {
            target.GetType().InvokeMember(name,
                System.Reflection.BindingFlags.SetProperty, null, target,
                new object[] { value });
        }
        catch { /* 属性写入失败非致命，跳过 */ }
    }

    /// <summary>插入中心线/中心标记</summary>
    /// <remarks>
    /// View.InsertCenterMarks 在 SW2014 已废弃，使用 DrawingDoc.AutoInsertCenterMarks 替代
    /// </remarks>
    private void InsertCenterMarks(DrawingDoc drawDoc, List<View> views)
    {
        if (views == null || views.Count == 0) return;
        var modelDoc = (ModelDoc2)(object)drawDoc;
        object rawDoc = (object)drawDoc;

        foreach (var view in views)
        {
            if (view == null) continue;
            string viewName = GetViewSwName(view);
            if (string.IsNullOrWhiteSpace(viewName)) continue;

            // 跳过轴测图
            try
            {
                string orientStr = (string)((object)view).GetType().InvokeMember("Orientation3",
                    System.Reflection.BindingFlags.GetProperty, null, (object)view, null);
                if (orientStr != null && orientStr.Contains("Isometric")) continue;
            }
            catch { }

            try
            {
                // 参考 VBA 宏: ActivateView → ActiveDrawingView → AutoInsertCenterMarks
                rawDoc.GetType().InvokeMember("ActivateView",
                    System.Reflection.BindingFlags.InvokeMethod, null, rawDoc,
                    new object[] { viewName });

                object activeView = rawDoc.GetType().InvokeMember("ActiveDrawingView",
                    System.Reflection.BindingFlags.GetProperty, null, rawDoc, null);

                if (activeView != null)
                {
                    // AutoInsertCenterMarks(1, 11, True, True, True, 0.005, True, True, 0)
                    activeView.GetType().InvokeMember("AutoInsertCenterMarks",
                        System.Reflection.BindingFlags.InvokeMethod, null, activeView,
                        new object[] { 1, 11, true, true, true, 0.005, true, true, 0 });
                    _log.Info($"中心线已插入: {viewName}");
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"中心线插入失败 [{viewName}]: {ex.Message}");
            }
            finally
            {
                try { modelDoc.ClearSelection2(true); } catch { }
            }
        }
    }

    #endregion

    #region 布局计算

    /// <summary>根据模型尺寸自动计算适配比例（不改变用户选择的图纸大小）</summary>
    private static (int paperSize, int scaleNum, int scaleDen) AutoFitPaperAndScale(
        ModelDoc2 swModel, DrawingOptions options)
    {
        // 保持用户选择的图纸大小不变，只自动调整比例
        int paperSize = options.PaperSize;

        // 获取模型包围盒
        double w = 1.0, h = 1.0, d = 1.0;
        try
        {
            if (swModel is PartDoc partDoc)
            {
                object boxObj = partDoc.GetPartBox(true);
                if (boxObj is double[] box && box.Length >= 6)
                {
                    w = Math.Max(0.001, Math.Abs(box[3] - box[0]));
                    h = Math.Max(0.001, Math.Abs(box[4] - box[1]));
                    d = Math.Max(0.001, Math.Abs(box[5] - box[2]));
                }
            }
            else if (swModel is AssemblyDoc assyDoc)
            {
                object boxObj = assyDoc.GetBox((int)swBoundingBoxOptions_e.swBoundingBoxIncludeRefPlanes);
                if (boxObj is double[] box && box.Length >= 6)
                {
                    w = Math.Max(0.001, Math.Abs(box[3] - box[0]));
                    h = Math.Max(0.001, Math.Abs(box[4] - box[1]));
                    d = Math.Max(0.001, Math.Abs(box[5] - box[2]));
                }
            }
        }
        catch { /* 使用默认值 */ }

        // 图纸可用区域（m）：预留边框和标题栏
        double[] paperAreas = { 1.15, 0.78, 0.80, 0.55, 0.55, 0.38, 0.38, 0.26, 0.25, 0.18 };

        // 三视图布局: 前视+右视 占宽度，前视+上视 占高度
        double layoutWidth = w + d + 0.02;
        double layoutHeight = h + d + 0.02;

        double availW = paperAreas[paperSize * 2];
        double availH = paperAreas[paperSize * 2 + 1];

        // 检查 1:1 能否放下
        if (layoutWidth <= availW && layoutHeight <= availH)
            return (paperSize, 1, 1);

        // 缩小比例，找到适合的比例分母（1:2 到 1:10）
        for (int denom = 2; denom <= 10; denom++)
        {
            double scaledW = layoutWidth / denom;
            double scaledH = layoutHeight / denom;
            if (scaledW <= availW && scaledH <= availH)
                return (paperSize, 1, denom);
        }

        // 默认: 1:1（放不下也保持图纸大小不变）
        return (paperSize, 1, 1);
    }

    /// <summary>获取标准图纸尺寸（米）</summary>
    private static (double w, double h) GetPaperDimensions(int paperSize, int scaleNum, int scaleDen)
    {
        (double w, double h) = paperSize switch
        {
            0 => (1.189, 0.841), // A0
            1 => (0.841, 0.594), // A1
            2 => (0.594, 0.420), // A2
            3 => (0.420, 0.297), // A3
            4 => (0.297, 0.210), // A4
            _ => (0.420, 0.297),
        };
        return (w, h);
    }

    /// <summary>模板可能自带固定尺寸，用 COM 反射强制修正 Sheet 大小</summary>
    private static void FixSheetSize(DrawingDoc drawDoc, double paperW, double paperH)
    {
        try
        {
            object sheetObj = ((object)drawDoc).GetType().InvokeMember("GetCurrentSheet",
                System.Reflection.BindingFlags.InvokeMethod, null, drawDoc, null);
            if (sheetObj != null)
            {
                // swDwgPaperA0..A4 + UserDefined(12)
                sheetObj.GetType().InvokeMember("SetSize",
                    System.Reflection.BindingFlags.InvokeMethod, null, sheetObj,
                    new object[] { 12, paperW, paperH, 0, false });
            }
        }
        catch { /* 非关键步骤，失败不影响 */ }
    }

    /// <summary>计算视图布局位置（基于图纸尺寸，单位: 米）</summary>
    private List<(double x, double y)> CalculateViewPositions(
        List<string> viewNames, int paperSize, int orientation)
    {
        var positions = new List<(double x, double y)>();
        var (paperW, paperH) = GetPaperDimensions(paperSize, 1, 1);

        // 图纸边距（留白）
        double margin = paperSize <= 2 ? 0.03 : 0.02;
        double spacing = paperSize <= 2 ? 0.04 : 0.03;

        // 视图可用区域（减去边距和标题栏）
        double availW = paperW - margin * 2;
        double availH = paperH - margin * 2 - 0.04; // 底部留标题栏空间

        // 标准三视图 + 轴测图布局
        //  [Top]       [Iso]
        //  [Front]     [Right]
        double frontX = margin;
        double frontY = margin;

        // 每个视图约占 1/3 到 1/2 的可用空间
        double viewW = availW * 0.32;
        double viewH = availH * 0.35;

        foreach (var vn in viewNames)
        {
            double x, y;
            switch (vn)
            {
                case "*Front":
                case "*Back":
                    x = frontX; y = frontY;
                    break;
                case "*Top":
                    x = frontX; y = frontY + viewH + spacing;
                    break;
                case "*Right":
                    x = frontX + viewW + spacing; y = frontY;
                    break;
                case "*Left":
                    x = Math.Max(margin, frontX - viewW - spacing); y = frontY;
                    break;
                case "*Bottom":
                    x = frontX; y = Math.Max(margin, frontY - viewH - spacing);
                    break;
                case "*Isometric":
                    // 轴测图放右上角，确保不超出图纸
                    x = Math.Min(frontX + viewW * 1.1 + spacing, paperW - viewW * 0.6 - margin);
                    y = Math.Min(frontY + viewH * 0.8 + spacing, paperH - viewH * 0.5 - margin);
                    break;
                default:
                    x = frontX; y = frontY;
                    break;
            }
            positions.Add((x, y));
        }

        _log.Info($"视图布局: 图纸={paperW:F3}x{paperH:F3}m, 边距={margin:F3}, 间距={spacing:F3}");
        return positions;
    }

    /// <summary>插入投影视图（使用 CreateUnfoldedViewAt3，复用 rawDoc）</summary>
    private View InsertProjectedView(object rawDoc, double x, double y, string viewNameLog)
    {
        try
        {
            object result = rawDoc.GetType().InvokeMember("CreateUnfoldedViewAt3",
                System.Reflection.BindingFlags.InvokeMethod, null, rawDoc,
                new object[] { x, y, 0, false });

            if (result is View view) return view;
        }
        catch (Exception ex)
        {
            _log.Info($"  CreateUnfoldedViewAt3 [{viewNameLog}]: {ex.InnerException?.Message ?? ex.Message}");
        }

        // 回退: 使用整数 0 代替 bool false（某些 SW 版本的参数签名不同）
        try
        {
            object result = rawDoc.GetType().InvokeMember("CreateUnfoldedViewAt3",
                System.Reflection.BindingFlags.InvokeMethod, null, rawDoc,
                new object[] { x, y, 0, 0 });

            if (result is View view) return view;
        }
        catch { }

        return null;
    }

    /// <summary>获取 raw COM 绘图文档（用于 InvokeMember 调用 ModelDoc2 方法）</summary>
    private object GetRawDrawingDoc()
    {
        // 必须使用当前 addin 绑定的 SolidWorks 实例，避免拿到不同的 COM 上下文导致视图选择/投影视图创建失败
        var swApp = GetSwApplication();
        return swApp?.ActiveDoc;
    }

    /// <summary>视图名称转中文</summary>
    private static string ViewNameToChinese(string viewName) => viewName switch
    {
        "*Front" => "主视图(前)",
        "*Top" => "上视图",
        "*Right" => "右视图",
        "*Left" => "左视图",
        "*Bottom" => "下视图",
        "*Back" => "主视图(后)",
        "*Isometric" => "轴测图",
        _ => viewName
    };

    #endregion
    #region sw宏创建投影视图
//    Dim swApp As Object

//Dim Part As Object
//Dim boolstatus As Boolean
//Dim longstatus As Long, longwarnings As Long

//Sub main()

//Set swApp = Application.SldWorks

//Set Part = swApp.ActiveDoc

//' New Document
//Dim swSheetWidth As Double
//swSheetWidth = 0.42
//Dim swSheetHeight As Double
//swSheetHeight = 0.297
//Set Part = swApp.NewDocument("F:\DRW\StandPart\SW模板\A3.drwdot", 12, swSheetWidth, swSheetHeight)
//Dim swDrawing As DrawingDoc
//Set swDrawing = Part
//Set swDrawing = Part
//Dim swSheet As sheet
//Set swSheet = swDrawing.GetCurrentSheet()
//swSheet.SetProperties2 12, 12, 1, 2, False, swSheetWidth, swSheetHeight, True
//swSheet.SetTemplateName "E:\soild\自定义模板\A3横(国标).slddrt"
//swSheet.ReloadTemplate True
//swApp.ActivateDoc2 "工程图3 - 图纸1", False, longstatus
//Set Part = swApp.ActiveDoc
//Dim myView As Object
//Set myView = Part.CreateDrawViewFromModelView3("F:\NBHS\Cuter\63飞刀切割机\63压筒.SLDPRT", "*前视", 0.177517628948421, 0.177942646370023, 0)
//boolstatus = Part.Extension.SelectByID2("工程图视图1", "DRAWINGVIEW", 0, 0, 0, False, 0, Nothing, 0)
//boolstatus = Part.ActivateView("工程图视图1")
//Set myView = Part.CreateUnfoldedViewAt3(0.332889666419146, 0.177942646370023, 0, False)
//Part.ClearSelection2 True
//boolstatus = Part.Extension.SelectByID2("工程图视图1", "DRAWINGVIEW", 0, 0, 0, False, 0, Nothing, 0)
//Set myView = Part.CreateUnfoldedViewAt3(4.62672776603644E-02, 0.177942646370023, 0, False)
//Part.ClearSelection2 True
//boolstatus = Part.Extension.SelectByID2("工程图视图1", "DRAWINGVIEW", 0, 0, 0, False, 0, Nothing, 0)
//Set myView = Part.CreateUnfoldedViewAt3(0.177517628948421, 0.272116547072599, 0, False)
//Part.ClearSelection2 True
//boolstatus = Part.Extension.SelectByID2("工程图视图1", "DRAWINGVIEW", 0, 0, 0, False, 0, Nothing, 0)
//Set myView = Part.CreateUnfoldedViewAt3(0.177517628948421, 6.67700515222482E-02, 0, False)
//Part.ClearSelection2 True
//boolstatus = Part.Extension.SelectByID2("工程图视图1", "DRAWINGVIEW", 0, 0, 0, False, 0, Nothing, 0)
//Part.ClearSelection2 True
//End Sub

    #endregion 
}
