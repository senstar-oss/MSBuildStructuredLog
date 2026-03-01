using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Helpers;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class SearchTargetsTool
{
    [McpServerTool, Description("Searches for all executions of a specific target across the entire build. Returns timing details with exclusive durations, sorted by inclusive duration descending.")]
    public static string binlog_search_targets(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Target name to search for (exact, case-insensitive match)")] string targetName,
        [Description("Maximum number of results to return (default: 50)")] int topN = 50)
    {
        var build = sessions.OpenBuild(path);
        var allTargets = build.FindChildrenRecursive<Target>();

        var matching = allTargets
            .Where(t => string.Equals(t.Name, targetName, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var results = matching
            .Select(t =>
            {
                var project = t.GetNearestParent<Project>();
                var exclusiveDuration = TargetTimeCalculator.CalculateExclusiveDuration(t);
                return new
                {
                    projectName = project?.Name,
                    projectFile = project?.ProjectFile,
                    projectIndex = project?.Index ?? -1,
                    targetIndex = t.Index,
                    inclusiveDurationMs = t.Duration.TotalMilliseconds,
                    exclusiveDurationMs = exclusiveDuration.TotalMilliseconds,
                    succeeded = t.Succeeded,
                    skipped = t.Skipped,
                };
            })
            .OrderByDescending(r => r.inclusiveDurationMs)
            .Take(topN)
            .ToArray();

        return JsonHelper.Serialize(new
        {
            targetName,
            executionCount = matching.Length,
            results,
        });
    }
}
