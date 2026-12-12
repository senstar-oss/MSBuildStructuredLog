using System.ComponentModel;
using BinlogMcpServer.Tools;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools.Capability;

[McpServerToolType]
public static class MetadataCapabilityTool
{
    [McpServerTool(ReadOnly = true, Idempotent = true), Description("""
        Returns metadata and environment information about the binlog itself or the build environment.

        Entity values:

          stats       — File-level statistics for the binlog: file size, record count, string/blob counts, and compression ratio.

          environment — Environment variables that were set when the build was executed.
                        Optional: nameFilter (variable name substring), maxResults (default 500), skip.
        """)]
    public static string binlog_metadata(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Entity to query: 'stats' | 'environment'")] string entity,
        [Description("Variable name substring filter (environment only)")] string? nameFilter = null,
        [Description("Maximum number of results to return (environment, default: 500)")] int maxResults = 500,
        [Description("Number of results to skip for pagination (environment)")] int skip = 0)
    {
        return entity.ToLowerInvariant() switch
        {
            "stats"       => StatsTool.binlog_get_stats(sessions, path),
            "environment" => EnvironmentTool.binlog_get_environment(sessions, path, nameFilter, maxResults, skip),
            _ => $"{{\"error\": \"Unknown entity '{entity}'. Valid: stats, environment\"}}"
        };
    }
}
