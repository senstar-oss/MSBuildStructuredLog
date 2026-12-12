using System.ComponentModel;
using BinlogMcpServer.Tools;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools.Capability;

[McpServerToolType]
public static class PerformanceTool
{
    [McpServerTool(ReadOnly = true, Idempotent = true), Description("""
        Analyzes build performance: identifies slow projects, targets, tasks, and analyzers; shows the parallel build timeline; and calculates the critical dependency path.

        Scope values and their parameters:

          projects          — Rank projects by duration (exclusive = subtracts cross-project MSBuild call time).
                             Optional: topN (default 20), excludeTargets (comma-sep target names to exclude from exclusive time), sortByExclusive (default true).

          targets           — Rank target types by total execution time across the whole build.
                             Optional: topN (default 20).

          tasks             — Rank task types by total execution time across the whole build.
                             Optional: topN (default 20).

          analyzers         — Rank Roslyn analyzers and source generators by total time across all Csc invocations.
                             Optional: topN (default 20).

          task_analyzers    — Per-assembly analyzer/generator breakdown for a specific Csc task.
                             Required: taskIndex (tree index of a Csc task — use binlog_structure entity='tasks' with nameFilter='Csc' to find it).

          timeline          — Parallel build timeline: which projects/targets/tasks ran on which MSBuild node and when.
                             Optional: nodeIdFilter (restrict to one MSBuild node ID), typeFilter ('Project'|'Target'|'Task'), maxBlocksPerLane (default 100), maxLanes (default 20).

          critical_path     — The longest dependency chain through the project reference graph (the bottleneck for parallelism).

          project_build_time — Inclusive and exclusive build time for one specific project.
                             Required: projectIndex.
                             Optional: excludeTargets (comma-sep target names to exclude from exclusive calculation).

          project_target_times — Per-target timing breakdown within one project.
                             Required: projectIndex.
                             Optional: nameFilter (target name filter), sortBy ('inclusive'|'exclusive'), maxResults, skip.

          target_executions — All executions of a specific named target across the build, ranked by duration.
                             Required: targetName.
                             Optional: topN (default 50).
        """)]
    public static string binlog_performance(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Scope: 'projects' | 'targets' | 'tasks' | 'analyzers' | 'task_analyzers' | 'timeline' | 'critical_path' | 'project_build_time' | 'project_target_times' | 'target_executions'")] string scope,
        [Description("Number of top results to return (projects, targets, tasks, analyzers, target_executions)")] int topN = 20,
        [Description("Comma-separated target names to exclude from exclusive duration (projects, project_build_time)")] string? excludeTargets = null,
        [Description("Sort by exclusive time when true, inclusive when false (projects, default: true)")] bool sortByExclusive = true,
        [Description("Tree index of the project node — use binlog_structure entity='projects' to discover (project_build_time, project_target_times)")] int? projectIndex = null,
        [Description("Tree index of a Csc task node — use binlog_structure entity='tasks' with nameFilter='Csc' (task_analyzers)")] int? taskIndex = null,
        [Description("Target name to find all executions of (target_executions)")] string? targetName = null,
        [Description("Filter the timeline to a specific MSBuild node ID (timeline)")] int? nodeIdFilter = null,
        [Description("Filter timeline by node type: 'Project' | 'Target' | 'Task' (timeline)")] string? typeFilter = null,
        [Description("Max timeline blocks per node lane (timeline, default: 100)")] int maxBlocksPerLane = 100,
        [Description("Max number of node lanes to return (timeline, default: 20)")] int maxLanes = 20,
        [Description("Target name substring filter (project_target_times)")] string? nameFilter = null,
        [Description("Sort project_target_times by: 'inclusive' | 'exclusive'")] string? sortBy = null,
        [Description("Maximum number of results (project_target_times)")] int maxResults = 200,
        [Description("Pagination offset (project_target_times)")] int skip = 0)
    {
        return scope.ToLowerInvariant() switch
        {
            "projects"        => ExpensiveProjectsTool.binlog_get_expensive_projects(sessions, path, topN, excludeTargets, sortByExclusive),
            "targets"         => ExpensiveTargetsTool.binlog_get_expensive_targets(sessions, path, topN),
            "tasks"           => ExpensiveTasksTool.binlog_get_expensive_tasks(sessions, path, topN),
            "analyzers"       => AnalyzerTool.binlog_get_expensive_analyzers(sessions, path, topN),
            "task_analyzers"  => AnalyzerTool.binlog_get_task_analyzers(sessions, path, RequireInt(taskIndex, "taskIndex", "task_analyzers")),
            "timeline"        => TimelineTool.binlog_get_timeline(sessions, path, nodeIdFilter, typeFilter, maxBlocksPerLane, maxLanes),
            "critical_path"   => ProjectReferenceTool.binlog_get_critical_path(sessions, path),
            "project_build_time" => ProjectBuildTimeTool.binlog_get_project_build_time(sessions, path, RequireInt(projectIndex, "projectIndex", "project_build_time"), excludeTargets),
            "project_target_times" => ProjectTargetTimesTool.binlog_get_project_target_times(sessions, path, RequireInt(projectIndex, "projectIndex", "project_target_times"), nameFilter, sortBy, maxResults, skip),
            "target_executions"   => SearchTargetsTool.binlog_search_targets(sessions, path, RequireString(targetName, "targetName", "target_executions"), topN),
            _ => $"{{\"error\": \"Unknown scope '{scope}'. Valid: projects, targets, tasks, analyzers, task_analyzers, timeline, critical_path, project_build_time, project_target_times, target_executions\"}}"
        };
    }

    private static int RequireInt(int? value, string paramName, string scope) =>
        value ?? throw new ArgumentException($"'{paramName}' is required for scope '{scope}'");

    private static string RequireString(string? value, string paramName, string scope) =>
        value ?? throw new ArgumentException($"'{paramName}' is required for scope '{scope}'");
}
