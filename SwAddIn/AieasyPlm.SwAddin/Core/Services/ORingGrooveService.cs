using System;
using System.Collections.Generic;
using System.Linq;

namespace AieasyPlm.SwAddin.Core.Services
{
    /// <summary>
    /// 密封类型
    /// </summary>
    public enum SealType
    {
        /// <summary>静密封</summary>
        Static,
        /// <summary>往复动密封</summary>
        Dynamic
    }

    /// <summary>
    /// 沟槽类型
    /// </summary>
    public enum GrooveType
    {
        /// <summary>径向密封（圆柱面：活塞外圆/活塞杆内孔）</summary>
        Radial,
        /// <summary>轴向密封（端面：法兰/端盖平面）</summary>
        Axial
    }

    /// <summary>
    /// O 型圈标准参数
    /// </summary>
    public class ORingStandard
    {
        /// <summary>标准名称/代号</summary>
        public string Name { get; set; }

        /// <summary>O 型圈公称线径，单位：mm</summary>
        public double CrossSectionMm { get; set; }

        /// <summary>密封类型：静/动</summary>
        public SealType SealType { get; set; } = SealType.Static;

        /// <summary>沟槽类型：径向/轴向</summary>
        public GrooveType GrooveType { get; set; } = GrooveType.Radial;
    }

    /// <summary>
    /// 沟槽尺寸计算结果
    /// </summary>
    public class GrooveDimensionResult
    {
        /// <summary>沟槽宽度，单位：mm</summary>
        public double GrooveWidthMm { get; set; }

        /// <summary>沟槽深度，单位：mm</summary>
        public double GrooveDepthMm { get; set; }

        /// <summary>槽底圆角半径，单位：mm（国标范围中位值）</summary>
        public double BottomRadiusMm { get; set; }

        /// <summary>槽口倒角边长，单位：mm（推荐值）</summary>
        public double EdgeChamferMm { get; set; }

        /// <summary>理论压缩率（小数形式，如 0.25 = 25%）</summary>
        public double CompressionRate { get; set; }

        /// <summary>是否为国标标准尺寸</summary>
        public bool IsStandard { get; set; }

        /// <summary>执行标准号</summary>
        public string StandardCode { get; } = "GB/T 3452.3-2005";
    }

    /// <summary>
    /// O 型圈沟槽尺寸计算服务
    /// </summary>
    public class ORingGrooveService
    {
        // 可选的编目表（从 Config/features/oring-sizes.json 加载）
        private class CatalogEntry { public double CrossSection; public double Diameter; public string Field; }
        private List<CatalogEntry> _catalog;

        private void EnsureCatalogLoaded()
        {
            if (_catalog != null) return;
            _catalog = new List<CatalogEntry>();
            try
            {
                var exeDir = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? AppDomain.CurrentDomain.BaseDirectory;
                var cfgPath = System.IO.Path.Combine(exeDir, "Config", "features", "oring-sizes.json");
                if (!System.IO.File.Exists(cfgPath)) return;
                var txt = System.IO.File.ReadAllText(cfgPath);
                var jtok = Newtonsoft.Json.JsonConvert.DeserializeObject(txt);
                if (jtok is Newtonsoft.Json.Linq.JArray jarr)
                {
                    foreach (var it in jarr)
                    {
                        if (it.Type == Newtonsoft.Json.Linq.JTokenType.Object)
                        {
                            var csTok = it["crossSection"] ?? it["cs"] ?? it["size"] ?? it["value"];
                            var diaTok = it["diameter"] ?? it["dia"] ?? it["bore"] ?? it["inner"] ?? it["outer"] ?? it["od"];
                            var field = (string)(it["field"] ?? it["type"] ?? it["which"] ?? "inner");
                            if (csTok != null && diaTok != null)
                            {
                                if (double.TryParse(csTok.ToString(), out var cs) && double.TryParse(diaTok.ToString(), out var dia))
                                    _catalog.Add(new CatalogEntry { CrossSection = cs, Diameter = dia, Field = field });
                            }
                        }
                        else
                        {
                            // 数字数组只存截面数值（无关联直径）
                            if (double.TryParse(it.ToString(), out var cs2)) _catalog.Add(new CatalogEntry { CrossSection = cs2, Diameter = 0, Field = "cs" });
                        }
                    }
                }
            }
            catch { /* 忽略加载错误 */ }
        }

        /// <summary>
        /// 根据孔径或外经查找最接近的 O 型圈截面并返回一个 ORingStandard（找不到返回 null）
        /// matchInner=true 表示把传入 diameterMm 当作孔径（inner bore）进行匹配，否则当作外径(outer)
        /// </summary>
        public ORingStandard CreateStandardFromCatalog(double diameterMm, bool matchInner = true, SealType seal = SealType.Static, GrooveType groove = GrooveType.Radial)
        {
            EnsureCatalogLoaded();
            if (_catalog == null || _catalog.Count == 0) return null;
            string wantField = matchInner ? "inner" : "outer";
            // 先找有 Diameter 指定且 field 匹配的项
            CatalogEntry best = null; double bestD = 0;
            foreach (var e in _catalog)
            {
                if (e.Diameter <= 0) continue;
                // field 匹配或未指定
                if (!string.IsNullOrEmpty(e.Field) && !e.Field.Equals("cs", StringComparison.OrdinalIgnoreCase))
                {
                    if (!e.Field.Equals(wantField, StringComparison.OrdinalIgnoreCase) && !e.Field.Equals("both", StringComparison.OrdinalIgnoreCase)) continue;
                }
                if (best == null || Math.Abs(e.Diameter - diameterMm) < Math.Abs(bestD - diameterMm)) { best = e; bestD = e.Diameter; }
            }
            // 如果未找到带直径的信息，尝试按截面列表取最近一个（无法用直径匹配）
            if (best == null)
            {
                foreach (var e in _catalog)
                {
                    if (best == null || Math.Abs(e.CrossSection - (best?.CrossSection ?? 0)) < 1e9) { best = e; }
                }
            }
            if (best == null) return null;
            return new ORingStandard { Name = $"自动({best.CrossSection:F2})", CrossSectionMm = best.CrossSection, SealType = seal, GrooveType = groove };
        }
        /// <summary>
        /// 国标尺寸数据表（线径 -> 截面参数）
        /// 单位：mm；槽底圆角、倒角取国标推荐范围中位值
        /// </summary>
        private readonly Dictionary<double, GrooveStandardSpec> _standardTable
            = new Dictionary<double, GrooveStandardSpec>
            {
                { 1.20, new GrooveStandardSpec
                    {
                        RadialStaticWidth = 1.8,  RadialStaticDepth = 0.88,
                        RadialDynamicWidth = 2.0, RadialDynamicDepth = 1.00,
                        AxialStaticDepth = 0.85,
                        BottomRadius = 0.15, EdgeChamfer = 0.15
                    }
                },
                { 1.80, new GrooveStandardSpec
                    {
                        RadialStaticWidth = 2.6,  RadialStaticDepth = 1.31,
                        RadialDynamicWidth = 2.8, RadialDynamicDepth = 1.49,
                        AxialStaticDepth = 1.28,
                        BottomRadius = 0.30, EdgeChamfer = 0.20
                    }
                },
                { 2.65, new GrooveStandardSpec
                    {
                        RadialStaticWidth = 3.8,  RadialStaticDepth = 1.97,
                        RadialDynamicWidth = 4.0, RadialDynamicDepth = 2.15,
                        AxialStaticDepth = 1.97,
                        BottomRadius = 0.60, EdgeChamfer = 0.20
                    }
                },
                { 3.55, new GrooveStandardSpec
                    {
                        RadialStaticWidth = 5.0,  RadialStaticDepth = 2.75,
                        RadialDynamicWidth = 5.3, RadialDynamicDepth = 2.95,
                        AxialStaticDepth = 2.75,
                        BottomRadius = 0.60, EdgeChamfer = 0.20
                    }
                },
                { 4.00, new GrooveStandardSpec
                    {
                        RadialStaticWidth = 5.6,  RadialStaticDepth = 3.10,
                        RadialDynamicWidth = 5.9, RadialDynamicDepth = 3.32,
                        AxialStaticDepth = 3.10,
                        BottomRadius = 0.60, EdgeChamfer = 0.20
                    }
                },
                { 5.30, new GrooveStandardSpec
                    {
                        RadialStaticWidth = 7.3,  RadialStaticDepth = 4.24,
                        RadialDynamicWidth = 7.7, RadialDynamicDepth = 4.48,
                        AxialStaticDepth = 4.24,
                        BottomRadius = 1.00, EdgeChamfer = 0.30
                    }
                },
                { 7.00, new GrooveStandardSpec
                    {
                        RadialStaticWidth = 9.7,  RadialStaticDepth = 5.72,
                        RadialDynamicWidth = 10.2, RadialDynamicDepth = 6.00,
                        AxialStaticDepth = 5.72,
                        BottomRadius = 1.00, EdgeChamfer = 0.30
                    }
                },
                { 8.60, new GrooveStandardSpec
                    {
                        RadialStaticWidth = 11.9,  RadialStaticDepth = 7.08,
                        RadialDynamicWidth = 12.5, RadialDynamicDepth = 7.40,
                        AxialStaticDepth = 7.08,
                        BottomRadius = 1.25, EdgeChamfer = 0.40
                    }
                }
            };

        /// <summary>
        /// 计算 O 型圈沟槽截面尺寸
        /// </summary>
        /// <param name="standard">O 型圈标准参数</param>
        /// <param name="diameterMm">适配圆柱直径/O 型圈内径（预留校验位，单位 mm）</param>
        /// <returns>沟槽尺寸结果</returns>
        /// <exception cref="ArgumentNullException">参数为空</exception>
        /// <exception cref="ArgumentException">线径无效</exception>
        public GrooveDimensionResult Calculate(ORingStandard standard, double diameterMm)
        {
            if (standard == null)
                throw new ArgumentNullException(nameof(standard));
            if (standard.CrossSectionMm <= 0)
                throw new ArgumentException("O 型圈线径必须大于 0", nameof(standard));

            double cs = standard.CrossSectionMm;

            // 1. 优先匹配国标标准线径
            if (_standardTable.TryGetValue(cs, out var spec))
            {
                double width, depth;

                if (standard.GrooveType == GrooveType.Radial)
                {
                    if (standard.SealType == SealType.Static)
                    {
                        width = spec.RadialStaticWidth;
                        depth = spec.RadialStaticDepth;
                    }
                    else
                    {
                        width = spec.RadialDynamicWidth;
                        depth = spec.RadialDynamicDepth;
                    }
                }
                else
                {
                    // 轴向密封默认按静密封取值
                    width = spec.RadialStaticWidth;
                    depth = spec.AxialStaticDepth;
                }

                return new GrooveDimensionResult
                {
                    GrooveWidthMm = width,
                    GrooveDepthMm = depth,
                    BottomRadiusMm = spec.BottomRadius,
                    EdgeChamferMm = spec.EdgeChamfer,
                    CompressionRate = Math.Round((cs - depth) / cs, 4),
                    IsStandard = true
                };
            }

            // 2. 非标线径兜底：按行业通用规则计算
            double compression = standard.SealType == SealType.Static ? 0.25 : 0.18;
            return new GrooveDimensionResult
            {
                GrooveWidthMm = cs * 1.4,
                GrooveDepthMm = cs * (1 - compression),
                BottomRadiusMm = Math.Max(0.1, cs * 0.15),
                EdgeChamferMm = Math.Max(0.1, cs * 0.1),
                CompressionRate = compression,
                IsStandard = false
            };
        }

        /// <summary>
        /// 获取所有国标标准线径列表
        /// </summary>
        public double[] GetAllStandardCrossSections()
        {
            return _standardTable.Keys.OrderBy(x => x).ToArray();
        }

        /// <summary>
        /// 国标规格内部结构体
        /// </summary>
        private class GrooveStandardSpec
        {
            public double RadialStaticWidth { get; set; }
            public double RadialStaticDepth { get; set; }
            public double RadialDynamicWidth { get; set; }
            public double RadialDynamicDepth { get; set; }
            public double AxialStaticDepth { get; set; }
            public double BottomRadius { get; set; }
            public double EdgeChamfer { get; set; }
        }
    }
}

