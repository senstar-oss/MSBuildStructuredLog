using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class TimelineTool
{
    [McpServerTool, Description("Returns the parallel build timeline showing which targets/tasks executed on which MSBuild nodes and when. Useful for understanding build parallelism and identifying bottlenecks. Use nodeIdFilter to focus on a specific node lane. Use typeFilter to show only 'Project', 'Target', or 'Task' entries.")]
    public static string binlog_get_timeline(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional: restrict to a specific MSBuild node ID")] int? nodeIdFilter = null,
        [Description("Optional type filter: 'Project', 'Target', or 'Task' (case-insensitive)")] string? typeFilter = null,
        [Description("Maximum blocks per lane (default: 100)")] int maxBlocksPerLane = 100,
        [Description("Maximum number of lanes to return (default: 20)")] int maxLanes = 20)
    {
        var build = sessions.OpenBuild(path);

        // Build timeline lanes grouped by NodeId
        var lanes = new Dictionary<int, List<TimelineBlock>>();
        var truncatedLanes = new HashSet<int>();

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

            // Apply type filter
            if (!string.IsNullOrEmpty(typeFilter))
            {
                if (string.Equals(typeFilter, "Project", StringComparison.OrdinalIgnoreCase) && node is not Project) return;
                if (string.Equals(typeFilter, "Target", StringComparison.OrdinalIgnoreCase) && node is not Target) return;
                if (string.Equals(typeFilter, "Task", StringComparison.OrdinalIgnoreCase) && node is not Microsoft.Build.Logging.StructuredLogger.Task) return;
            }

            var nodeId = node.NodeId;

            // Apply node ID filter
            if (nodeIdFilter.HasValue && nodeId != nodeIdFilter.Value) return;

            if (!lanes.TryGetValue(nodeId, out var blocks))
            {
                blocks = new List<TimelineBlock>();
                lanes[nodeId] = blocks;
            }

            if (blocks.Count < maxBlocksPerLane)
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
            else
            {
                truncatedLanes.Add(nodeId);
            }
        });

        var allLanes = lanes
            .OrderBy(l => l.Key)
            .Select(l => new TimelineLane(
                NodeId: l.Key,
                BlockCount: l.Value.Count,
                Blocks: l.Value.ToArray()
            ))
            .ToArray();

        var result = allLanes.Take(maxLanes).ToArray();
        var isTruncated = result.Length < allLanes.Length || truncatedLanes.Count > 0;

        return JsonHelper.Serialize(new TimelineResult(
            LaneCount: result.Length,
            TotalBlocks: result.Sum(l => l.BlockCount),
            Truncated: isTruncated,
            Lanes: result
        ));
    }

    private static string? Truncate(string? s, int maxLength)
    {
        if (s == null) return null;
        return s.Length <= maxLength ? s : s.Substring(0, maxLength) + "...";
    }
}
