using System.ComponentModel;
using BinlogMcpServer.Tools;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools.Capability;

[McpServerToolType]
public static class DiagnosticsCapabilityTool
{
    [McpServerTool, Description("""
        Returns build diagnostics (errors and/or warnings) from the binlog.

        Severity filter:
          all      — Unified view of errors and warnings combined. Returns counts and paginated results.
          errors   — Only build errors, with pagination (skip supported).
          warnings — Only build warnings, with pagination (skip supported).

        Optional filters:
          codeFilter    — Match a specific diagnostic code (e.g. 'CS0168'). Case-insensitive.
          projectFilter — Substring match on the project file path.
          maxResults    — Maximum diagnostics to return (default: 500).
          skip          — Pagination offset (supported for errors and warnings severity).
        """)]
    public static string binlog_diagnostics(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Severity filter: 'all' (default) | 'errors' | 'warnings'")] string severity = "all",
        [Description("Optional diagnostic code filter, e.g. 'CS0168' (case-insensitive)")] string? codeFilter = null,
        [Description("Optional project file path filter (case-insensitive substring match)")] string? projectFilter = null,
        [Description("Maximum number of diagnostics to return (default: 500)")] int maxResults = 500,
        [Description("Number of results to skip for pagination (supported for errors and warnings)")] int skip = 0)
    {
        return severity.ToLowerInvariant() switch
        {
            "errors"   => ErrorsAndWarningsTool.binlog_get_errors(sessions, path, codeFilter, projectFilter, maxResults, skip),
            "warnings" => ErrorsAndWarningsTool.binlog_get_warnings(sessions, path, codeFilter, projectFilter, maxResults, skip),
            "all"      => DiagnosticsTool.binlog_get_diagnostics(sessions, path, includeErrors: true, includeWarnings: true, projectFilter, codeFilter, maxResults),
            _          => $"{{\"error\": \"Unknown severity '{severity}'. Valid: all, errors, warnings\"}}"
        };
    }
}
