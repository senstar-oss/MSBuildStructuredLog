using System.ComponentModel;
using System.Linq;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class TaskInfoTool
{
    [McpServerTool, Description("Returns detailed information about a specific task, including parameters, output items, and messages.")]
    public static string binlog_get_task_info(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Tree index of the task node (from binlog_get_tasks)")] int taskIndex)
    {
        var build = sessions.OpenBuild(path);

        var taskNode = build.FindDescendant(taskIndex);
        if (taskNode is not Task task)
        {
            return JsonHelper.Serialize(new { error = $"Node at index {taskIndex} is not a Task (found: {taskNode?.TypeName ?? "null"})" });
        }

        var parentProject = task.GetNearestParent<Project>();
        var parentTarget = task.GetNearestParent<Target>();

        var parameters = task.Children.OfType<Folder>()
            .Where(f => f.Name == "Parameters")
            .SelectMany(f => f.Children)
            .OfType<Property>()
            .Select(p => new { p.Name, p.Value })
            .ToArray();

        var outputItems = task.Children.OfType<Folder>()
            .Where(f => f.Name == "OutputItems" || f.Name == "OutputProperties")
            .SelectMany(f => f.Children)
            .OfType<Property>()
            .Select(p => new { p.Name, p.Value })
            .Take(100)
            .ToArray();

        var messages = task.Children.OfType<Message>()
            .Select(m => m.Text)
            .Take(50)
            .ToArray();

        var result = new
        {
            name = task.Name,
            fromAssembly = task.FromAssembly,
            duration = task.DurationText,
            startTime = task.StartTime.ToString("O"),
            endTime = task.EndTime.ToString("O"),
            sourceFile = task.SourceFilePath,
            lineNumber = task.LineNumber,
            parentProject = parentProject != null ? new { name = parentProject.Name, index = parentProject.Index } : null,
            parentTarget = parentTarget != null ? new { name = parentTarget.Name, index = parentTarget.Index } : null,
            parameters,
            outputItems,
            messages,
        };

        return JsonHelper.Serialize(result);
    }

    [McpServerTool, Description("Lists all tasks within a specific target, showing name, duration, tree index, and success status.")]
    public static string binlog_list_tasks_in_target(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Tree index of the target node (from binlog_get_targets)")] int targetIndex)
    {
        var build = sessions.OpenBuild(path);

        var targetNode = build.FindDescendant(targetIndex);
        if (targetNode is not Target target)
        {
            return JsonHelper.Serialize(new { error = $"Node at index {targetIndex} is not a Target (found: {targetNode?.TypeName ?? "null"})" });
        }

        var parentProject = target.GetNearestParent<Project>();

        var tasks = target.Children.OfType<Task>().Select(t => new
        {
            name = t.Name,
            duration = t.DurationText,
            index = t.Index,
            succeeded = !t.Children.OfType<Error>().Any(),
        }).ToArray();

        return JsonHelper.Serialize(new
        {
            targetName = target.Name,
            projectName = parentProject?.Name,
            tasks,
        });
    }
}
