using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ProjectsTool
{
    [McpServerTool, Description("Lists all projects in the build with their name, file path, success status, duration, entry targets, and tree index for further navigation. Results are paginated — use skip/maxResults to page through large builds. Use uniqueOnly=true to deduplicate by project file path (keeps longest-running invocation).")]
    public static string binlog_get_projects(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional project name/path filter (case-insensitive substring match)")] string? nameFilter = null,
        [Description("When true, returns only one entry per unique project file path (the longest-running invocation). Useful for understanding solution structure without seeing repeated MSBuild invocations of the same project.")] bool uniqueOnly = false,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var projects = build.FindChildrenRecursive<Project>();

        IEnumerable<Project> filtered = projects;
        if (!string.IsNullOrEmpty(nameFilter))
        {
            filtered = filtered.Where(p =>
                (p.Name != null && p.Name.Contains(nameFilter, StringComparison.OrdinalIgnoreCase)) ||
                (p.ProjectFile != null && p.ProjectFile.Contains(nameFilter, StringComparison.OrdinalIgnoreCase)));
        }

        if (uniqueOnly)
        {
            filtered = filtered
                .GroupBy(p => p.ProjectFile ?? p.Name ?? "")
                .Select(g => g.OrderByDescending(p => p.Duration).First());
        }

        var all = filtered.ToArray();
        var totalCount = all.Length;

        var result = all
            .Skip(skip)
            .Take(maxResults)
            .Select(p => new ProjectInfo(
                Name: p.Name,
                ProjectFile: p.ProjectFile,
                Duration: p.DurationText,
                StartTime: p.StartTime.ToString("O"),
                EndTime: p.EndTime.ToString("O"),
                NodeId: p.NodeId,
                Index: p.Index,
                TargetCount: p.Children.OfType<Target>().Count()
            )).ToArray();

        return JsonHelper.Serialize(new ProjectListResult(
            TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, Projects: result));
    }
}
