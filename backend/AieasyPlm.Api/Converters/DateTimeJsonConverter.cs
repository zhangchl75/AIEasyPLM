using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AieasyPlm.Api.Converters;

/// <summary>
/// 兼容多种 DateTime 字符串格式的 JSON 转换器。
/// 前端日期组件可能使用空格分隔（yyyy-MM-dd HH:mm:ss）而非 ISO 8601 的 T 分隔。
/// </summary>
public class DateTimeJsonConverter : JsonConverter<DateTime>
{
    private static readonly string[] Formats =
    {
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss.fff",
        "yyyy-MM-ddTHH:mm:ss.fffffff",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss.fff",
        "yyyy-MM-dd HH:mm:ss.fffffff",
        "yyyy-MM-dd",
        "yyyy/MM/dd HH:mm:ss",
        "yyyy/MM/dd",
        "yyyyMMdd",
    };

    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var str = reader.GetString();
        if (string.IsNullOrWhiteSpace(str))
            return default;

        if (DateTime.TryParseExact(str, Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
            return result;

        // 兜底：尝试宽松解析
        if (DateTime.TryParse(str, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
            return result;

        throw new JsonException($"无法将 \"{str}\" 解析为 DateTime。");
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString("yyyy-MM-ddTHH:mm:ss"));
    }
}
