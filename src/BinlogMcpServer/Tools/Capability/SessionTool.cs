using System.ComponentModel;
using BinlogMcpServer.Tools;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools.Capability;

[McpServerToolType]
public static class SessionTool
{
    [McpServerTool, Description("""
        Manages binlog file lifecycle.

        Actions:
          open   — Load a binlog file and return a build summary (success, duration, errors, warnings, project count). Requires path.
          close  — Unload a cached binlog to free memory. Requires path.
          list   — List all currently loaded binlog paths. path not required.
          redact — Write a secrets-redacted copy of the binlog. Requires path. Optional: outputPath (defaults to <input>.redacted.binlog), tokens (comma-separated extra secrets to redact).
        """)]
    public static string binlog_session(
        BinlogSessionManager sessions,
        [Description("Action: 'open' | 'close' | 'list' | 'redact'")] string action,
        [Description("Path to the .binlog file (required for open, close, redact)")] string? path = null,
        [Description("Output path for the redacted file (redact only). Defaults to <input>.redacted.binlog")] string? outputPath = null,
        [Description("Comma-separated additional secret tokens to redact (redact only)")] string? tokens = null)
    {
        return action.ToLowerInvariant() switch
        {
            "open"   => OpenBinlogTool.binlog_open(sessions, RequirePath(path, "open")),
            "close"  => OpenBinlogTool.binlog_close(sessions, RequirePath(path, "close")),
            "list"   => OpenBinlogTool.binlog_list_loaded(sessions),
            "redact" => RedactTool.binlog_redact(sessions, RequirePath(path, "redact"), outputPath, tokens),
            _        => $"{{\"error\": \"Unknown action '{action}'. Valid: open, close, list, redact\"}}"
        };
    }

    private static string RequirePath(string? path, string action) =>
        path ?? throw new ArgumentException($"'path' is required for action '{action}'");
}
