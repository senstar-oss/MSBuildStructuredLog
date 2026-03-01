using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ErrorsAndWarningsTool
{
    [McpServerTool, Description("Returns all build errors from the binlog with file, line, column, code, message, and project file information. Results are paginated.")]
    public static string binlog_get_errors(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional diagnostic code filter (e.g. 'CS0168', case-insensitive)")] string? codeFilter = null,
        [Description("Optional project file filter (case-insensitive substring match)")] string? projectFilter = null,
        [Description("Maximum number of results to return (default: 500)")] int maxResults = 500,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var errors = build.FindChildrenRecursive<Error>();

        IEnumerable<Error> filtered = errors;
        if (!string.IsNullOrEmpty(codeFilter))
            filtered = filtered.Where(e => e.Code != null && e.Code.Contains(codeFilter, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(projectFilter))
            filtered = filtered.Where(e => e.ProjectFile != null && e.ProjectFile.Contains(projectFilter, StringComparison.OrdinalIgnoreCase));

        var all = filtered.ToArray();
        var totalCount = all.Length;

        var result = all
            .Skip(skip)
            .Take(maxResults)
            .Select(e => new DiagnosticInfo(
                Code: e.Code,
                File: e.File,
                LineNumber: e.LineNumber,
                ColumnNumber: e.ColumnNumber,
                Message: e.Text,
                ProjectFile: e.ProjectFile
            )).ToArray();

        return JsonHelper.Serialize(new DiagnosticListResult(
            TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, Items: result));
    }

    [McpServerTool, Description("Returns all build warnings from the binlog with file, line, column, code, message, and project file information. Results are paginated.")]
    public static string binlog_get_warnings(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional diagnostic code filter (e.g. 'CS0168', case-insensitive)")] string? codeFilter = null,
        [Description("Optional project file filter (case-insensitive substring match)")] string? projectFilter = null,
        [Description("Maximum number of results to return (default: 500)")] int maxResults = 500,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var warnings = build.FindChildrenRecursive<Warning>();

        IEnumerable<Warning> filtered = warnings;
        if (!string.IsNullOrEmpty(codeFilter))
            filtered = filtered.Where(w => w.Code != null && w.Code.Contains(codeFilter, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(projectFilter))
            filtered = filtered.Where(w => w.ProjectFile != null && w.ProjectFile.Contains(projectFilter, StringComparison.OrdinalIgnoreCase));

        var all = filtered.ToArray();
        var totalCount = all.Length;

        var result = all
            .Skip(skip)
            .Take(maxResults)
            .Select(w => new DiagnosticInfo(
                Code: w.Code,
                File: w.File,
                LineNumber: w.LineNumber,
                ColumnNumber: w.ColumnNumber,
                Message: w.Text,
                ProjectFile: w.ProjectFile
            )).ToArray();

        return JsonHelper.Serialize(new DiagnosticListResult(
            TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, Items: result));
    }
}
