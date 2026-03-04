using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ImportTool
{
    [McpServerTool, Description("Returns the import tree for a specific project evaluation. Shows all MSBuild file imports (and failed imports) in flattened order. Use binlog_list_evaluations to find the evaluationIndex first.")]
    public static string binlog_get_imports(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree Index of the ProjectEvaluation node (obtained from binlog_list_evaluations)")] int evaluationIndex,
        [Description("Optional substring filter on imported file paths (case-insensitive)")] string? pathFilter = null,
        [Description("Whether to include failed/skipped imports (NoImport nodes) (default: true)")] bool includeNoImports = true,
        [Description("Maximum number of results to return (default: 500)")] int maxResults = 500)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(evaluationIndex);

        if (node is not ProjectEvaluation eval)
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {evaluationIndex} is not a ProjectEvaluation (found: {node?.TypeName ?? "null"})"));
        }

        var importsFolder = eval.ImportsFolder;
        var entries = new List<ImportEntry>();

        if (importsFolder.HasChildren)
        {
            CollectImports(importsFolder, entries, 0);
        }

        // Apply filters
        if (!includeNoImports)
        {
            entries = entries.Where(e => !e.IsNotImported).ToList();
        }

        if (!string.IsNullOrEmpty(pathFilter))
        {
            entries = entries.Where(e =>
                (e.ImportedFilePath != null && e.ImportedFilePath.Contains(pathFilter, StringComparison.OrdinalIgnoreCase)) ||
                (e.ProjectFilePath != null && e.ProjectFilePath.Contains(pathFilter, StringComparison.OrdinalIgnoreCase))
            ).ToList();
        }

        var totalCount = entries.Count;
        var result = entries.Take(maxResults).ToArray();

        return JsonHelper.Serialize(new ImportListResult(
            TotalCount: totalCount,
            Count: result.Length,
            Truncated: result.Length < totalCount,
            EvaluationIndex: evaluationIndex,
            ProjectFile: eval.ProjectFile,
            Imports: result));
    }

    private static void CollectImports(TreeNode parent, List<ImportEntry> entries, int depth)
    {
        if (parent.Children == null) return;

        foreach (var child in parent.Children)
        {
            if (child is Import import)
            {
                entries.Add(new ImportEntry(
                    ProjectFilePath: import.ProjectFilePath,
                    ImportedFilePath: import.ImportedProjectFilePath,
                    Line: import.Line,
                    Column: import.Column,
                    IsNotImported: false,
                    Reason: null,
                    Depth: depth));

                // Recurse into nested imports
                if (import.HasChildren)
                {
                    CollectImports(import, entries, depth + 1);
                }
            }
            else if (child is NoImport noImport)
            {
                entries.Add(new ImportEntry(
                    ProjectFilePath: noImport.ProjectFilePath,
                    ImportedFilePath: noImport.ImportedFileSpec,
                    Line: noImport.Line,
                    Column: noImport.Column,
                    IsNotImported: true,
                    Reason: noImport.Reason,
                    Depth: depth));
            }
            else if (child is TreeNode treeNode && treeNode.HasChildren)
            {
                CollectImports(treeNode, entries, depth);
            }
        }
    }

    [McpServerTool, Description("Searches across ALL project evaluations to find which ones import a given file. Useful for understanding where a .props or .targets file is consumed.")]
    public static string binlog_find_import(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The file path to search for (case-insensitive substring match against imported file paths)")] string importedFilePath,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var data = sessions.GetData(path);
        var matches = new List<ImportSearchEntry>();

        foreach (var kvp in data.EvaluationsByPath)
        {
            foreach (var eval in kvp.Value)
            {
                var imports = eval.GetAllImportsTransitive();
                if (imports == null) continue;

                foreach (var import in imports)
                {
                    if (import.ImportedProjectFilePath != null &&
                        import.ImportedProjectFilePath.Contains(importedFilePath, StringComparison.OrdinalIgnoreCase))
                    {
                        matches.Add(new ImportSearchEntry(
                            EvaluationIndex: eval.Index,
                            EvaluationProjectFile: eval.ProjectFile,
                            ProjectFilePath: import.ProjectFilePath,
                            ImportedFilePath: import.ImportedProjectFilePath,
                            Line: import.Line,
                            Column: import.Column));
                    }
                }
            }
        }

        var totalCount = matches.Count;
        var result = matches.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new ImportSearchResult(
            TotalCount: totalCount,
            Count: result.Length,
            Truncated: skip + result.Length < totalCount,
            SearchPath: importedFilePath,
            Matches: result));
    }
}
