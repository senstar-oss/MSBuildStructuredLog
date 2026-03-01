using System.Text.Json;
using System.Text.Json.Serialization;

namespace BinlogMcpServer;

public static class JsonHelper
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolverChain = { BinlogJsonContext.Default }
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
}
