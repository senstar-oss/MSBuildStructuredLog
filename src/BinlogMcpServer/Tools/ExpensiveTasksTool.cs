using System.ComponentModel;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ExpensiveTasksTool
{
    [McpServerTool, Description("Lists the most expensive tasks across all projects in the build, aggregated by task name. Returns execution count, total/average/min/max duration. Useful for identifying slow tasks that impact build performance.")]
    public static string binlog_get_expensive_tasks(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Number of top tasks to return (default 20)")] int topN = 20)
    {
        var build = sessions.OpenBuild(path);
        var tasks = build.FindChildrenRecursive<Task>();

        var grouped = tasks
            .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var items = g.ToList();
                var durations = items.Select(t => t.Duration.TotalMilliseconds).ToList();
                var totalMs = durations.Sum();

                return new ExpensiveTaskInfo(
                    Name: g.Key,
                    ExecutionCount: items.Count,
                    TotalMs: Math.Round(totalMs, 1),
                    AvgMs: Math.Round(totalMs / items.Count, 1),
                    MinMs: Math.Round(durations.Min(), 1),
                    MaxMs: Math.Round(durations.Max(), 1)
                );
            })
            .OrderByDescending(x => x.TotalMs)
            .Take(topN)
            .ToArray();

        return JsonHelper.Serialize(new ExpensiveTasksResult(Count: grouped.Length, Tasks: grouped));
    }
}
