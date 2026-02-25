using System.ComponentModel;
using System.Linq;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ErrorsAndWarningsTool
{
    [McpServerTool, Description("Returns all build errors from the binlog with file, line, column, code, message, and project file information.")]
    public static string binlog_get_errors(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);
        var errors = build.FindChildrenRecursive<Error>();

        var result = errors.Select(e => new
        {
            code = e.Code,
            file = e.File,
            line = e.LineNumber,
            column = e.ColumnNumber,
            message = e.Text,
            projectFile = e.ProjectFile,
        }).ToArray();

        return JsonHelper.Serialize(new { count = result.Length, errors = result });
    }

    [McpServerTool, Description("Returns all build warnings from the binlog with file, line, column, code, message, and project file information.")]
    public static string binlog_get_warnings(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);
        var warnings = build.FindChildrenRecursive<Warning>();

        var result = warnings.Select(w => new
        {
            code = w.Code,
            file = w.File,
            line = w.LineNumber,
            column = w.ColumnNumber,
            message = w.Text,
            projectFile = w.ProjectFile,
        }).ToArray();

        return JsonHelper.Serialize(new { count = result.Length, warnings = result });
    }
}
