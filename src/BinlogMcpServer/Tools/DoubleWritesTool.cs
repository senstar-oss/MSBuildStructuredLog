using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class DoubleWritesTool
{
    [McpServerTool, Description("Detects files that were written to by multiple sources during the build (double writes). These can indicate build ordering issues.")]
    public static string binlog_double_writes(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);
        var doubleWrites = DoubleWritesAnalyzer.GetDoubleWrites(build);

        var result = doubleWrites
            .OrderBy(dw => dw.Key)
            .Select(dw => new DoubleWriteEntry(
                Destination: dw.Key,
                Sources: dw.Value.OrderBy(s => s).ToArray()
            ))
            .ToArray();

        return JsonHelper.Serialize(new DoubleWritesResult(Count: result.Length, DoubleWrites: result));
    }
}
