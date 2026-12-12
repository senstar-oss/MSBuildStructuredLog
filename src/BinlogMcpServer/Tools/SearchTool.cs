using System.ComponentModel;
using System.Linq;
using System.Threading;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using StructuredLogViewer;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class SearchTool
{
    [McpServerTool(ReadOnly = true, Idempotent = true), Description("Searches the build tree using the structured log viewer query syntax. Supports type filters ($error, $warning, $message, $task, $target, $project), hierarchical queries (under(), notunder(), project()), name/value filters (name=, value=), time constraints (start<, start>, end<, end>), duration ($time), and more. Returns matching nodes with their type, nodeIndex (for jumping directly to binlog_structure tree/target_info/task_info), and parent context. Set countOnly=true to get an exact uncapped count without returning entries.")]
    public static string binlog_search(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Search query string. Examples: '$error', '$task Csc', 'under($target Build) $message', '$time $task', 'name=Configuration'")] string query,
        [Description("Maximum number of results to return (default: 200). Ignored when countOnly is true.")] int maxResults = 200,
        [Description("Optional project file path substring filter applied after search (case-insensitive). Tip: the DSL also supports project() syntax, e.g. 'project(foo.vcxproj) $error'.")] string? projectFilter = null,
        [Description("When true, computes the exact uncapped total count of matching nodes (applying projectFilter if provided) and omits the results array. Default: false.")] bool countOnly = false)
    {
        var build = sessions.OpenBuild(path);

        int effectiveMax = Math.Max(maxResults, 1);

        // When countOnly is true, run uncapped; when projectFilter is active, fetch more before post-filtering
        int searchLimit = countOnly
            ? int.MaxValue
            : (string.IsNullOrEmpty(projectFilter) ? effectiveMax : Math.Min(effectiveMax * 20, 10000));

        List<StructuredLogViewer.SearchResult> resultList;
        var index = build.SearchIndex;
        if (index != null)
        {
            lock (index)
            {
                int savedMaxResults = index.MaxResults;
                bool savedMarkResultsInTree = index.MarkResultsInTree;
                try
                {
                    index.MaxResults = searchLimit;
                    index.MarkResultsInTree = false;
                    resultList = index.FindNodes(query, CancellationToken.None).ToList();
                }
                finally
                {
                    index.MaxResults = savedMaxResults;
                    index.MarkResultsInTree = savedMarkResultsInTree;
                }
            }
        }
        else
        {
            var search = new Search(
                new[] { build },
                build.StringTable.Instances,
                searchLimit,
                markResultsInTree: false);
            resultList = search.FindNodes(query, CancellationToken.None).ToList();
        }

        IEnumerable<StructuredLogViewer.SearchResult> filtered = resultList;
        if (!string.IsNullOrEmpty(projectFilter))
        {
            filtered = filtered.Where(r =>
            {
                var proj = r.Node?.GetNearestParent<Project>();
                return proj?.ProjectFile?.Contains(projectFilter, StringComparison.OrdinalIgnoreCase) == true
                    || (r.Node is Project p && p.ProjectFile?.Contains(projectFilter, StringComparison.OrdinalIgnoreCase) == true);
            });
        }

        if (countOnly)
        {
            int totalCount = filtered.Count();
            return JsonHelper.Serialize(new Models.SearchResult(
                Count: totalCount,
                Query: query,
                Results: null,
                CountOnly: true
            ));
        }

        var output = filtered.Take(effectiveMax).Select(r => new SearchResultEntry(
            Type: r.Node?.TypeName,
            Text: Truncate(r.Node?.GetFullText(), 2000),
            NodeIndex: r.Node is TimedNode tn ? tn.Index : null,
            ParentChain: GetParentChain(r.Node),
            Duration: r.Duration != default ? r.Duration.ToString() : null,
            StartTime: r.StartTime != default ? r.StartTime.ToString("O") : null,
            EndTime: r.EndTime != default ? r.EndTime.ToString("O") : null
        )).ToArray();

        return JsonHelper.Serialize(new Models.SearchResult(
            Count: output.Length,
            Query: query,
            Results: output
        ));
    }

    private static string[]? GetParentChain(BaseNode? node)
    {
        if (node == null) return null;

        var chain = new List<string>();
        var current = node.Parent;
        int depth = 0;
        while (current != null && depth < 5)
        {
            chain.Add($"{current.TypeName}: {Truncate(current.ToString(), 150)}");
            current = current.Parent;
            depth++;
        }
        chain.Reverse();
        return chain.Count > 0 ? chain.ToArray() : null;
    }

    private static string? Truncate(string? s, int maxLength)
    {
        if (s == null) return null;
        return s.Length <= maxLength ? s : s.Substring(0, maxLength) + "...";
    }
}
