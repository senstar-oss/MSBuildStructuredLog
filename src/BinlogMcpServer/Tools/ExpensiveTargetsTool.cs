using System.ComponentModel;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using BinlogMcpServer.Helpers;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ExpensiveTargetsTool
{
    [McpServerTool, Description("Lists the most expensive targets across all projects in the build, aggregated by target name. Returns execution count, skip count, total inclusive/exclusive duration. Useful for identifying build performance bottlenecks.")]
    public static string binlog_get_expensive_targets(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Number of top targets to return (default 20)")] int topN = 20)
    {
        var build = sessions.OpenBuild(path);
        var targets = build.FindChildrenRecursive<Target>();

        var grouped = targets
            .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var items = g.ToList();
                var executedItems = items.Where(t => !t.Skipped).ToList();
                var totalInclusiveMs = executedItems.Sum(t => t.Duration.TotalMilliseconds);
                var totalExclusiveMs = executedItems.Sum(t => TargetTimeCalculator.CalculateExclusiveDuration(t).TotalMilliseconds);

                return new ExpensiveTargetInfo(
                    Name: g.Key,
                    ExecutionCount: executedItems.Count,
                    SkipCount: items.Count - executedItems.Count,
                    TotalInclusiveMs: Math.Round(totalInclusiveMs, 1),
                    TotalExclusiveMs: Math.Round(totalExclusiveMs, 1),
                    AvgExclusiveMs: executedItems.Count > 0 ? Math.Round(totalExclusiveMs / executedItems.Count, 1) : 0
                );
            })
            .OrderByDescending(x => x.TotalExclusiveMs)
            .Take(topN)
            .ToArray();

        return JsonHelper.Serialize(new ExpensiveTargetsResult(Count: grouped.Length, Targets: grouped));
    }
}
