using System.ComponentModel;
using System.Linq;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class TimelineTool
{
    [McpServerTool, Description("Returns the parallel build timeline showing which targets/tasks executed on which MSBuild nodes and when. Useful for understanding build parallelism and identifying bottlenecks.")]
    public static string binlog_get_timeline(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);

        // Build timeline lanes grouped by NodeId
        var lanes = new Dictionary<int, List<object>>();

        build.VisitAllChildren<TimedNode>(node =>
        {
            if (node is Build) return;

            // Skip MSBuild/CallTarget tasks as they're just orchestration
            if (node is Microsoft.Build.Logging.StructuredLogger.Task task &&
                (string.Equals(task.Name, "MSBuild", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(task.Name, "CallTarget", StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            // Only include projects, targets, and tasks (not deeper nodes)
            if (node is not Project && node is not Target && node is not Microsoft.Build.Logging.StructuredLogger.Task)
            {
                return;
            }

            var nodeId = node.NodeId;
            if (!lanes.TryGetValue(nodeId, out var blocks))
            {
                blocks = new List<object>();
                lanes[nodeId] = blocks;
            }

            if (blocks.Count < 200) // limit per lane
            {
                blocks.Add(new
                {
                    type = node.TypeName,
                    text = Truncate(node.Name, 150),
                    startTime = node.StartTime.ToString("O"),
                    endTime = node.EndTime.ToString("O"),
                    durationMs = node.Duration.TotalMilliseconds,
                    index = node.Index,
                    hasError = node is Microsoft.Build.Logging.StructuredLogger.Task t && t.FindFirstDescendant<Error>() != null,
                });
            }
        });

        var result = lanes
            .OrderBy(l => l.Key)
            .Select(l => new
            {
                nodeId = l.Key,
                blockCount = l.Value.Count,
                blocks = l.Value,
            })
            .ToArray();

        return JsonHelper.Serialize(new
        {
            laneCount = result.Length,
            totalBlocks = result.Sum(l => l.blockCount),
            lanes = result,
        });
    }

    private static string? Truncate(string? s, int maxLength)
    {
        if (s == null) return null;
        return s.Length <= maxLength ? s : s.Substring(0, maxLength) + "...";
    }
}
