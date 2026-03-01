using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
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
        var lanes = new Dictionary<int, List<TimelineBlock>>();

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
                blocks = new List<TimelineBlock>();
                lanes[nodeId] = blocks;
            }

            if (blocks.Count < 200) // limit per lane
            {
                blocks.Add(new TimelineBlock(
                    Type: node.TypeName,
                    Text: Truncate(node.Name, 150),
                    StartTime: node.StartTime.ToString("O"),
                    EndTime: node.EndTime.ToString("O"),
                    DurationMs: node.Duration.TotalMilliseconds,
                    Index: node.Index,
                    HasError: node is Microsoft.Build.Logging.StructuredLogger.Task t && t.FindFirstDescendant<Error>() != null
                ));
            }
        });

        var result = lanes
            .OrderBy(l => l.Key)
            .Select(l => new TimelineLane(
                NodeId: l.Key,
                BlockCount: l.Value.Count,
                Blocks: l.Value.ToArray()
            ))
            .ToArray();

        return JsonHelper.Serialize(new TimelineResult(
            LaneCount: result.Length,
            TotalBlocks: result.Sum(l => l.BlockCount),
            Lanes: result
        ));
    }

    private static string? Truncate(string? s, int maxLength)
    {
        if (s == null) return null;
        return s.Length <= maxLength ? s : s.Substring(0, maxLength) + "...";
    }
}
