using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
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
            return JsonHelper.Serialize(new ErrorResult($"Node at index {taskIndex} is not a Task (found: {taskNode?.TypeName ?? "null"})"));
        }

        var parentProject = task.GetNearestParent<Project>();
        var parentTarget = task.GetNearestParent<Target>();

        var parameters = task.Children.OfType<Folder>()
            .Where(f => f.Name == "Parameters")
            .SelectMany(f => f.Children)
            .OfType<Property>()
            .Select(p => new NameValuePair(p.Name, p.Value))
            .ToArray();

        var outputItems = task.Children.OfType<Folder>()
            .Where(f => f.Name == "OutputItems" || f.Name == "OutputProperties")
            .SelectMany(f => f.Children)
            .OfType<Property>()
            .Select(p => new NameValuePair(p.Name, p.Value))
            .Take(100)
            .ToArray();

        var messages = task.Children.OfType<Message>()
            .Select(m => m.Text)
            .Take(50)
            .ToArray();

        var result = new TaskDetailResult(
            Name: task.Name,
            FromAssembly: task.FromAssembly,
            Duration: task.DurationText,
            StartTime: task.StartTime.ToString("O"),
            EndTime: task.EndTime.ToString("O"),
            SourceFile: task.SourceFilePath,
            LineNumber: task.LineNumber,
            ParentProject: parentProject != null ? new ParentRef(parentProject.Name, parentProject.Index) : null,
            ParentTarget: parentTarget != null ? new ParentRef(parentTarget.Name, parentTarget.Index) : null,
            Parameters: parameters,
            OutputItems: outputItems,
            Messages: messages
        );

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
            return JsonHelper.Serialize(new ErrorResult($"Node at index {targetIndex} is not a Target (found: {targetNode?.TypeName ?? "null"})"));
        }

        var parentProject = target.GetNearestParent<Project>();

        var tasks = target.Children.OfType<Task>().Select(t => new TaskInTargetInfo(
            Name: t.Name,
            Duration: t.DurationText,
            Index: t.Index,
            Succeeded: !t.Children.OfType<Error>().Any()
        )).ToArray();

        return JsonHelper.Serialize(new TasksInTargetResult(
            TargetName: target.Name,
            ProjectName: parentProject?.Name,
            Tasks: tasks
        ));
    }
}
