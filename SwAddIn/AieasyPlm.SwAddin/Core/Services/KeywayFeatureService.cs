using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>
/// 键槽特征服务：在选中的圆柱面上创建平键键槽（拉伸切除）。
/// 支持"轴键槽"（外圆柱面/轴）与"孔键槽"（内圆柱面/毂）两种模式。
/// 标准尺寸来源：GB/T 1096 普通平键（Config/features/flatkey-sizes.json）。
/// </summary>
public class KeywayFeatureService
{
    private readonly LogService _log;
    private List<KeywayStandard> _standards;

    public KeywayFeatureService(LogService log) { _log = log; }

    #region 数据模型

    /// <summary>一条 GB/T 1096 平键标准尺寸记录。字段名对应 flatkey-sizes.json 中的中文键。</summary>
    public class KeywayStandard
    {
        /// <summary>轴公称直径范围，例如 "6~8"、"&gt;8~10"。</summary>
        public string ShaftDiaRange { get; set; }

        /// <summary>键尺寸 b×h 字符串，例如 "2×2"。</summary>
        public string KeySize { get; set; }

        /// <summary>键槽宽度 b (mm)。</summary>
        public double KeyWidth { get; set; }

        /// <summary>键高度 h (mm)。</summary>
        public double KeyHeight { get; set; }

        /// <summary>轴槽深 t1 (mm)。</summary>
        public double ShaftDepthT1 { get; set; }

        /// <summary>毂槽深 t2 (mm)。</summary>
        public double HubDepthT2 { get; set; }

        /// <summary>范围下限（含），单位 mm；用于查表。</summary>
        public double RangeMin { get; set; }

        /// <summary>范围上限（含），单位 mm。</summary>
        public double RangeMax { get; set; }
    }

    /// <summary>查找到的键槽尺寸结果。</summary>
    public class KeywayDimensions
    {
        public double KeyWidth { get; set; }
        public double KeyHeight { get; set; }
        /// <summary>槽深（轴 t1 或孔 t2），单位 mm。</summary>
        public double GrooveDepth { get; set; }
        /// <summary>键槽长度 L (mm)，默认为 1.5*d 作为初始值。</summary>
        public double KeyLength { get; set; }
        public string StandardLabel { get; set; }
    }

    #endregion

    #region 标准加载 / 查询

    private static string ConfigPath => Path.Combine(
        Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location)
            ?? AppDomain.CurrentDomain.BaseDirectory,
        "Config", "features", "flatkey-sizes.json");

    public List<KeywayStandard> LoadStandards()
    {
        if (_standards != null) return _standards;
        _standards = new List<KeywayStandard>();
        try
        {
            if (!File.Exists(ConfigPath))
            {
                _log.Warn($"键槽标准文件不存在: {ConfigPath}");
                return _standards;
            }

            var raw = File.ReadAllText(ConfigPath);
            var arr = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(raw)
                      ?? new List<Dictionary<string, object>>();

            foreach (var row in arr)
            {
                var entry = new KeywayStandard
                {
                    ShaftDiaRange = row.TryGetValue("轴的公称直径d", out var r) ? r?.ToString()?.Trim() : "",
                    KeySize = row.TryGetValue("键尺寸b×h", out var ks) ? ks?.ToString()?.Trim() : "",
                };
                Double.TryParse(ReadJsonNumber(row, "宽度b_基本尺寸"), out double b); entry.KeyWidth = b;
                Double.TryParse(ReadJsonNumber(row, "深度_轴t1_基本尺寸"), out double t1); entry.ShaftDepthT1 = t1;
                Double.TryParse(ReadJsonNumber(row, "深度_毂t2_基本尺寸"), out double t2); entry.HubDepthT2 = t2;

                // 解析 h（从 "b×h" 字符串中取 × 后面的数字）
                if (!string.IsNullOrEmpty(entry.KeySize) && entry.KeySize.Contains("×"))
                {
                    var parts = entry.KeySize.Split('×');
                    double h = 0;
                    if (parts.Length >= 2) double.TryParse(parts[1], out h);
                    entry.KeyHeight = h;
                }
                if (entry.KeyHeight == 0) entry.KeyHeight = Math.Max(b, 2); // 回退

                ParseRange(entry.ShaftDiaRange, out double rmin, out double rmax);
                entry.RangeMin = rmin;
                entry.RangeMax = rmax;

                if (entry.KeyWidth > 0) _standards.Add(entry);
            }
            _log.Info($"加载平键标准: {_standards.Count} 条 (b 范围 {_standards.Min(s => s.KeyWidth)}~{_standards.Max(s => s.KeyWidth)} mm)");
        }
        catch (Exception ex)
        {
            _log.Error($"加载平键标准失败: {ex.Message}");
        }
        return _standards;
    }

    /// <summary>根据检测到的圆柱面直径和键槽类型查表，返回最匹配的键槽尺寸。</summary>
    public KeywayDimensions Lookup(double diameterMm, bool isShaftKeyway, double lengthMm = 0)
    {
        var list = LoadStandards();
        KeywayStandard best = null;
        double bestScore = double.MaxValue;
        foreach (var s in list)
        {
            // 精确命中范围优先
            if (diameterMm >= s.RangeMin - 1e-6 && diameterMm <= s.RangeMax + 1e-6)
            {
                best = s; break;
            }
            // 否则取距离区间最近的
            double dist = diameterMm < s.RangeMin ? s.RangeMin - diameterMm : diameterMm - s.RangeMax;
            if (dist < bestScore) { bestScore = dist; best = s; }
        }
        if (best == null) return null;

        double depth = isShaftKeyway ? best.ShaftDepthT1 : best.HubDepthT2;
        // 长度默认：1.5 * 直径（且 ≥ 键宽 b*2）
        double L = lengthMm > 0 ? lengthMm : Math.Max(best.KeyWidth * 2, Math.Round(diameterMm * 1.5, 1));

        return new KeywayDimensions
        {
            KeyWidth = best.KeyWidth,
            KeyHeight = best.KeyHeight,
            GrooveDepth = depth,
            KeyLength = L,
            StandardLabel = $"GB/T 1096 {best.KeySize}  d={best.ShaftDiaRange}"
        };
    }

    private static string ReadJsonNumber(Dictionary<string, object> row, string key)
    {
        if (!row.TryGetValue(key, out var v) || v == null) return "";
        // 某些字段可能被 Newtonsoft 解析为 long/double/JValue，统一 ToString
        return v.ToString().Trim();
    }

    /// <summary>解析 "6~8"、"&gt;8~10" 这样的范围字符串。</summary>
    private static void ParseRange(string text, out double rmin, out double rmax)
    {
        rmin = 0; rmax = 0;
        if (string.IsNullOrWhiteSpace(text)) return;
        string t = text.Replace(" ", "").Replace("＞", ">");
        // 去掉前缀 >
        int tilde = t.IndexOf('~');
        if (tilde < 0) return;
        string left = t.Substring(0, tilde).TrimStart('>', '≥');
        string right = t.Substring(tilde + 1);
        double.TryParse(left, out rmin);
        double.TryParse(right, out rmax);
        // 对于 ">8~10"，rmin 实际上是 8（不含），这里简化处理
    }

    #endregion

    #region 几何检测（复用 GrooveFeatureService 的检测逻辑）

    /// <summary>检测当前选中的圆柱面，返回几何信息（复用 GrooveFeatureService 的圆柱面检测）。</summary>
    public GrooveFeatureService.CylinderFaceInfo TryDetectSelectedCylinderFace()
    {
        try
        {
            var g = new GrooveFeatureService(_log);
            return g.TryDetectSelectedCylinderFace();
        }
        catch (Exception ex)
        {
            _log.Warn($"键槽: 圆柱面检测失败: {ex.Message}");
            return null;
        }
    }

    #endregion

    #region 特征创建

    /// <summary>
    /// 在选中的圆柱面上创建键槽拉伸切除。
    /// 键槽位于圆柱面轴向中点（可通过 offsetMm 沿轴偏移）。
    /// </summary>
    /// <param name="dim">已计算的键槽尺寸（宽 b、长 L、槽深 t）。</param>
    /// <param name="faceInfo">检测到的圆柱面信息。</param>
    /// <param name="isShaftKeyway">true=轴键槽（外圆柱/向材料内切除），false=孔键槽（内圆柱）。</param>
    /// <param name="offsetMm">沿轴线方向的偏移（mm）。</param>
    public bool CreateKeywayFeature(KeywayDimensions dim, GrooveFeatureService.CylinderFaceInfo faceInfo,
        bool isShaftKeyway, double offsetMm = 0)
    {
        if (faceInfo == null) { _log.Warn("键槽: faceInfo 为空"); return false; }
        if (dim == null) { _log.Warn("键槽: 尺寸为空"); return false; }

        try
        {
            ModelDoc2 model = GetModelDoc2();
            if (model == null) { _log.Warn("键槽: 无活动文档"); return false; }

            // 几何单位：米
            double R = faceInfo.Radius;                  // 圆柱半径
            double b = dim.KeyWidth / 1000.0;            // 键宽
            double L = dim.KeyLength / 1000.0;           // 键槽长
            // 对于孔键槽，强制将长度设置为圆柱面轴向长度（贯穿整个圆柱面）
            if (!isShaftKeyway && faceInfo != null && faceInfo.AxialLength > 1e-9)
            {
                L = faceInfo.AxialLength; // 米
            }
            double t = dim.GrooveDepth / 1000.0;         // 槽深
            double[] M = { faceInfo.MidX, faceInfo.MidY, faceInfo.MidZ };
            double[] A = Normalize(new[] { faceInfo.AxisX, faceInfo.AxisY, faceInfo.AxisZ });

            // 构造参考向量
            double[] refV = Math.Abs(A[2]) < 0.9 ? new[] { 0.0, 0.0, 1.0 } : new[] { 0.0, 1.0, 0.0 };
            double[] U = Normalize(Cross(A, refV)); // 切向（垂直于 A）
            if (Length(U) < 1e-8) { U = Normalize(Cross(A, new[] { 1.0, 0.0, 0.0 })); }
            double[] N; // 径向朝外（键槽开口方向）
            if (isShaftKeyway)
            {
                // 轴键槽：切向 U 沿轴向垂直方向；径向朝外侧
                // 选择与 U、A 垂直的方向作为键槽"顶方向"——让键槽开口沿 +U（朝 U 方向开口）
                // 即：切除区域在 U 反方向一侧，槽底 = R - t
                // 为简化，让键槽开口沿 +U 方向（朝外）—— 对轴而言，+U 方向即从轴心向外
                N = U;
            }
            else
            {
                // 孔键槽：开口朝孔壁外侧（远离轴线的方向），即径向朝外的方向就是 -U
                // 但孔的径向朝外是离开轴线的方向，这里仍用 U 的反方向（与轴镜像）
                N = U;
            }

            // 槽底半径位置
            double rBottom;
            if (isShaftKeyway)
            {
                // 轴：槽底位于 R - t 处（从轴表面向里切 t 深）
                rBottom = R - t;
            }
            else
            {
                // 孔：槽底位于 R + t 处（从孔壁向外切 t 深，材料在孔外）
                rBottom = R + t;
            }

            // 槽开口处 r（圆柱面半径）
            double rSurface = R;

            // 沿轴向偏移
            double[] Mc = { M[0] + A[0] * (offsetMm / 1000.0), M[1] + A[1] * (offsetMm / 1000.0), M[2] + A[2] * (offsetMm / 1000.0) };

            IModelDocExtension ext = model.Extension;
            IFeatureManager featMgr = model.FeatureManager;
            ISketchManager sketchMgr = model.SketchManager;

            // 1. 创建基准面：过 Mc 点，法向 = A（即垂直于轴线、过圆柱中点的平面）
            //    构造三点：原点 Mc + 沿 U 1mm 点 + 沿 A 1mm 点
            double[] p0 = Mc;
            double[] p1 = Add(Mc, Mul(U, 0.01));
            double[] p2 = Add(Mc, Mul(A, 0.01));
            object plane = model.CreatePlaneFixed2(p0, p1, p2, false);
            if (plane == null) { _log.Warn("键槽: 创建基准面失败"); return false; }

            string planeName = GetLastFeatureNameOfType(featMgr, "RefPlane");
            if (string.IsNullOrEmpty(planeName)) { _log.Warn("键槽: 获取基准面名称失败"); return false; }

            // 2. 在基准面上绘制矩形草图
            model.ClearSelection2(true);
            ext.SelectByID2(planeName, "PLANE", 0.0, 0.0, 0.0, false, 0, null, 0);
            model.InsertSketch2(true);

            ISketch sketch = model.GetActiveSketch2() as ISketch;
            if (sketch == null) { _log.Warn("键槽: 激活草图为空"); return false; }

            bool origAddToDB = sketchMgr.AddToDB;
            bool origDisplay = sketchMgr.DisplayWhenAdded;
            sketchMgr.AddToDB = true;
            sketchMgr.DisplayWhenAdded = false;

            try
            {
                // 草图坐标系：原点在 Mc 处，Y 轴 = A（轴线），X 轴 = U（键槽开口方向）
                // 矩形四角（在局部坐标 X-Y 中，X 为径向/U，Y 为轴向/A）：
                //   沿轴向长度 L：由拉伸深度控制（双向拉伸），草图在轴向上以 L/2 为偏移；
                //   沿键宽：使用 b（键宽）作为横向尺寸。
                double halfL = L / 2.0;
                double halfB = b / 2.0;
                double xOuter = isShaftKeyway ? rSurface + 0.002 : rBottom + 0.002; // 空气侧延长，确保切穿
                double xInner = isShaftKeyway ? rBottom : rSurface - 0.002;

                double x0 = Math.Min(xInner, xOuter);
                double x1 = Math.Max(xInner, xOuter);

                // 四个角点（X,Y）：Y 方向代表轴向长度，使用 halfL；X 方向代表径向，使用 rBottom~rSurface 区间。
                var q1 = new[] { x0, -halfL };
                var q2 = new[] { x0, halfL };
                var q3 = new[] { x1, halfL };
                var q4 = new[] { x1, -halfL };

                var l1 = sketchMgr.CreateLine(q1[0], q1[1], 0.0, q2[0], q2[1], 0.0);
                var l2 = sketchMgr.CreateLine(q2[0], q2[1], 0.0, q3[0], q3[1], 0.0);
                var l3 = sketchMgr.CreateLine(q3[0], q3[1], 0.0, q4[0], q4[1], 0.0);
                var l4 = sketchMgr.CreateLine(q4[0], q4[1], 0.0, q1[0], q1[1], 0.0);
                if (l1 == null || l2 == null || l3 == null || l4 == null)
                {
                    _log.Warn("键槽: 草图矩形创建失败");
                    return false;
                }
            }
            finally
            {
                sketchMgr.AddToDB = origAddToDB;
                sketchMgr.DisplayWhenAdded = origDisplay;
            }

            // 退出草图
            model.InsertSketch2(true);
            string sketchName = GetLastFeatureNameOfType(featMgr, "ProfileFeature");
            if (string.IsNullOrEmpty(sketchName)) { _log.Warn("键槽: 获取草图名称失败"); return false; }

            // 3. 拉伸切除：沿轴线方向双向拉伸（长度 = L，完全贯穿圆柱）
            model.ClearSelection2(true);
            bool selOk = ext.SelectByID2(sketchName, "SKETCH", 0.0, 0.0, 0.0, false, 0, null, 0);
            if (!selOk) { _log.Warn("键槽: 选择草图失败"); return false; }

            // 拉伸深度：沿轴线方向，需足够长以切穿圆柱（取 L * 2 以覆盖）
            double depth = Math.Max(L + 0.005, faceInfo.Radius * 2); // 双保险：至少等于直径
            // 某些 SolidWorks Interop 版本的 FeatureCut3 签名可能不同，直接调用可能导致编译时参数不匹配。
            // 使用反射动态调用以兼容不同 PIA 版本。
            IFeature cutFeat = null;
            try
            {
                var fmType = featMgr.GetType();
                object[] prepared = new object[] {
                    false,       // SingleDirection -> 双向拉伸
                    false,       // FlipSideToCut
                    false,       // Flip
                    0,           // EndCond (0 = Blind)
                    0,           // EndCond2 (0 = Blind)
                    b/2.0,       // Depth1 (沿拉伸法向的一侧深度，使用键宽的一半)
                    b/2.0,       // Depth2 (另一侧深度)
                    false,       // DraftOn
                    false,       // DraftOn2
                    false,       // DraftOutward
                    false,       // DraftOutward2
                    0.0,         // DraftAngle
                    0.0,         // DraftAngle2
                    false,       // TranslateIntoPart
                    false,       // MergeResult
                    false,       // PropagateFeature
                    false,       // UseFeatScope
                    false,       // UseAutoSelect
                    false,       // AssemblyFeatureScope
                    false,       // AutoSelectComponents
                    false,       // PropagateFeatureToParts
                    0,           // T0
                    0.0,         // StartOffset
                    false        // FlipStartOffset
                };

                // 查找与我们准备的参数最匹配的重载：优先选取参数数量最多且每个参数都可转换为目标类型的重载
                var methods = fmType.GetMethods().Where(m => m.Name == "FeatureCut3").ToArray();
                MethodInfo best = null;
                object[] bestArgs = null;
                foreach (var m in methods)
                {
                    var ps = m.GetParameters();
                    var args = new object[ps.Length];
                    bool ok = true;
                    for (int i = 0; i < ps.Length; i++)
                    {
                        var paramType = ps[i].ParameterType;
                        bool isByRef = paramType.IsByRef;
                        var elemType = isByRef ? paramType.GetElementType() : paramType;
                        object val = i < prepared.Length ? prepared[i] : null;
                        if (val == null)
                        {
                            // 对于缺省或 null 值：值类型使用默认构造，引用类型使用 null
                            if (elemType.IsValueType)
                            {
                                try { args[i] = Activator.CreateInstance(elemType); }
                                catch { ok = false; break; }
                            }
                            else { args[i] = null; }
                            continue;
                        }
                        try
                        {
                            var convType = Nullable.GetUnderlyingType(elemType) ?? elemType;
                            if (convType.IsEnum) args[i] = Enum.ToObject(convType, Convert.ToInt32(val));
                            else if (convType == typeof(double)) args[i] = Convert.ToDouble(val);
                            else if (convType == typeof(float)) args[i] = Convert.ToSingle(val);
                            else if (convType == typeof(int)) args[i] = Convert.ToInt32(val);
                            else if (convType == typeof(bool)) args[i] = Convert.ToBoolean(val);
                            else if (convType == typeof(object)) args[i] = val;
                            else args[i] = Convert.ChangeType(val, convType);
                        }
                        catch
                        {
                            ok = false; break;
                        }
                    }
                    if (ok)
                    {
                        if (best == null || ps.Length > best.GetParameters().Length)
                        {
                            best = m; bestArgs = args;
                        }
                    }
                }

                if (best != null)
                {
                    var res = fmType.InvokeMember("FeatureCut3", System.Reflection.BindingFlags.InvokeMethod, null, featMgr, bestArgs);
                    cutFeat = res as IFeature;
                }
                else
                {
                    // 无匹配重载，记录并保留 cutFeat 为 null
                    _log.Warn("FeatureCut3: 未找到与预设参数匹配的重载");
                    cutFeat = null;
                }
            }
            catch (MissingMethodException)
            {
                // 如果反射也找不到匹配方法，保留 null，后续处理会报告失败
                cutFeat = null;
            }

            if (cutFeat != null)
            {
                _log.Info($"键槽创建成功: {(isShaftKeyway ? "轴" : "孔")}键槽  b={dim.KeyWidth:F2}  t={dim.GrooveDepth:F2}  L={dim.KeyLength:F2}");
                try { model.EditRebuild3(); } catch { }
                return true;
            }

            _log.Warn("键槽: 拉伸切除创建失败");
            return false;
        }
        catch (Exception ex)
        {
            _log.Error($"CreateKeywayFeature 失败: {ex}");
            return false;
        }
    }

    #endregion

    #region SW COM 辅助

    private static ModelDoc2 GetModelDoc2()
    {
        try
        {
            var swApp = (SldWorks)System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
            return swApp.ActiveDoc as ModelDoc2;
        }
        catch { return null; }
    }

    private static string GetLastFeatureNameOfType(IFeatureManager featMgr, string typeName)
    {
        try
        {
            object[] feats = featMgr.GetFeatures(false) as object[];
            string name = null;
            if (feats != null)
                foreach (var f in feats)
                {
                    IFeature ff = f as IFeature;
                    if (ff == null) continue;
                    try { if (ff.GetTypeName2() == typeName) name = ff.Name; } catch { }
                }
            return name;
        }
        catch { return null; }
    }

    private static double[] Add(double[] a, double[] b) => new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] };
    private static double[] Mul(double[] a, double s) => new[] { a[0] * s, a[1] * s, a[2] * s };
    private static double[] Cross(double[] a, double[] b) => new[]
    {
        a[1]*b[2] - a[2]*b[1],
        a[2]*b[0] - a[0]*b[2],
        a[0]*b[1] - a[1]*b[0]
    };
    private static double Length(double[] a) => Math.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]);
    private static double[] Normalize(double[] a)
    {
        double l = Length(a);
        return l < 1e-12 ? new[] { 0.0, 0.0, 0.0 } : new[] { a[0] / l, a[1] / l, a[2] / l };
    }

    #endregion
}
