using System.ComponentModel;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using BinlogMcpServer.Helpers;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ProjectTargetTimesTool
{
    [McpServerTool, Description("Gets detailed timing breakdown for all targets in a specific project. Returns each target's inclusive and exclusive duration, success/skip status, and task count. Useful for understanding where time is spent within a single project.")]
    public static string binlog_get_project_target_times(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree index of the project node (from binlog_get_projects)")] int projectIndex)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(projectIndex);

        if (node is not Project project)
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {projectIndex} is not a Project (found: {node?.TypeName ?? "null"})"));
        }

        var targets = project.Children.OfType<Target>().ToArray();

        var result = targets.Select(t => new ProjectTargetTimeInfo(
            Name: t.Name,
            Index: t.Index,
            InclusiveMs: Math.Round(t.Duration.TotalMilliseconds, 1),
            ExclusiveMs: Math.Round(TargetTimeCalculator.CalculateExclusiveDuration(t).TotalMilliseconds, 1),
            Succeeded: t.Succeeded,
            Skipped: t.Skipped,
            TaskCount: t.Children.OfType<Task>().Count()
        )).ToArray();

        return JsonHelper.Serialize(new ProjectTargetTimesResult(
            ProjectName: project.Name,
            ProjectFile: project.ProjectFile,
            Count: result.Length,
            Targets: result
        ));
    }
}
