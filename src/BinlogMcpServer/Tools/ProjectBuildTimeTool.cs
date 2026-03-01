using System.ComponentModel;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using BinlogMcpServer.Helpers;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ProjectBuildTimeTool
{
    [McpServerTool, Description("Gets detailed build time information for a specific project identified by its tree index. Returns inclusive duration, exclusive duration (subtracting cross-project MSBuild calls), and target count.")]
    public static string binlog_get_project_build_time(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree index of the project node (from binlog_get_projects)")] int projectIndex,
        [Description("Comma-separated list of target names to exclude from exclusive time calculation (optional)")] string? excludeTargets = null)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(projectIndex);

        if (node is not Project project)
        {
            return JsonHelper.Serialize(new { error = $"Node at index {projectIndex} is not a Project (found: {node?.TypeName ?? "null"})" });
        }

        var excludeArray = !string.IsNullOrWhiteSpace(excludeTargets)
            ? excludeTargets.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : null;

        var timings = ProjectBuildTimeCache.GetOrCompute(build, Path.GetFullPath(path), excludeArray);

        if (!timings.TryGetValue(project.Id, out var data))
        {
            return JsonHelper.Serialize(new { error = $"No timing data found for project at index {projectIndex}" });
        }

        return JsonHelper.Serialize(new
        {
            name = project.Name,
            projectFile = project.ProjectFile,
            index = project.Index,
            inclusiveMs = Math.Round(data.InclusiveMs, 1),
            exclusiveMs = Math.Round(data.ExclusiveMs, 1),
            targetCount = data.TargetCount,
            duration = project.DurationText,
        });
    }
}
