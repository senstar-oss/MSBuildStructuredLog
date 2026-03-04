using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class EnvironmentTool
{
    [McpServerTool, Description("Returns the environment variables captured in the binlog. These are the environment variables that were set when the build started.")]
    public static string binlog_get_environment(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional substring filter on variable name (case-insensitive)")] string? nameFilter = null,
        [Description("Maximum number of results to return (default: 500)")] int maxResults = 500,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var envFolder = build.EnvironmentFolder;

        if (envFolder == null || !envFolder.HasChildren)
        {
            return JsonHelper.Serialize(new EnvironmentResult(
                TotalCount: 0, Count: 0, Truncated: false,
                Variables: Array.Empty<EnvironmentVariable>()));
        }

        var properties = envFolder.Children.OfType<Property>();

        if (!string.IsNullOrEmpty(nameFilter))
        {
            properties = properties.Where(p =>
                p.Name != null && p.Name.Contains(nameFilter, StringComparison.OrdinalIgnoreCase));
        }

        var allVars = properties
            .Select(p => new EnvironmentVariable(Name: p.Name, Value: p.Value))
            .ToArray();

        var totalCount = allVars.Length;
        var result = allVars.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new EnvironmentResult(
            TotalCount: totalCount,
            Count: result.Length,
            Truncated: skip + result.Length < totalCount,
            Variables: result));
    }
}
