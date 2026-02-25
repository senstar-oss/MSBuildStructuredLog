using System.ComponentModel;
using System.Linq;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class TargetsTool
{
    [McpServerTool, Description("Lists all targets for a specific project (identified by tree index). Returns target name, success, skipped status, duration, parent target, and tree index.")]
    public static string binlog_get_targets(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree index of the project node (from binlog_get_projects)")] int projectIndex)
    {
        var build = sessions.OpenBuild(path);
        var projectNode = build.FindDescendant(projectIndex);

        if (projectNode is not Project project)
        {
            return JsonHelper.Serialize(new { error = $"Node at index {projectIndex} is not a Project (found: {projectNode?.TypeName ?? "null"})" });
        }

        var targets = project.Children.OfType<Target>().ToArray();

        var result = targets.Select(t => new
        {
            name = t.Name,
            succeeded = t.Succeeded,
            skipped = t.Skipped,
            duration = t.DurationText,
            startTime = t.StartTime.ToString("O"),
            endTime = t.EndTime.ToString("O"),
            parentTarget = t.ParentTarget,
            dependsOnTargets = t.DependsOnTargets,
            sourceFile = t.SourceFilePath,
            index = t.Index,
            taskCount = t.Children.OfType<Task>().Count(),
        }).ToArray();

        return JsonHelper.Serialize(new { projectName = project.Name, count = result.Length, targets = result });
    }
}
