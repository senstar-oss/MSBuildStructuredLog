using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

public static class DiagnosticsTool
{
    [McpServerTool, Description("Returns unified build diagnostics (errors and/or warnings) with filtering options. Supports filtering by severity, project, diagnostic code, and result limiting.")]
    public static string binlog_get_diagnostics(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Include errors in results (default: true)")] bool includeErrors = true,
        [Description("Include warnings in results (default: true)")] bool includeWarnings = true,
        [Description("Optional project file filter (case-insensitive substring match)")] string? projectFilter = null,
        [Description("Optional diagnostic code filter (exact match, e.g. 'CS0168')")] string? codeFilter = null,
        [Description("Maximum number of diagnostics to return (default: 500)")] int maxResults = 500)
    {
        var build = sessions.OpenBuild(path);
        var allDiagnostics = build.FindChildrenRecursive<AbstractDiagnostic>();

        int totalErrors = 0;
        int totalWarnings = 0;
        var filteredErrors = new List<UnifiedDiagnosticInfo>();
        var filteredWarnings = new List<UnifiedDiagnosticInfo>();

        foreach (var d in allDiagnostics)
        {
            bool isError = d is Error;
            bool isWarning = d is Warning;

            if (isError) totalErrors++;
            if (isWarning) totalWarnings++;

            if (isError && !includeErrors) continue;
            if (isWarning && !includeWarnings) continue;

            if (!string.IsNullOrEmpty(projectFilter) &&
                (d.ProjectFile == null || !d.ProjectFile.Contains(projectFilter, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(codeFilter) &&
                !string.Equals(d.Code, codeFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var entry = new UnifiedDiagnosticInfo(
                Severity: isError ? "error" : "warning",
                Code: d.Code,
                File: d.File,
                LineNumber: d.LineNumber,
                ColumnNumber: d.ColumnNumber,
                Message: d.Text,
                ProjectFile: d.ProjectFile
            );

            if (isError) filteredErrors.Add(entry);
            else filteredWarnings.Add(entry);
        }

        // Errors first, then warnings — ensures LLM consumers see the most important items immediately
        var combined = filteredErrors.Concat(filteredWarnings).ToArray();
        var returned = combined.Take(maxResults).ToArray();
        int totalFiltered = filteredErrors.Count + filteredWarnings.Count;

        return JsonHelper.Serialize(new UnifiedDiagnosticsResult(
            TotalErrors: totalErrors,
            TotalWarnings: totalWarnings,
            ReturnedCount: returned.Length,
            Truncated: totalFiltered > returned.Length,
            Diagnostics: returned
        ));
    }
}
