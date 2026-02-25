using System.ComponentModel;
using System.Linq;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class TasksTool
{
    [McpServerTool, Description("Lists all tasks in the build, optionally filtered by name. Returns task name, assembly, duration, source file, line number, and tree index.")]
    public static string binlog_get_tasks(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional task name filter (case-insensitive substring match)")] string? nameFilter = null)
    {
        var build = sessions.OpenBuild(path);
        var tasks = build.FindChildrenRecursive<Task>();

        IEnumerable<Task> filtered = tasks;
        if (!string.IsNullOrEmpty(nameFilter))
        {
            filtered = tasks.Where(t => t.Name != null && t.Name.Contains(nameFilter, StringComparison.OrdinalIgnoreCase));
        }

        var result = filtered.Select(t => new
        {
            name = t.Name,
            fromAssembly = t.FromAssembly,
            duration = t.DurationText,
            startTime = t.StartTime.ToString("O"),
            endTime = t.EndTime.ToString("O"),
            sourceFile = t.SourceFilePath,
            lineNumber = t.LineNumber,
            index = t.Index,
            project = t.GetNearestParent<Project>()?.Name,
            target = t.GetNearestParent<Target>()?.Name,
        }).ToArray();

        return JsonHelper.Serialize(new { count = result.Length, tasks = result });
    }
}
