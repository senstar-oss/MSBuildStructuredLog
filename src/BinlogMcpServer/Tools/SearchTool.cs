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
    [McpServerTool(ReadOnly = true, Idempotent = true), Description("Searches the build tree using the structured log viewer query syntax. Supports type filters ($error, $warning, $message, $task, $target, $project), hierarchical queries (under(), notunder(), project()), name/value filters (name=, value=), time constraints (start<, start>, end<, end>), duration ($time), and more. Returns matching nodes with their type and parent context.")]
    public static string binlog_search(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Search query string. Examples: '$error', '$task Csc', 'under($target Build) $message', '$time $task', 'name=Configuration'")] string query,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200,
        [Description("Optional project file path substring filter applied after search (case-insensitive). Tip: the DSL also supports project() syntax, e.g. 'project(foo.vcxproj) $error'.")] string? projectFilter = null)
    {
        var build = sessions.OpenBuild(path);

        // When projectFilter is active we fetch more results internally before post-filtering
        int searchLimit = string.IsNullOrEmpty(projectFilter) ? maxResults : Math.Min(maxResults * 20, 10000);

        var search = new Search(
            new[] { build },
            build.StringTable.Instances,
            searchLimit,
            markResultsInTree: false);

        var results = search.FindNodes(query, CancellationToken.None);
        var resultList = results.ToList();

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

        var output = filtered.Take(maxResults).Select(r => new SearchResultEntry(
            Type: r.Node?.TypeName,
            Text: Truncate(r.Node?.GetFullText(), 2000),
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
