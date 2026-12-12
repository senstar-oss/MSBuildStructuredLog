using System.ComponentModel;
using BinlogMcpServer.Tools;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools.Capability;

[McpServerToolType]
public static class StructureTool
{
    [McpServerTool(ReadOnly = true, Idempotent = true), Description("""
        Navigates and lists structural elements of a build: projects, targets, tasks, tree nodes, and dependency graphs.

        Entity values and their required/optional parameters:

          projects          — List all projects in the build.
                              Optional: nameFilter, uniqueOnly (default true), maxResults, skip.

          targets           — List targets inside a specific project.
                              Required: projectIndex.
                              Optional: nameFilter, hideSkipped (default true), maxResults, skip.

          tasks             — List tasks across the entire build.
                              Optional: nameFilter, projectFilter, maxResults, skip.

          tree              — Inspect a subtree at any node by its tree index.
                              Required: nodeIndex.
                              Optional: depth (default 2).

          project_references — The project dependency graph showing which projects reference which.
                              Optional: pathFilter (substring match on project paths), maxResults, skip.

          target_graph      — Target dependency relationships (BeforeTargets/AfterTargets/DependsOnTargets) for a project evaluation.
                              Required: evaluationIndex.
                              Optional: targetName (focus on one target), maxResults.

          target_info       — Detailed information about a specific target (children, messages).
                              Required: projectIndex, targetIndex.

          task_info         — Detailed information about a specific task (parameters, outputs, messages).
                              Required: nodeIndex (the task's tree index).

          tasks_in_target   — List all tasks within a specific target.
                              Required: nodeIndex (the target's tree index).

          target_frameworks — Lists all multi-targeted project invocations grouped by project file. Shows per-TFM build time, error count, and warning count.
                              Optional: nameFilter (project path substring). Only returns projects with multiple TFM invocations unless nameFilter is set.

        Note: for performance data (expensive projects/targets/tasks, timeline, critical path, per-target timing), use binlog_performance.
        """)]
    public static string binlog_structure(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Entity to query: 'projects' | 'targets' | 'tasks' | 'tree' | 'project_references' | 'target_graph' | 'target_info' | 'task_info' | 'tasks_in_target' | 'target_frameworks'")] string entity,
        [Description("Name/path substring filter (projects, targets, tasks, project_target_times)")] string? nameFilter = null,
        [Description("Project name/path substring filter (tasks)")] string? projectFilter = null,
        [Description("Tree index of the project node — use 'projects' first to discover (targets, target_info, project_target_times)")] int? projectIndex = null,
        [Description("Tree index of the target node — use 'targets' first to discover (target_info)")] int? targetIndex = null,
        [Description("Tree index of the evaluation node — use binlog_evaluation entity='list' to discover (target_graph)")] int? evaluationIndex = null,
        [Description("Generic tree index of any node (tree, task_info, tasks_in_target)")] int? nodeIndex = null,
        [Description("How many levels of children to include when browsing the tree (default: 2)")] int depth = 2,
        [Description("When true, hide skipped targets (targets, default: true)")] bool hideSkipped = true,
        [Description("When true, deduplicate projects by file path, keeping the longest-running invocation (projects, default: true)")] bool uniqueOnly = true,
        [Description("Substring filter on project file paths (project_references)")] string? pathFilter = null,
        [Description("Target name for dependency lookup (target_graph)")] string? targetName = null,
        [Description("Maximum number of results to return")] int maxResults = 200,
        [Description("Number of results to skip for pagination")] int skip = 0)
    {
        return entity.ToLowerInvariant() switch
        {
            "projects"  => ProjectsTool.binlog_get_projects(sessions, path, nameFilter, uniqueOnly, maxResults, skip),
            "targets"   => TargetsTool.binlog_get_targets(sessions, path, RequireInt(projectIndex, "projectIndex", "targets"), nameFilter, hideSkipped, maxResults, skip),
            "tasks"     => TasksTool.binlog_get_tasks(sessions, path, nameFilter, projectFilter, maxResults, skip),
            "tree"      => TreeNavigationTool.binlog_get_tree(sessions, path, RequireInt(nodeIndex, "nodeIndex", "tree"), depth),
            "project_references" => ProjectReferenceTool.binlog_get_project_references(sessions, path, pathFilter ?? projectFilter, maxResults, skip),
            "target_graph"   => TargetGraphTool.binlog_get_target_graph(sessions, path, RequireInt(evaluationIndex, "evaluationIndex", "target_graph"), targetName, maxResults),
            "target_info"    => TargetInfoTool.binlog_get_target_info(sessions, path, RequireInt(projectIndex, "projectIndex", "target_info"), RequireInt(targetIndex, "targetIndex", "target_info")),
            "task_info"         => TaskInfoTool.binlog_get_task_info(sessions, path, RequireInt(nodeIndex, "nodeIndex", "task_info")),
            "tasks_in_target"   => TaskInfoTool.binlog_list_tasks_in_target(sessions, path, RequireInt(nodeIndex, "nodeIndex", "tasks_in_target")),
            "target_frameworks" => TargetFrameworksTool.binlog_target_frameworks(sessions, path, nameFilter),
            _ => $"{{\"error\": \"Unknown entity '{entity}'. Valid: projects, targets, tasks, tree, project_references, target_graph, target_info, task_info, tasks_in_target, target_frameworks\"}}"
        };
    }

    private static int RequireInt(int? value, string paramName, string entity) =>
        value ?? throw new ArgumentException($"'{paramName}' is required for entity '{entity}'");
}
