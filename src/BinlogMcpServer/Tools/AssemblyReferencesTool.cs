using System;
using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

public static class AssemblyReferencesTool
{
    [McpServerTool, Description("Returns assembly references resolved by the ResolveAssemblyReference (RAR) task. Includes used/unused search path locations and total RAR duration. Optional project filter.")]
    public static string binlog_assembly_references(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional project path substring filter")] string? projectFilter = null,
        [Description("Maximum number of resolved references to return (default: 200)")] int maxResults = 200,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);

        // Get global used/unused search path summaries added by ResolveAssemblyReferenceAnalyzer
        var usedFolder = build.FindChild<Folder>(Strings.UsedAssemblySearchPathsLocations);
        var unusedFolder = build.FindChild<Folder>(Strings.UnusedAssemblySearchPathsLocations);

        var usedPaths = usedFolder?.Children.OfType<Item>().Select(i => i.Text).OrderBy(s => s).ToArray() ?? [];
        var unusedPaths = unusedFolder?.Children.OfType<Item>().Select(i => i.Text).OrderBy(s => s).ToArray() ?? [];

        // Walk the build tree to find all RAR tasks
        var rarTasks = build.FindChildrenRecursive<ResolveAssemblyReferenceTask>();

        IEnumerable<ResolveAssemblyReferenceTask> filteredTasks = rarTasks;
        if (!string.IsNullOrEmpty(projectFilter))
        {
            filteredTasks = rarTasks.Where(t =>
                t.GetNearestParent<Project>()?.ProjectFile?.Contains(projectFilter, StringComparison.OrdinalIgnoreCase) == true);
        }

        var taskArray = filteredTasks.ToArray();
        var totalDuration = taskArray.Aggregate(TimeSpan.Zero, (acc, t) => acc + t.Duration);

        // Extract resolved references from each RAR task's Results folder
        const string ResolvedFilePathIs = "Resolved file path is \"";

        var allRefs = taskArray
            .SelectMany(rar =>
            {
                var project = rar.GetNearestParent<Project>();
                var results = rar.FindChild<Folder>(Strings.Results);
                if (results == null) return Enumerable.Empty<ResolvedAssemblyEntry>();

                return results.Children.OfType<Parameter>().Select(param =>
                {
                    var resolvedPathNode = param.FindChild<Item>(
                        static i => i.ToString().StartsWith(ResolvedFilePathIs, StringComparison.Ordinal));
                    string? resolvedPath = null;
                    if (resolvedPathNode != null)
                    {
                        var text = resolvedPathNode.ToString();
                        resolvedPath = text.Substring(ResolvedFilePathIs.Length, text.Length - ResolvedFilePathIs.Length - 2);
                    }
                    return new ResolvedAssemblyEntry(
                        Name: param.Name ?? string.Empty,
                        ResolvedPath: resolvedPath,
                        ProjectFile: project?.ProjectFile);
                });
            })
            .OrderBy(r => r.Name)
            .ToArray();

        var paged = allRefs.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new AssemblyReferencesResult(
            TotalRARDuration: totalDuration.ToString(@"hh\:mm\:ss\.fff"),
            RARTaskCount: taskArray.Length,
            UsedSearchPaths: usedPaths,
            UnusedSearchPaths: unusedPaths,
            TotalCount: allRefs.Length,
            Count: paged.Length,
            Truncated: skip + paged.Length < allRefs.Length,
            References: paged));
    }
}
