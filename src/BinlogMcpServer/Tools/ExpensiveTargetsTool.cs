using System.ComponentModel;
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

                return new
                {
                    name = g.Key,
                    executionCount = executedItems.Count,
                    skipCount = items.Count - executedItems.Count,
                    totalInclusiveMs = Math.Round(totalInclusiveMs, 1),
                    totalExclusiveMs = Math.Round(totalExclusiveMs, 1),
                    avgExclusiveMs = executedItems.Count > 0 ? Math.Round(totalExclusiveMs / executedItems.Count, 1) : 0,
                };
            })
            .OrderByDescending(x => x.totalExclusiveMs)
            .Take(topN)
            .ToArray();

        return JsonHelper.Serialize(new { count = grouped.Length, targets = grouped });
    }
}
