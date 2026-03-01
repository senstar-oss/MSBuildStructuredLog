using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class DoubleWritesTool
{
    [McpServerTool, Description("Detects files that were written to by multiple sources during the build (double writes). These can indicate build ordering issues. Results are paginated.")]
    public static string binlog_double_writes(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional destination path filter (case-insensitive substring match)")] string? pathFilter = null,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var doubleWrites = DoubleWritesAnalyzer.GetDoubleWrites(build);

        IEnumerable<KeyValuePair<string, HashSet<string>>> filtered = doubleWrites.OrderBy(dw => dw.Key);
        if (!string.IsNullOrEmpty(pathFilter))
            filtered = filtered.Where(dw => dw.Key.Contains(pathFilter, StringComparison.OrdinalIgnoreCase));

        var all = filtered.ToArray();
        var totalCount = all.Length;

        var result = all
            .Skip(skip)
            .Take(maxResults)
            .Select(dw => new DoubleWriteEntry(
                Destination: dw.Key,
                Sources: dw.Value.OrderBy(s => s).ToArray()
            ))
            .ToArray();

        return JsonHelper.Serialize(new DoubleWritesResult(
            TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, DoubleWrites: result));
    }
}
