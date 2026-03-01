using System.ComponentModel;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using BinlogMcpServer.Helpers;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ExpensiveProjectsTool
{
    [McpServerTool, Description("Lists the most expensive projects in the build by duration. Returns project name, file path, inclusive/exclusive duration, and target count. Exclusive duration subtracts cross-project MSBuild task time, showing actual work done in each project.")]
    public static string binlog_get_expensive_projects(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Number of top projects to return (default 20)")] int topN = 20,
        [Description("Comma-separated list of target names to exclude from exclusive time calculation (optional)")] string? excludeTargets = null,
        [Description("Sort by exclusive time (true) or inclusive time (false). Default true.")] bool sortByExclusive = true)
    {
        var build = sessions.OpenBuild(path);

        var excludeArray = !string.IsNullOrWhiteSpace(excludeTargets)
            ? excludeTargets.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : null;

        var timings = ProjectBuildTimeCache.GetOrCompute(build, Path.GetFullPath(path), excludeArray);

        var projects = build.FindChildrenRecursive<Project>();

        var result = projects
            .Where(p => timings.ContainsKey(p.Id))
            .Select(p =>
            {
                var data = timings[p.Id];
                return new ExpensiveProjectInfo(
                    Name: p.Name,
                    ProjectFile: p.ProjectFile,
                    Index: p.Index,
                    InclusiveMs: Math.Round(data.InclusiveMs, 1),
                    ExclusiveMs: Math.Round(data.ExclusiveMs, 1),
                    TargetCount: data.TargetCount
                );
            })
            .OrderByDescending(x => sortByExclusive ? x.ExclusiveMs : x.InclusiveMs)
            .Take(topN)
            .ToArray();

        return JsonHelper.Serialize(new ExpensiveProjectsResult(Count: result.Length, Projects: result));
    }
}
