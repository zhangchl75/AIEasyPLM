using System.Text;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Service.Helpers;

/// <summary>
/// PDCNT 属性映射全局帮助类。
/// 从 Structure.txt 读取文件属性 → 结合 PDCNT 映射 → 更新 PLM 对象字段。
/// 供工作区、产品库等多个模块复用。
/// </summary>
public static class PdcntMappingHelper
{
    /// <summary>
    /// 从 Structure.txt 解析指定文件的属性字典
    /// </summary>
    /// <param name="structureFilePath">Structure.txt 完整路径</param>
    /// <param name="fileName">要查找的文件名（仅文件名，不含路径）</param>
    /// <returns>属性键值对（FileAttr → Value），未找到返回空字典</returns>
    public static Dictionary<string, string> ParseStructureForFile(string structureFilePath, string fileName)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(structureFilePath)) return result;

        var raw = File.ReadAllBytes(structureFilePath);
        var text = DecodeAuto(raw);
        string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line) || !line.Contains('&')) continue;
            var parts = line.Split('&');
            if (parts.Length < 4) continue;
            // 格式: count,key&fileName&fullPath&attr1:val1|attr2:val2|...
            var fName = parts[1].Trim();
            if (!fName.Equals(fileName, StringComparison.OrdinalIgnoreCase)) continue;

            var attrPart = parts[3];
            if (string.IsNullOrEmpty(attrPart)) continue;
            var pairs = attrPart.Split('|');
            foreach (var pair in pairs)
            {
                var idx = pair.IndexOf(':');
                if (idx <= 0) continue;
                var key = pair[..idx].Trim();
                var value = pair[(idx + 1)..].Trim();
                if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(value) && !result.ContainsKey(key))
                    result[key] = value;
            }
            break; // 找到匹配的文件名即停止
        }
        return result;
    }

    /// <summary>
    /// 获取指定表的 ACLN 有效列名（用于验证和获取正确的大小写）
    /// </summary>
    public static async Task<List<string>> GetAclnColumns(PlmDbContext ctx, string tableName)
    {
        return await ctx.ACLN
            .Where(a => a.tablename == tableName && a.columnname != null)
            .Select(a => a.columnname!)
            .ToListAsync();
    }

    /// <summary>
    /// 应用 PDCNT 映射更新 PLM 对象。
    /// 文档（PDDFL）：DocAttr → PDDFL 表字段
    /// 零部件（PDMAT）：PartAttr → PDMAT 表字段，PartVerAttr → PDMVE 表字段
    /// </summary>
    /// <param name="ctx">数据库上下文</param>
    /// <param name="objectClass">PDDFL 或 PDMAT</param>
    /// <param name="objectId">对象 ID</param>
    /// <param name="fileExtension">文件扩展名（不含点，大写），如 "SLDASM"</param>
    /// <param name="fileAttrs">从 Structure.txt 解析出的文件属性键值对</param>
    /// <param name="userName">当前操作用户账号</param>
    /// <returns>更新的字段数量</returns>
    public static async Task<int> ApplyPdcntMappings(
        PlmDbContext ctx,
        string objectClass,
        int objectId,
        string fileExtension,
        Dictionary<string, string> fileAttrs,
        string userName)
    {
        if (fileAttrs.Count == 0) return 0;

        // 查询 PDCNT 映射（按文件类型 + IsUsed）
        var mappings = await ctx.PDCNT
            .Where(p => p.IsUsed && p.FileType != null && p.FileType.ToUpper() == fileExtension.ToUpper())
            .ToListAsync();

        if (mappings.Count == 0) return 0;

        // 分别获取 PDDFL、PDMAT、PDMVE 的有效列名
        var ddflCols = objectClass == "PDDFL"
            ? await GetAclnColumns(ctx, "PDDFL")
            : new List<string>();
        var dmatpCols = objectClass == "PDMAT"
            ? await GetAclnColumns(ctx, "PDMAT")
            : new List<string>();
        var dmveCols = objectClass == "PDMAT"
            ? await GetAclnColumns(ctx, "PDMVE")
            : new List<string>();

        var updated = 0;

        foreach (var mapping in mappings)
        {
            if (string.IsNullOrEmpty(mapping.FileAttr) || !fileAttrs.TryGetValue(mapping.FileAttr, out var attrValue))
                continue;
            if (string.IsNullOrEmpty(attrValue)) continue;

            if (objectClass == "PDDFL")
            {
                // DocAttr → PDDFL
                if (!string.IsNullOrEmpty(mapping.DocAttr) &&
                    ddflCols.Any(c => c.Equals(mapping.DocAttr, StringComparison.OrdinalIgnoreCase)))
                {
                    var col = ddflCols.First(c => c.Equals(mapping.DocAttr, StringComparison.OrdinalIgnoreCase));
                    await ctx.Database.ExecuteSqlRawAsync(
                        $"UPDATE pddfl SET \"{col}\" = {{0}}, \"Updator\" = {{1}}, \"UpdateDate\" = {{2}} WHERE \"Id\" = {{3}}",
                        attrValue, userName, DateTime.Now, objectId);
                    updated++;
                }
            }
            else if (objectClass == "PDMAT")
            {
                // PartAttr → PDMAT
                if (!string.IsNullOrEmpty(mapping.PartAttr) &&
                    dmatpCols.Any(c => c.Equals(mapping.PartAttr, StringComparison.OrdinalIgnoreCase)))
                {
                    var col = dmatpCols.First(c => c.Equals(mapping.PartAttr, StringComparison.OrdinalIgnoreCase));
                    await ctx.Database.ExecuteSqlRawAsync(
                        $"UPDATE pdmat SET \"{col}\" = {{0}}, \"Updator\" = {{1}}, \"UpdateDate\" = {{2}} WHERE \"Id\" = {{3}}",
                        attrValue, userName, DateTime.Now, objectId);
                    updated++;
                }
                // PartVerAttr → PDMVE（最新版本）
                if (!string.IsNullOrEmpty(mapping.PartVerAttr) &&
                    dmveCols.Any(c => c.Equals(mapping.PartVerAttr, StringComparison.OrdinalIgnoreCase)))
                {
                    var col = dmveCols.First(c => c.Equals(mapping.PartVerAttr, StringComparison.OrdinalIgnoreCase));
                    var latest = await ctx.PDMVE
                        .Where(v => v.PDMATId == objectId)
                        .OrderByDescending(v => v.Id)
                        .FirstOrDefaultAsync();
                    if (latest != null)
                    {
                        await ctx.Database.ExecuteSqlRawAsync(
                            $"UPDATE pdmve SET \"{col}\" = {{0}} WHERE \"Id\" = {{1}}",
                            attrValue, latest.Id);
                        updated++;
                    }
                }
            }
        }

        return updated;
    }

    /// <summary>多编码尝试解码（UTF-8 → BOM → GBK → Default）</summary>
    private static string DecodeAuto(byte[] raw)
    {
        if (raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF)
            return Encoding.UTF8.GetString(raw, 3, raw.Length - 3);
        if (raw.Length >= 2 && raw[0] == 0xFF && raw[1] == 0xFE)
            return Encoding.Unicode.GetString(raw, 2, raw.Length - 2);
        if (raw.Length >= 2 && raw[0] == 0xFE && raw[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(raw, 2, raw.Length - 2);
        var utf8 = Encoding.UTF8.GetString(raw);
        if (!utf8.Contains('�')) return utf8;
        try { return Encoding.GetEncoding(936).GetString(raw); } catch { }
        return Encoding.Default.GetString(raw);
    }

    /// <summary>
    /// 一步完成：读取 Structure.txt → PDCNT 映射 → 更新 PLM 对象
    /// </summary>
    public static async Task<int> UpdateFromStructure(
        PlmDbContext ctx,
        string structureFilePath,
        string fileName,
        string objectClass,
        int objectId,
        string userName)
    {
        var fileAttrs = ParseStructureForFile(structureFilePath, fileName);
        if (fileAttrs.Count == 0) return 0;

        var ext = Path.GetExtension(fileName).TrimStart('.').ToUpper();
        if (string.IsNullOrEmpty(ext)) return 0;

        return await ApplyPdcntMappings(ctx, objectClass, objectId, ext, fileAttrs, userName);
    }
}
