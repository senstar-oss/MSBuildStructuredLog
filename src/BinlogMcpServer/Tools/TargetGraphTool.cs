using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class TargetGraphTool
{
    [McpServerTool, Description("Returns target dependency relationships for a project evaluation. If targetName is provided, shows that target's BeforeTargets, AfterTargets, DependsOnTargets, and reverse relationships. If targetName is null, lists all targets and root targets.")]
    public static string binlog_get_target_graph(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree Index of the ProjectEvaluation node (obtained from binlog_list_evaluations)")] int evaluationIndex,
        [Description("Specific target name to get dependency info for. If null, lists all targets.")] string? targetName = null,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(evaluationIndex);

        if (node is not ProjectEvaluation eval)
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {evaluationIndex} is not a ProjectEvaluation (found: {node?.TypeName ?? "null"})"));
        }

        var targetGraphManager = build.TargetGraphManager;
        if (targetGraphManager == null)
        {
            return JsonHelper.Serialize(new ErrorResult("Target graph manager not available"));
        }

        var targetGraph = targetGraphManager.GetTargetGraph(eval);
        if (targetGraph == null)
        {
            return JsonHelper.Serialize(new ErrorResult("Target graph not available for this evaluation. Ensure the binlog was recorded with /p:MSBuildLogProjectImports=true"));
        }

        if (targetName != null)
        {
            var targetNode = targetGraph.GetTarget(targetName);
            if (targetNode == null)
            {
                return JsonHelper.Serialize(new ErrorResult($"Target '{targetName}' not found in the target graph"));
            }

            // Direct relationships
            var beforeTargets = targetNode.BeforeTargets?.Select(t => t.Name).ToArray() ?? Array.Empty<string>();
            var afterTargets = targetNode.AfterTargets?.Select(t => t.Name).ToArray() ?? Array.Empty<string>();
            var dependsOnTargets = targetNode.DependsOnTargets?.Select(t => t.Name).ToArray() ?? Array.Empty<string>();

            // Reverse relationships
            var allTargets = targetGraph.AllTargets;
            var runsBefore = allTargets
                .Where(t => t.BeforeTargets != null && t.BeforeTargets.Contains(targetNode))
                .Select(t => t.Name).ToArray();
            var runsAfter = allTargets
                .Where(t => t.AfterTargets != null && t.AfterTargets.Contains(targetNode))
                .Select(t => t.Name).ToArray();
            var dependedOnBy = allTargets
                .Where(t => t.DependsOnTargets != null && t.DependsOnTargets.Contains(targetNode))
                .Select(t => t.Name).ToArray();

            var detail = new TargetGraphNode(
                Name: targetNode.Name,
                BeforeTargets: beforeTargets,
                AfterTargets: afterTargets,
                DependsOnTargets: dependsOnTargets,
                RunsBeforeThis: runsBefore,
                RunsAfterThis: runsAfter,
                DependedOnBy: dependedOnBy);

            return JsonHelper.Serialize(new TargetGraphResult(
                EvaluationIndex: evaluationIndex,
                ProjectFile: eval.ProjectFile,
                TargetName: targetName,
                TotalTargetCount: allTargets.Count(),
                RootTargets: targetGraph.RootTargets?.ToArray(),
                Detail: detail,
                Summary: null));
        }
        else
        {
            // List all targets
            var allTargets = targetGraph.AllTargets;
            var summaries = allTargets
                .Select(t => new TargetGraphSummary(
                    Name: t.Name,
                    BeforeTargetCount: t.BeforeTargets?.Count ?? 0,
                    AfterTargetCount: t.AfterTargets?.Count ?? 0,
                    DependsOnTargetCount: t.DependsOnTargets?.Count ?? 0))
                .Take(maxResults)
                .ToArray();

            return JsonHelper.Serialize(new TargetGraphResult(
                EvaluationIndex: evaluationIndex,
                ProjectFile: eval.ProjectFile,
                TargetName: null,
                TotalTargetCount: allTargets.Count(),
                RootTargets: targetGraph.RootTargets?.ToArray(),
                Detail: null,
                Summary: summaries));
        }
    }
}
