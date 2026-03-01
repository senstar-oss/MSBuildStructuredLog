using System.ComponentModel;
using System.Linq;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class TargetInfoTool
{
    [McpServerTool, Description("Returns detailed information about a specific target within a project, including children summary and messages.")]
    public static string binlog_get_target_info(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Tree index of the project node (from binlog_get_projects)")] int projectIndex,
        [Description("Tree index of the target node (from binlog_get_targets)")] int targetIndex)
    {
        var build = sessions.OpenBuild(path);

        var projectNode = build.FindDescendant(projectIndex);
        if (projectNode is not Project project)
        {
            return JsonHelper.Serialize(new { error = $"Node at index {projectIndex} is not a Project (found: {projectNode?.TypeName ?? "null"})" });
        }

        var targetNode = build.FindDescendant(targetIndex);
        if (targetNode is not Target target)
        {
            return JsonHelper.Serialize(new { error = $"Node at index {targetIndex} is not a Target (found: {targetNode?.TypeName ?? "null"})" });
        }

        // Validate the target is a child of the project
        var targetParentProject = target.GetNearestParent<Project>();
        if (targetParentProject == null || targetParentProject.Index != project.Index)
        {
            return JsonHelper.Serialize(new { error = $"Target at index {targetIndex} is not a child of project at index {projectIndex}" });
        }

        // Summarize children by type
        var childrenSummary = target.Children
            .GroupBy(c => c.GetType().Name)
            .Select(g => new { type = g.Key, count = g.Count() })
            .ToArray();

        var messages = target.Children.OfType<Message>()
            .Select(m => new { text = m.Text })
            .Take(100)
            .ToArray();

        var result = new
        {
            name = target.Name,
            succeeded = target.Succeeded,
            skipped = target.Skipped,
            duration = target.DurationText,
            startTime = target.StartTime.ToString("O"),
            endTime = target.EndTime.ToString("O"),
            sourceFile = target.SourceFilePath,
            parentTarget = target.ParentTarget,
            dependsOnTargets = target.DependsOnTargets,
            index = target.Index,
            projectName = project.Name,
            projectIndex = project.Index,
            childrenSummary,
            messages,
        };

        return JsonHelper.Serialize(result);
    }
}
