using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>割槽特征服务：在选中的圆柱面中间创建环形切除沟槽</summary>
public class GrooveFeatureService
{
    private readonly LogService _log;

    public GrooveFeatureService(LogService log) { _log = log; }

    #region 标准参数模型

    public class GrooveStandard
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = "";
        public string Description { get; set; } = "";
        public Dictionary<string, LookupEntry> Lookup { get; set; } = new();
        public GrooveStandardParams Params { get; set; } = new();
    }

    /// <summary>
    /// 在选中的端面上创建端面槽（旋转切除，基于草图矩形绕中心线旋转）
    /// </summary>
    public bool CreateFaceGrooveFeature(GrooveStandard standard, CylinderFaceInfo faceInfo, double outerDiameterMm, double offsetMm)
    {
        try
        {
            if (faceInfo == null) { _log.Warn("端面割槽: faceInfo 为空"); return false; }

            // 计算沟槽尺寸（优先查表）
            var dims = Calculate(standard, outerDiameterMm);
            double widthMM = dims.GrooveWidth;
            double depthMM = dims.GrooveDepth;
            double half = (widthMM / 2.0) / 1000.0; // m

            ModelDoc2 model = GetModelDoc2();
            if (model == null) { _log.Warn("端面割槽: 无活动文档"); return false; }

            // 中心点与法向
            double[] M = { faceInfo.MidX, faceInfo.MidY, faceInfo.MidZ };
            double[] A = Norm(new[] { faceInfo.AxisX, faceInfo.AxisY, faceInfo.AxisZ });

            // 参考向量防共线处理
            double[] refV = Math.Abs(A[2]) < 0.9 ? new[] { 0.0, 0.0, 1.0 } : new[] { 0.0, 1.0, 0.0 };
            double[] U = Cross(A, refV);
            if (Length(U) < 1e-8)
            {
                refV = new[] { 1.0, 0.0, 0.0 };
                U = Cross(A, refV);
            }
            U = Norm(U);
            if (Length(U) < 1e-8) { _log.Warn("端面割槽: 轴线与参考向量共线，无法构造草图平面"); return false; }

            // outer radius (m)
            double rOut = (outerDiameterMm / 2.0) / 1000.0;
            // apply offset along axis to center
            double offM = offsetMm / 1000.0;
            double[] Mc = Add(M, Mul(A, offM));

            double rIn = rOut - (widthMM / 1000.0);
            if (rIn <= 0) { _log.Warn($"端面割槽: 宽度过大导致内半径<=0 (rOut={rOut:F6}, rIn={rIn:F6})"); return false; }

            IFeatureManager featMgr = model.FeatureManager;
            IModelDocExtension ext = model.Extension;

            // 1. 创建基准面（与端面共面）
            object plane = model.CreatePlaneFixed2(Mc, Add(Mc, Mul(U, 0.01)), Add(Mc, Mul(A, 0.01)), false);
            if (plane == null) { _log.Warn("端面割槽: 创建基准面失败"); return false; }

            string planeName = GetLastFeatureNameOfType(featMgr, "RefPlane");
            if (string.IsNullOrEmpty(planeName)) { _log.Warn("端面割槽: 获取基准面名称失败"); return false; }

            // 2. 进入草图
            model.ClearSelection2(true);
            ext.SelectByID2(planeName, "PLANE", 0.0, 0.0, 0.0, false, 0, null, 0);
            ISketchManager sketchMgr = model.SketchManager;
            model.InsertSketch2(true);
            ISketch sketch = model.GetActiveSketch2() as ISketch;
            if (sketch == null) { _log.Warn("端面割槽: 激活草图为空"); return false; }

            bool originAddToDB = sketchMgr.AddToDB;
            bool originDisplay = sketchMgr.DisplayWhenAdded;
            sketchMgr.AddToDB = true;
            sketchMgr.DisplayWhenAdded = false;

            string centerName = null;
            try
            {
                // 绘制矩形轮廓（在草图局部坐标系中：X 为径向，Y 为宽度方向）
                double[] q1 = new[] { rOut, half };
                double[] q2 = new[] { rOut, -half };
                double[] q3 = new[] { rIn, -half };
                double[] q4 = new[] { rIn, half };

                var l1 = sketchMgr.CreateLine(q1[0], q1[1], 0.0, q2[0], q2[1], 0.0);
                var l2 = sketchMgr.CreateLine(q2[0], q2[1], 0.0, q3[0], q3[1], 0.0);
                var l3 = sketchMgr.CreateLine(q3[0], q3[1], 0.0, q4[0], q4[1], 0.0);
                var l4 = sketchMgr.CreateLine(q4[0], q4[1], 0.0, q1[0], q1[1], 0.0);
                if (l1 == null || l2 == null || l3 == null || l4 == null) { _log.Warn("端面割槽: 草图轮廓创建失败"); return false; }

                // 中心线用于旋转
                SketchSegment centerSeg = sketchMgr.CreateCenterLine(0.0, -(half + 0.001), 0.0, 0.0, half + 0.001, 0.0);
                if (centerSeg == null) { _log.Warn("端面割槽: 草图轴线创建失败"); return false; }
                centerName = centerSeg.GetName();
            }
            finally
            {
                sketchMgr.AddToDB = originAddToDB;
                sketchMgr.DisplayWhenAdded = originDisplay;
            }

            // 退出草图
            model.InsertSketch2(true);

            // 选择草图与中心线，执行旋转切除
            model.ClearSelection2(true);
            string sketchName = GetLastFeatureNameOfType(featMgr, "ProfileFeature");
            if (!string.IsNullOrEmpty(sketchName)) ext.SelectByID2(sketchName, "PROFILE", 0.0, 0.0, 0.0, false, 0, null, 0);
            if (!string.IsNullOrEmpty(centerName))
            {
                string segFullName = $"{centerName}@{sketchName}";
                ext.SelectByID2(segFullName, "EXTSKETCHSEGMENT", 0.0, 0.0, 0.0, true, 4, null, 0);
            }

            // 旋转切除
            IFeature revFeat = featMgr.FeatureRevolve2(
                true,
                true,
                false,
                true,
                false,
                false,
                0,
                0,
                2 * Math.PI,
                0.0,
                false,
                false,
                0.01,
                0.01,
                0,
                0.0,
                0.0,
                true,
                true,
                true);

            if (revFeat != null)
            {
                _log.Info($"端面割槽创建成功: 标准={standard?.Name} OD={outerDiameterMm:F2}mm W={widthMM:F2} D={depthMM:F2}");
                try { model.EditRebuild3(); } catch { }
                return true;
            }

            _log.Warn("端面旋转切除创建失败");
            return false;
        }
        catch (Exception ex)
        {
            _log.Error($"CreateFaceGrooveFeature 失败: {ex}");
            return false;
        }
    }

    /// <summary>检测选中的平面端面，提取法向/中点并用外经构造类似 CylinderFaceInfo（用于端面槽）</summary>
    public CylinderFaceInfo TryDetectSelectedPlaneFace(double outerDiameterMm)
    {
        try
        {
            ModelDoc2 model = GetModelDoc2();
            if (model == null) { _log.Warn("割槽(端面): 无活动文档"); return null; }

            ISelectionMgr selMgr = model.SelectionManager as ISelectionMgr;
            if (selMgr == null) { _log.Warn("割槽(端面): 无法获取 SelectionManager"); return null; }

            int count = selMgr.GetSelectedObjectCount();
            _log.Info($"割槽(端面): 选中对象数={count}");
            if (count < 1) { _log.Warn("割槽(端面): 未选中任何对象"); return null; }

            for (int i = 1; i <= count; i++)
            {
                int selType = (int)selMgr.GetSelectedObjectType(i);
                _log.Info($"割槽(端面): 对象[{i}] 类型={selType}");
                if (selType != (int)swSelectType_e.swSelFACES) continue;

                IFace2 face = selMgr.GetSelectedObject6(i, -1) as IFace2;
                if (face == null) { _log.Warn($"割槽(端面): 对象[{i}] GetSelectedObject6 返回 null"); continue; }

                ISurface surface = face.GetSurface() as ISurface;
                if (surface == null) { _log.Warn($"割槽(端面): 对象[{i}] GetSurface 返回 null"); continue; }
                if (!surface.IsPlane()) { _log.Info($"割槽(端面): 对象[{i}] 不是平面"); continue; }

                double[] uv = face.GetUVBounds() as double[];
                if (uv == null || uv.Length < 4) continue;
                double umid = (uv[0] + uv[1]) / 2.0;
                double vmid = (uv[2] + uv[3]) / 2.0;

                double[] eval = null;
                try { eval = surface.Evaluate(umid, vmid, 0, 0) as double[]; } catch { }
                if (eval == null || eval.Length < 6) continue;

                double px = eval[0], py = eval[1], pz = eval[2];
                double nx = eval[3], ny = eval[4], nz = eval[5];
                double[] nrm = Norm(new[] { nx, ny, nz });

                // 如果 outerDiameterMm <= 0 则尝试从面边界估算最大半径
                double radius = 0;
                try
                {
                    if (outerDiameterMm > 0)
                    {
                        radius = (outerDiameterMm / 2.0) / 1000.0;
                    }
                    else
                    {
                        // 估算：在面边界的 UV 参数范围上采样，取距离中点在平面投影上的最大值
                        double[] uvBounds = face.GetUVBounds() as double[];
                        if (uvBounds != null && uvBounds.Length >= 4)
                        {
                            double u0 = uvBounds[0], u1 = uvBounds[1], v0 = uvBounds[2], v1 = uvBounds[3];
                            int steps = 48;
                            double maxr = 0.0;
                            // 中心点
                            double cx = px, cy = py, cz = pz;
                            for (int s = 0; s <= steps; s++)
                            {
                                double tu = u0 + (u1 - u0) * s / (double)steps;
                                double tv = v0 + (v1 - v0) * s / (double)steps;
                                // sample four edges: (tu,v0), (tu,v1), (u0,tv), (u1,tv)
                                var sampleUVs = new List<(double u, double v)> { (tu, v0), (tu, v1), (u0, tv), (u1, tv) };
                                foreach (var uvp in sampleUVs)
                                {
                                    try
                                    {
                                        double[] ev = surface.Evaluate(uvp.u, uvp.v, 0, 0) as double[];
                                        if (ev == null || ev.Length < 3) continue;
                                        double px2 = ev[0], py2 = ev[1], pz2 = ev[2];
                                        double rx = px2 - cx, ry = py2 - cy, rz = pz2 - cz;
                                        // 投影到面平面：去掉法向分量
                                        double projAx = rx * nrm[0] + ry * nrm[1] + rz * nrm[2];
                                        double axx = rx - projAx * nrm[0];
                                        double ayy = ry - projAx * nrm[1];
                                        double azz = rz - projAx * nrm[2];
                                        double rr = Math.Sqrt(axx * axx + ayy * ayy + azz * azz);
                                        if (rr > maxr) maxr = rr;
                                    }
                                    catch { }
                                }
                            }
                            radius = maxr;
                        }
                    }
                }
                catch { radius = (outerDiameterMm > 0 ? (outerDiameterMm / 2.0) / 1000.0 : 0); }

                _log.Info($"割槽(端面): 检测到端面, 估算直径={radius * 2000.0:F2} mm, 中心=({px:F6},{py:F6},{pz:F6})");

                return new CylinderFaceInfo
                {
                    OriginX = px, OriginY = py, OriginZ = pz,
                    AxisX = nrm[0], AxisY = nrm[1], AxisZ = nrm[2],
                    Radius = radius,
                    DiameterMm = Math.Round(radius * 2000.0, 2),
                    IsInner = false,
                    MidX = px, MidY = py, MidZ = pz
                };
            }

            _log.Warn("割槽(端面): 选中对象中无平面端面");
            return null;
        }
        catch (Exception ex)
        {
            _log.Error($"割槽(端面): 检测平面失败: {ex}");
            return null;
        }
    }

    public class LookupEntry
    {
        public double D2 { get; set; }  // 沟槽直径
        public double M { get; set; }   // 沟槽宽度
    }

    public class GrooveStandardParams
    {
        public GrooveDim? BottomRadius { get; set; }
        public GrooveDim? TopChamfer { get; set; }
        public GrooveDim? SideAngle { get; set; }
        public GrooveDim? VAngle { get; set; }
    }

    public class GrooveDim
    {
        public double? Value { get; set; }
        public double? Angle { get; set; }
        public string? Description { get; set; }
    }

    private class GrooveConfig { public List<GrooveStandard> Standards { get; set; } = new(); }

    public class GrooveDimensions
    {
        public double GrooveWidth { get; set; }
        public double GrooveDepth { get; set; }
        public double BottomRadius { get; set; }
        public double? TopChamfer { get; set; }
        public double? ChamferAngle { get; set; }
        public double? VAngle { get; set; }
        public double? SideAngle { get; set; }
    }

    #endregion

    #region 加载标准

    private GrooveConfig? _config;
    private static readonly string ConfigPath = Path.Combine(
        Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location)
            ?? AppDomain.CurrentDomain.BaseDirectory,
        "Config", "features", "groove-standards.json");

    public List<GrooveStandard> LoadStandards()
    {
        if (_config != null) return _config.Standards;
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                _config = JsonConvert.DeserializeObject<GrooveConfig>(json) ?? new GrooveConfig();
                _log.Info($"加载沟槽标准: {_config.Standards.Count} 个");
            }
            else { _log.Warn($"沟槽标准文件不存在: {ConfigPath}"); _config = new GrooveConfig(); }
        }
        catch (Exception ex) { _log.Error($"加载沟槽标准失败: {ex.Message}"); _config = new GrooveConfig(); }
        return _config.Standards;
    }

    public GrooveDimensions Calculate(GrooveStandard standard, double holeDiameter)
    {
        var p = standard.Params;
        double grooveWidth = 2.0;
        double grooveDepth = 1.5;
        double bottomRadius = p.BottomRadius?.Value ?? 0.3;

        // 查表：找最接近的标准孔径
        if (standard.Lookup != null && standard.Lookup.Count > 0)
        {
            double bestD = 0;
            LookupEntry best = null;
            foreach (var kv in standard.Lookup)
            {
                if (double.TryParse(kv.Key, out var dKey))
                {
                    if (best == null || Math.Abs(dKey - holeDiameter) < Math.Abs(bestD - holeDiameter))
                    {
                        bestD = dKey;
                        best = kv.Value;
                    }
                }
            }
            if (best != null)
            {
                grooveWidth = best.M;
                // 深度取绝对值：外沟槽 d2<d0（切入轴面），内沟槽 d2>d0（切入孔壁）
                grooveDepth = Math.Round(Math.Abs(best.D2 - holeDiameter) / 2.0, 2);
                _log.Info($"查表: 孔径d0={holeDiameter:F1} → 最近标准d0={bestD}, d2={best.D2}, m={best.M}, 深度={grooveDepth:F2}");
            }
        }

        return new GrooveDimensions
        {
            GrooveWidth = grooveWidth,
            GrooveDepth = grooveDepth,
            BottomRadius = bottomRadius,
            TopChamfer = p.TopChamfer?.Value,
            ChamferAngle = p.TopChamfer?.Angle,
            VAngle = p.VAngle?.Value,
            SideAngle = p.SideAngle?.Value,
        };
    }

    #endregion

    #region 圆柱面检测

    /// <summary>从选中圆柱面提取的几何数据（纯 .NET 对象，不持有 COM 引用）</summary>
    public class CylinderFaceInfo
    {
        /// <summary>轴线上一点 X (SW 内部单位: 米)</summary>
        public double OriginX { get; set; }
        /// <summary>轴线上一点 Y (米)</summary>
        public double OriginY { get; set; }
        /// <summary>轴线上一点 Z (米)</summary>
        public double OriginZ { get; set; }
        /// <summary>轴线方向 X（单位向量）</summary>
        public double AxisX { get; set; }
        /// <summary>轴线方向 Y</summary>
        public double AxisY { get; set; }
        /// <summary>轴线方向 Z</summary>
        public double AxisZ { get; set; }
        /// <summary>圆柱半径 (米)</summary>
        public double Radius { get; set; }
        /// <summary>圆柱直径 mm</summary>
        public double DiameterMm { get; set; }
        /// <summary>true = 内圆柱(孔)，false = 外圆柱(轴)</summary>
        public bool IsInner { get; set; }
        /// <summary>圆柱面轴向中点 X (米)</summary>
        public double MidX { get; set; }
        /// <summary>轴向中点 Y (米)</summary>
        public double MidY { get; set; }
        /// <summary>轴向中点 Z (米)</summary>
        public double MidZ { get; set; }
        /// <summary>圆柱面沿轴线方向的长度（米），由面 UV 边界计算得到。</summary>
        public double AxialLength { get; set; }
    }

    /// <summary>检测选中的圆柱面，提取轴线/半径/内外/中点（自动判断内圆柱还是外圆柱）</summary>
    public CylinderFaceInfo TryDetectSelectedCylinderFace()
    {
        try
        {
            ModelDoc2 model = GetModelDoc2();
            if (model == null) { _log.Warn("割槽: 无活动文档"); return null; }

            ISelectionMgr selMgr = model.SelectionManager as ISelectionMgr;
            if (selMgr == null) { _log.Warn("割槽: 无法获取 SelectionManager"); return null; }

            int count = selMgr.GetSelectedObjectCount();
            _log.Info($"割槽: 选中对象数={count}");
            if (count < 1) { _log.Warn("割槽: 未选中任何对象（选择可能在点击按钮时被清除）"); return null; }

            for (int i = 1; i <= count; i++)
            {
                int selType = (int)selMgr.GetSelectedObjectType(i);
                _log.Info($"割槽: 对象[{i}] 类型={selType}（{swSelectType_e.swSelFACES}=面）");
                if (selType != (int)swSelectType_e.swSelFACES) continue;

                IFace2 face = selMgr.GetSelectedObject6(i, -1) as IFace2;
                if (face == null) { _log.Warn($"割槽: 对象[{i}] GetSelectedObject6 返回 null"); continue; }

                ISurface surface = face.GetSurface() as ISurface;
                if (surface == null) { _log.Warn($"割槽: 对象[{i}] GetSurface 返回 null"); continue; }
                if (!surface.IsCylinder()) { _log.Info($"割槽: 对象[{i}] 不是圆柱面"); continue; }

                double[] cp = surface.CylinderParams as double[];
                if (cp == null || cp.Length < 7) continue;

                double ox = cp[0], oy = cp[1], oz = cp[2];
                double ax = cp[3], ay = cp[4], az = cp[5];
                double radius = cp[6];
                double dia = Math.Round(radius * 2000.0, 2);

                double alen = Math.Sqrt(ax * ax + ay * ay + az * az);
                if (alen < 1e-12) continue;
                ax /= alen; ay /= alen; az /= alen;

                // UV 边界 → 轴向中点（圆柱 V 参数即轴向坐标）
                double[] uv = face.GetUVBounds() as double[];
                if (uv == null || uv.Length < 4) continue;
                double umid = (uv[0] + uv[1]) / 2.0;
                double vmid = (uv[2] + uv[3]) / 2.0;

                double mx = ox + ax * vmid;
                double my = oy + ay * vmid;
                double mz = oz + az * vmid;

                // 表面法向（Evaluate 返回 [点(3), 法向(3)]）判断内外
                bool isInner = false;
                try
                {
                    double[] eval = surface.Evaluate(umid, vmid, 0, 0) as double[];
                    if (eval != null && eval.Length >= 6)
                    {
                        double px = eval[0], py = eval[1], pz = eval[2];
                        double nx = eval[3], ny = eval[4], nz = eval[5];
                        double d = (px - ox) * ax + (py - oy) * ay + (pz - oz) * az;
                        double rx = px - (ox + ax * d);
                        double ry = py - (oy + ay * d);
                        double rz = pz - (oz + az * d);
                        double rl = Math.Sqrt(rx * rx + ry * ry + rz * rz);
                        if (rl > 1e-12)
                        {
                            rx /= rl; ry /= rl; rz /= rl;
                            // FaceInSurfaceSense: True=面法向与曲面法向相反，False=相同
                            double sense = face.FaceInSurfaceSense() ? -1.0 : 1.0;
                            // 面法向指向轴心 → 内圆柱(孔)
                            isInner = (nx * rx + ny * ry + nz * rz) * sense < 0;
                        }
                    }
                }
                catch (Exception ex) { _log.Warn($"割槽: 判断内外圆柱失败(按外圆柱处理): {ex.Message}"); }

                _log.Info($"割槽: 检测到圆柱面, 直径={dia:F2} mm, 类型={(isInner ? "内圆柱(孔)" : "外圆柱(轴)")}");

                return new CylinderFaceInfo
                {
                    OriginX = ox, OriginY = oy, OriginZ = oz,
                    AxisX = ax, AxisY = ay, AxisZ = az,
                    Radius = radius, DiameterMm = dia,
                    IsInner = isInner,
                    MidX = mx, MidY = my, MidZ = mz,
                    AxialLength = Math.Abs(uv[3] - uv[2])
                };
            }

            _log.Warn("割槽: 选中对象中无圆柱面");
            return null;
        }
        catch (Exception ex)
        {
            _log.Error($"割槽: 检测圆柱面失败: {ex}");
            return null;
        }
    }

    #endregion

    #region SW 特征创建

    /// <summary>在选中的圆柱面中间创建环形沟槽（旋转切除，360°）</summary>
    public bool CreateGrooveFeature(GrooveStandard standard, CylinderFaceInfo faceInfo)
    {
        try
        {
            _log.Info($"圆柱面: 直径={faceInfo.DiameterMm:F2} mm, 类型={(faceInfo.IsInner ? "内圆柱(孔)" : "外圆柱(轴)")}, 标准={standard.Name}");

            var dims = Calculate(standard, faceInfo.DiameterMm);
            double depthMM = dims.GrooveDepth;
            double widthMM = dims.GrooveWidth;
            double rMM = dims.BottomRadius;
            if (depthMM <= 0) { _log.Warn($"沟槽深度无效: {depthMM:F2} mm"); return false; }

            ModelDoc2 model = GetModelDoc2();
            if (model == null) { _log.Warn("割槽: 无活动文档"); return false; }

            // 几何量（米）
            double R = faceInfo.Radius;
            double depth = depthMM / 1000.0;
            double width = widthMM / 1000.0;
            double half = width / 2.0;

            // 径向延长余量(2mm)：仅往无材料的空气侧延长，不影响最终沟槽深度
            const double RadialExtend = 0.002;
            _log.Info($"沟槽理论深度:{depthMM:F3} mm, 理论宽度:{widthMM:F3} mm, 空气侧延长:{RadialExtend * 1000:F2}mm");

            double[] M = { faceInfo.MidX, faceInfo.MidY, faceInfo.MidZ };
            double[] A = Norm(new[] { faceInfo.AxisX, faceInfo.AxisY, faceInfo.AxisZ });

            // 参考向量防共线处理
            double[] refV = Math.Abs(A[2]) < 0.9 ? new[] { 0.0, 0.0, 1.0 } : new[] { 0.0, 1.0, 0.0 };
            double[] U = Cross(A, refV);
            if (Length(U) < 1e-8)
            {
                refV = new[] { 1.0, 0.0, 0.0 };
                U = Cross(A, refV);
            }
            U = Norm(U);
            if (Length(U) < 1e-8)
            {
                _log.Warn("割槽: 轴线与参考向量共线，无法构造草图平面");
                return false;
            }

            // ========== 核心修正：径向延长全部改到实体外侧（空气侧） ==========
            double rIn, rOut;
            if (faceInfo.IsInner)
            {
                // 内圆柱(孔)：材料在R外侧，孔内是空的 → 往孔内侧(半径减小方向)延长
                rIn = R - RadialExtend;   // 空气侧延长，不切材料
                rOut = R + depth;         // 沟槽底部，决定有效深度
            }
            else
            {
                // 外圆柱(轴)：材料在R内侧，轴外是空的 → 往轴外侧(半径增大方向)延长
                rIn = R - depth;          // 沟槽底部，决定有效深度
                rOut = R + RadialExtend;  // 空气侧延长，不切材料
            }

            IFeatureManager featMgr = model.FeatureManager;
            IModelDocExtension ext = model.Extension;

            // 1. 创建基准面
            object plane = model.CreatePlaneFixed2(M, Add(M, Mul(U, 0.01)), Add(M, Mul(A, 0.01)), false);
            if (plane == null) { _log.Warn("创建基准面失败"); return false; }

            string planeName = GetLastFeatureNameOfType(featMgr, "RefPlane");
            if (string.IsNullOrEmpty(planeName)) { _log.Warn("获取基准面名称失败"); return false; }

            // 2. 进入草图
            model.ClearSelection2(true);
            ext.SelectByID2(planeName, "PLANE", 0.0, 0.0, 0.0, false, 0, null, 0);

            ISketchManager sketchMgr = model.SketchManager;
            model.InsertSketch2(true);

            ISketch sketch = model.GetActiveSketch2() as ISketch;
            if (sketch == null) { _log.Warn("割槽: 激活草图为空"); return false; }

            // 中心线名称提前声明，扩大作用域
            string centerName = null;

            // 数据库直写模式，跳过UI微小实体过滤
            bool originAddToDB = sketchMgr.AddToDB;
            bool originDisplay = sketchMgr.DisplayWhenAdded;
            sketchMgr.AddToDB = true;
            sketchMgr.DisplayWhenAdded = false;

            try
            {
                // 矩形四个角点，Y方向严格 ±half，保证沟槽宽度=widthMM
                double[] q1 = new[] { rOut, half };
                double[] q2 = new[] { rOut, -half };
                double[] q3 = new[] { rIn, -half };
                double[] q4 = new[] { rIn, half };

                // 绘制封闭矩形四条边
                var l1 = sketchMgr.CreateLine(q1[0], q1[1], 0.0, q2[0], q2[1], 0.0);
                var l2 = sketchMgr.CreateLine(q2[0], q2[1], 0.0, q3[0], q3[1], 0.0);
                var l3 = sketchMgr.CreateLine(q3[0], q3[1], 0.0, q4[0], q4[1], 0.0);
                var l4 = sketchMgr.CreateLine(q4[0], q4[1], 0.0, q1[0], q1[1], 0.0);

                if (l1 == null || l2 == null || l3 == null || l4 == null)
                {
                    _log.Warn($"割槽: 草图轮廓创建失败，q1=({q1[0]:F6},{q1[1]:F6}) q2=({q2[0]:F6},{q2[1]:F6})");
                    return false;
                }

                // 绘制旋转中心线
                SketchSegment centerSeg = sketchMgr.CreateCenterLine(0.0, -(half + 0.001), 0.0, 0.0, half + 0.001, 0.0);
                if (centerSeg == null)
                {
                    _log.Warn("割槽: 草图轴线创建失败");
                    return false;
                }
                centerName = centerSeg.GetName();
            }
            finally
            {
                // 恢复默认状态
                sketchMgr.AddToDB = originAddToDB;
                sketchMgr.DisplayWhenAdded = originDisplay;
            }

            // 退出草图
            model.InsertSketch2(true);
            string sketchName = GetLastFeatureNameOfType(featMgr, "ProfileFeature");
            if (string.IsNullOrEmpty(sketchName)) { _log.Warn("获取草图名称失败"); return false; }

            // 选择草图和中心线做旋转切除
            model.ClearSelection2(true);
            ext.SelectByID2(sketchName, "SKETCH", 0.0, 0.0, 0.0, false, 0, null, 0);

            if (!string.IsNullOrEmpty(centerName))
            {
                string segFullName = $"{centerName}@{sketchName}";
                ext.SelectByID2(segFullName, "EXTSKETCHSEGMENT", 0.0, 0.0, 0.0, true, 4, null, 0);
            }

            IFeature revFeat = featMgr.FeatureRevolve2(
                true,
                true,
                false,
                true,
                false,
                false,
                0,
                0,
                2 * Math.PI,
                0.0,
                false,
                false,
                0.01,
                0.01,
                0,
                0.0,
                0.0,
                true,
                true,
                true);

            if (revFeat != null)
            {
                _log.Info($"沟槽特征创建成功: {standard.Name}");
                try { model.EditRebuild3(); } catch { }
                return true;
            }

            _log.Warn("旋转切除创建失败");
            return false;
        }
        catch (Exception ex)
        {
            _log.Error($"CreateGrooveFeature 失败: {ex}");
            return false;
        }
    }

    #endregion

    #region 辅助

    /// <summary>获取当前活动文档的原生 COM ModelDoc2（强类型，避免 dynamic 在 __ComObject 上失败）</summary>
    private static ModelDoc2 GetModelDoc2()
    {
        try
        {
            var swApp = (SldWorks)System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
            return swApp.ActiveDoc as ModelDoc2;
        }
        catch { return null; }
    }

    /// <summary>获取 IMathUtility（用于坐标点变换）</summary>
    private static IMathUtility GetMathUtility()
    {
        try
        {
            var swApp = (SldWorks)System.Runtime.InteropServices.Marshal.GetActiveObject("SldWorks.Application");
            return swApp.GetMathUtility() as IMathUtility;
        }
        catch { return null; }
    }

    /// <summary>把世界坐标点转换成草图坐标（ModelToSketchTransform）</summary>
    private static double[] ToSketchPoint(IMathUtility mathUtil, MathTransform mt, double[] world)
    {
        IMathPoint mp = mathUtil.CreatePoint(world) as IMathPoint;
        IMathPoint sp = mp.MultiplyTransform(mt) as IMathPoint;
        return sp.ArrayData as double[];
    }

    /// <summary>获取指定类型的最新特征名称（例如 "RefPlane"、"ProfileFeature"）</summary>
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
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0]
    };
    private static double Length(double[] a) => Math.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]);
    private static double[] Norm(double[] a)
    {
        double l = Length(a);
        return l < 1e-12 ? new[] { 0.0, 0.0, 0.0 } : new[] { a[0] / l, a[1] / l, a[2] / l };
    }

    private static void LogSketchPoint(string tag, double[] pt)
    {
        if (pt == null || pt.Length < 2) return;
        Console.WriteLine($"{tag}: ({pt[0]:F6}, {pt[1]:F6})");
    }

    #endregion
}
