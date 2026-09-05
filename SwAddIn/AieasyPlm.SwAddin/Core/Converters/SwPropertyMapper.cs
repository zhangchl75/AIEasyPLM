using AieasyPlm.SwAddin.Core.Models;
using System.Collections.Generic;

namespace AieasyPlm.SwAddin.Core.Converters;

/// <summary>SW 自定义属性 → PLM C1-C9 字段转换器</summary>
public class SwPropertyMapper
{
    private readonly Dictionary<string, Dictionary<string, string>> _propertyMap;

    public SwPropertyMapper(Dictionary<string, Dictionary<string, string>> propertyMap)
    {
        _propertyMap = propertyMap;
    }

    /// <summary>将 BOM 树中的所有节点属性映射为 PLM 字段更新列表</summary>
    public List<PropertyMappingItem> MapBomTree(BomNode root)
    {
        var mappings = new List<PropertyMappingItem>();
        MapNodeRecursive(root, mappings);
        return mappings;
    }

    private void MapNodeRecursive(BomNode node, List<PropertyMappingItem> mappings)
    {
        // 根据类型选择映射表
        var tableName = node.Type == "ASSEMBLY" || node.Type == "PART" ? "PDMAT" : "PDDFL";

        if (_propertyMap.TryGetValue(tableName, out var fieldMap))
        {
            foreach (var kv in fieldMap)
            {
                var plmField = kv.Key;   // C1, C2, ...
                var swPropName = kv.Value; // SW-Material, SW-Mass, ...

                if (node.CustomProperties.TryGetValue(swPropName, out var value) && !string.IsNullOrEmpty(value))
                {
                    mappings.Add(new PropertyMappingItem
                    {
                        ObjectCode = node.Code,
                        TargetTable = tableName,
                        Field = plmField,
                        Value = value
                    });
                }
            }
        }

        // 同时映射文档属性
        if (tableName == "PDMAT" && _propertyMap.TryGetValue("PDDFL", out var docFieldMap))
        {
            foreach (var kv in docFieldMap)
            {
                if (node.CustomProperties.TryGetValue(kv.Value, out var value) && !string.IsNullOrEmpty(value))
                {
                    mappings.Add(new PropertyMappingItem
                    {
                        ObjectCode = node.Code,
                        TargetTable = "PDDFL",
                        Field = kv.Key,
                        Value = value
                    });
                }
            }
        }

        foreach (var child in node.Children)
            MapNodeRecursive(child, mappings);
    }

    /// <summary>转换单个零件的自定义属性</summary>
    public List<PropertyMappingItem> MapPartProperties(
        string code, Dictionary<string, string> customProps, string targetTable = "PDMAT")
    {
        var mappings = new List<PropertyMappingItem>();

        if (_propertyMap.TryGetValue(targetTable, out var fieldMap))
        {
            foreach (var kv in fieldMap)
            {
                if (customProps.TryGetValue(kv.Value, out var value) && !string.IsNullOrEmpty(value))
                {
                    mappings.Add(new PropertyMappingItem
                    {
                        ObjectCode = code,
                        TargetTable = targetTable,
                        Field = kv.Key,
                        Value = value
                    });
                }
            }
        }

        return mappings;
    }
}
