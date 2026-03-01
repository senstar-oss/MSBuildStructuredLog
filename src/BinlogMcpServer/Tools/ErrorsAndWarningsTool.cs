using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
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

        var result = errors.Select(e => new DiagnosticInfo(
            Code: e.Code,
            File: e.File,
            LineNumber: e.LineNumber,
            ColumnNumber: e.ColumnNumber,
            Message: e.Text,
            ProjectFile: e.ProjectFile
        )).ToArray();

        return JsonHelper.Serialize(new DiagnosticListResult(Count: result.Length, Items: result));
    }

    [McpServerTool, Description("Returns all build warnings from the binlog with file, line, column, code, message, and project file information.")]
    public static string binlog_get_warnings(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);
        var warnings = build.FindChildrenRecursive<Warning>();

        var result = warnings.Select(w => new DiagnosticInfo(
            Code: w.Code,
            File: w.File,
            LineNumber: w.LineNumber,
            ColumnNumber: w.ColumnNumber,
            Message: w.Text,
            ProjectFile: w.ProjectFile
        )).ToArray();

        return JsonHelper.Serialize(new DiagnosticListResult(Count: result.Length, Items: result));
    }
}
