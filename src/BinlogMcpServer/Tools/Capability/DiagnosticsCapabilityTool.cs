using System.ComponentModel;
using BinlogMcpServer.Tools;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools.Capability;

[McpServerToolType]
public static class DiagnosticsCapabilityTool
{
    [McpServerTool(ReadOnly = true, Idempotent = true), Description("""
        Returns build diagnostics (errors and/or warnings) from the binlog.

        Severity filter:
          all      — Unified view of errors and warnings combined. Returns counts and paginated results.
          errors   — Only build errors, with pagination (skip supported).
          warnings — Only build warnings, with pagination (skip supported).
          messages — Build messages (not errors/warnings), filtered by importance, project, target, or text.

        Optional filters (errors/warnings):
          codeFilter    — Match a specific diagnostic code (e.g. 'CS0168'). Case-insensitive.
          projectFilter — Substring match on the project file path.
          maxResults    — Maximum diagnostics to return (default: 500).
          skip          — Pagination offset (supported for errors and warnings severity).

        Optional filters (messages only):
          importance    — 'high' (not low-relevance), 'low' (low-relevance), 'all' (default: all).
          textFilter    — Case-insensitive substring match on message text.
          projectFilter — Substring match on nearest parent project file path.
          targetFilter  — Substring match on nearest parent target name.
          maxResults    — Maximum messages to return (default: 200).
          skip          — Pagination offset.
        """)]
    public static string binlog_diagnostics(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Severity filter: 'all' (default) | 'errors' | 'warnings' | 'messages'")] string severity = "all",
        [Description("Optional diagnostic code filter, e.g. 'CS0168' (case-insensitive)")] string? codeFilter = null,
        [Description("Optional project file path filter (case-insensitive substring match)")] string? projectFilter = null,
        [Description("Maximum number of diagnostics to return (default: 500)")] int maxResults = 500,
        [Description("Number of results to skip for pagination (supported for errors and warnings)")] int skip = 0,
        [Description("Message importance filter (messages only): 'high' | 'low' | 'all' (default)")] string importance = "all",
        [Description("Case-insensitive text substring filter (messages only)")] string? textFilter = null,
        [Description("Target name substring filter (messages only)")] string? targetFilter = null)
    {
        return severity.ToLowerInvariant() switch
        {
            "errors"   => ErrorsAndWarningsTool.binlog_get_errors(sessions, path, codeFilter, projectFilter, maxResults, skip),
            "warnings" => ErrorsAndWarningsTool.binlog_get_warnings(sessions, path, codeFilter, projectFilter, maxResults, skip),
            "all"      => DiagnosticsTool.binlog_get_diagnostics(sessions, path, includeErrors: true, includeWarnings: true, projectFilter, codeFilter, maxResults),
            "messages" => MessagesTool.binlog_get_messages(sessions, path, importance, textFilter, projectFilter, targetFilter, maxResults, skip),
            _          => $"{{\"error\": \"Unknown severity '{severity}'. Valid: all, errors, warnings, messages\"}}"
        };
    }
}
