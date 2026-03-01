using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class OpenBinlogTool
{
    [McpServerTool, Description("Opens and analyzes a binlog file. Returns a summary of the build including success/failure, duration, MSBuild version, project count, error count, and warning count. The binlog is cached for subsequent queries.")]
    public static string binlog_open(
        BinlogSessionManager sessions,
        [Description("Absolute or relative path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);

        var projects = build.FindChildrenRecursive<Project>();
        var errors = build.FindChildrenRecursive<Error>();
        var warnings = build.FindChildrenRecursive<Warning>();

        var summary = new BuildSummary(
            Succeeded: build.Succeeded,
            Duration: build.DurationText,
            StartTime: build.StartTime,
            EndTime: build.EndTime,
            MsbuildVersion: build.MSBuildVersion,
            ProjectCount: projects.Count,
            ErrorCount: errors.Count,
            WarningCount: warnings.Count,
            LogFilePath: build.LogFilePath,
            FileFormatVersion: build.FileFormatVersion,
            HasSourceFiles: build.SourceFiles?.Count > 0);

        return JsonHelper.Serialize(summary);
    }

    [McpServerTool, Description("Closes a previously opened binlog and frees its memory.")]
    public static string binlog_close(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file to close")] string path)
    {
        var closed = sessions.CloseBuild(path);
        return closed ? "Closed successfully." : "Not found in cache.";
    }

    [McpServerTool, Description("Lists all currently loaded/cached binlog file paths.")]
    public static string binlog_list_loaded(BinlogSessionManager sessions)
    {
        var loaded = sessions.ListLoaded().ToArray();
        return loaded.Length == 0
            ? "No binlogs currently loaded."
            : JsonHelper.Serialize(loaded);
    }
}
