using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ProjectReferenceTool
{
    [McpServerTool, Description("Returns the project dependency graph from the binlog. Shows which projects reference which other projects, with height/depth in the graph and direct references.")]
    public static string binlog_get_project_references(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional substring filter on project file path (case-insensitive)")] string? projectFilter = null,
        [Description("Maximum number of results to return (default: 500)")] int maxResults = 500,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var graph = build.ProjectReferenceGraph;

        if (graph == null)
        {
            return JsonHelper.Serialize(new ErrorResult("No project reference graph available in this binlog"));
        }

        var digraph = graph.Graph;
        if (digraph == null || digraph.IsEmpty)
        {
            return JsonHelper.Serialize(new ErrorResult("Project reference graph is empty"));
        }

        var vertices = digraph.Vertices.AsEnumerable();

        if (!string.IsNullOrEmpty(projectFilter))
        {
            vertices = vertices.Where(v =>
                (v.Value != null && v.Value.Contains(projectFilter, StringComparison.OrdinalIgnoreCase)) ||
                (v.Title != null && v.Title.Contains(projectFilter, StringComparison.OrdinalIgnoreCase)));
        }

        var nodes = vertices.Select(v => new ProjectReferenceNode(
            ProjectPath: v.Value,
            Title: v.Title,
            Height: v.Height,
            Depth: v.Depth,
            InDegree: v.InDegree,
            OutDegree: v.OutDegree,
            DirectReferences: v.Outgoing?.Select(o => o.Value).ToArray() ?? Array.Empty<string>(),
            ReferencedBy: v.Incoming?.Select(i => i.Value).ToArray() ?? Array.Empty<string>()
        )).ToArray();

        var totalCount = nodes.Length;
        var result = nodes.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new ProjectReferenceResult(
            TotalCount: totalCount,
            Count: result.Length,
            Truncated: skip + result.Length < totalCount,
            VertexCount: digraph.VertexCount,
            MaxHeight: digraph.MaxHeight,
            Nodes: result));
    }

    [McpServerTool, Description("Returns the critical path (longest dependency chain) in the project reference graph. Useful for understanding which chain of project dependencies is the longest and may impact build parallelism.")]
    public static string binlog_get_critical_path(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);
        var graph = build.ProjectReferenceGraph;

        if (graph == null)
        {
            return JsonHelper.Serialize(new ErrorResult("No project reference graph available in this binlog"));
        }

        var digraph = graph.Graph;
        if (digraph == null || digraph.IsEmpty)
        {
            return JsonHelper.Serialize(new ErrorResult("Project reference graph is empty"));
        }

        // Find the vertex with the maximum height — start of the critical path
        var maxHeight = digraph.MaxHeight;
        var startVertex = digraph.Vertices.FirstOrDefault(v => v.Height == maxHeight);

        if (startVertex == null)
        {
            return JsonHelper.Serialize(new ErrorResult("Could not find start vertex for critical path"));
        }

        var pathNodes = new List<CriticalPathNode>();
        var current = startVertex;

        while (current != null)
        {
            pathNodes.Add(new CriticalPathNode(
                ProjectPath: current.Value,
                Title: current.Title,
                Height: current.Height,
                Depth: current.Depth));

            // Follow the outgoing edge with the highest height
            current = current.Outgoing?
                .OrderByDescending(v => v.Height)
                .FirstOrDefault();
        }

        return JsonHelper.Serialize(new CriticalPathResult(
            PathLength: pathNodes.Count,
            VertexCount: digraph.VertexCount,
            MaxHeight: digraph.MaxHeight,
            SourceCount: digraph.Sources?.Count() ?? 0,
            SinkCount: digraph.Sinks?.Count() ?? 0,
            Path: pathNodes.ToArray()));
    }
}
