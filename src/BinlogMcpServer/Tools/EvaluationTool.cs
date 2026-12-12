using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

public static class EvaluationTool
{
    [McpServerTool, Description("Lists all project evaluations in the binlog. Evaluations represent MSBuild's property/item evaluation phase before targets run. Optionally filter by project file path. Results are paginated — use skip/maxResults to page through large builds.")]
    public static string binlog_list_evaluations(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional filter: only return evaluations whose project file path contains this string (case-insensitive substring match)")] string? projectFilePath = null,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var data = sessions.GetData(path);

        IEnumerable<KeyValuePair<string, List<ProjectEvaluation>>> entries = data.EvaluationsByPath;

        if (!string.IsNullOrEmpty(projectFilePath))
        {
            entries = entries.Where(kvp => kvp.Key.Contains(projectFilePath, StringComparison.OrdinalIgnoreCase));
        }

        var evaluations = entries
            .SelectMany(kvp => kvp.Value)
            .Select(eval => new EvaluationInfo(
                Id: eval.Id,
                ProjectFile: eval.ProjectFile,
                DurationMs: Math.Round(eval.Duration.TotalMilliseconds, 1),
                Name: eval.Name,
                TargetFramework: eval.TargetFramework,
                Configuration: eval.Configuration,
                Platform: eval.Platform,
                Index: eval.Index
            ))
            .ToArray();

        var totalCount = evaluations.Length;
        var result = evaluations.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new EvaluationListResult(
            TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, Evaluations: result));
    }

    [McpServerTool, Description("Gets the global properties for a specific project evaluation. Global properties are properties passed to MSBuild from the command line or parent project. Use binlog_list_evaluations to find the evaluationIndex first.")]
    public static string binlog_get_evaluation_global_properties(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree Index of the ProjectEvaluation node (obtained from binlog_list_evaluations)")] int evaluationIndex)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(evaluationIndex);

        if (node is not ProjectEvaluation eval)
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {evaluationIndex} is not a ProjectEvaluation (found: {node?.TypeName ?? "null"})"));
        }

        var globalFolder = eval.FindChild<Folder>("Global");

        if (globalFolder == null)
        {
            // Try finding any folder child with "Global" in the name
            globalFolder = eval.Children?
                .OfType<Folder>()
                .FirstOrDefault(f => f.Name != null && f.Name.Contains("Global", StringComparison.OrdinalIgnoreCase));
        }

        if (globalFolder == null)
        {
            return JsonHelper.Serialize(new EvaluationGlobalPropertiesResult(
                EvaluationIndex: evaluationIndex,
                ProjectFile: eval.ProjectFile,
                Count: 0,
                Properties: new Dictionary<string, string>()
            ));
        }

        var properties = new Dictionary<string, string>();
        foreach (var prop in globalFolder.Children.OfType<Property>())
        {
            properties[prop.Name] = prop.Value;
        }

        return JsonHelper.Serialize(new EvaluationGlobalPropertiesResult(
            EvaluationIndex: evaluationIndex,
            ProjectFile: eval.ProjectFile,
            Count: properties.Count,
            Properties: properties
        ));
    }

    [McpServerTool, Description("Gets properties from a specific project evaluation. Returns the final evaluated values of MSBuild properties. Optionally filter by property names. Use binlog_list_evaluations to find the evaluationIndex first.")]
    public static string binlog_get_evaluation_properties_by_name(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree Index of the ProjectEvaluation node (obtained from binlog_list_evaluations)")] int evaluationIndex,
        [Description("Optional comma-separated list of exact property names to retrieve (case-insensitive). Takes precedence over nameFilter.")] string? propertyNames = null,
        [Description("Optional substring filter on property name (case-insensitive). Ignored when propertyNames is set.")] string? nameFilter = null)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(evaluationIndex);

        if (node is not ProjectEvaluation eval)
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {evaluationIndex} is not a ProjectEvaluation (found: {node?.TypeName ?? "null"})"));
        }

        var allProperties = eval.GetProperties();

        Dictionary<string, string> result;

        if (!string.IsNullOrWhiteSpace(propertyNames))
        {
            var names = propertyNames
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            result = allProperties
                .Where(kvp => names.Contains(kvp.Key))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        }
        else if (!string.IsNullOrWhiteSpace(nameFilter))
        {
            result = allProperties
                .Where(kvp => kvp.Key.Contains(nameFilter, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        }
        else
        {
            result = allProperties;
        }

        return JsonHelper.Serialize(new EvaluationPropertiesResult(
            EvaluationIndex: evaluationIndex,
            ProjectFile: eval.ProjectFile,
            Count: result.Count,
            Properties: result
        ));
    }

    [McpServerTool, Description("Searches for a named MSBuild property across all project evaluations. Returns the final value of the property in each evaluation that has it.")]
    public static string binlog_find_property(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Property name to search for (exact match, case-insensitive)")] string propertyName,
        [Description("Optional substring filter on project file path")] string? projectFilter = null,
        [Description("Maximum number of results to return (default: 100)")] int maxResults = 100)
    {
        var data = sessions.GetData(path);

        var matches = data.EvaluationsByPath
            .SelectMany(kvp => kvp.Value)
            .Where(eval => string.IsNullOrEmpty(projectFilter) ||
                (eval.ProjectFile?.Contains(projectFilter, StringComparison.OrdinalIgnoreCase) == true))
            .Select(eval =>
            {
                var props = eval.GetProperties();
                if (!props.TryGetValue(propertyName, out var value)) return null;
                return new FindPropertyMatch(eval.Index, eval.ProjectFile, eval.TargetFramework, value);
            })
            .Where(r => r != null)
            .Take(maxResults)
            .ToArray();

        return JsonHelper.Serialize(new FindPropertyResult(propertyName, matches.Length, matches!));
    }

    [McpServerTool, Description("Gets items from a specific project evaluation grouped by item type (e.g. Compile, PackageReference, ProjectReference). Each item includes its item spec (identity) and metadata. Optionally filter by item type names. Use binlog_list_evaluations to find the evaluationIndex first.")]
    public static string binlog_get_evaluation_items_by_name(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree Index of the ProjectEvaluation node (obtained from binlog_list_evaluations)")] int evaluationIndex,
        [Description("Optional comma-separated list of item type names to retrieve (e.g. 'Compile,PackageReference'). Case-insensitive. If empty or null, returns all item types.")] string? itemTypeNames = null,
        [Description("Maximum number of items to return per item type (default: 100)")] int maxItemsPerType = 100)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(evaluationIndex);

        if (node is not ProjectEvaluation eval)
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {evaluationIndex} is not a ProjectEvaluation (found: {node?.TypeName ?? "null"})"));
        }

        var itemsFolder = eval.FindChild<Folder>("Items");

        if (itemsFolder == null)
        {
            // Try finding any folder child with "Items" in the name
            itemsFolder = eval.Children?
                .OfType<Folder>()
                .FirstOrDefault(f => f.Name != null && f.Name.Contains("Items", StringComparison.OrdinalIgnoreCase));
        }

        if (itemsFolder == null)
        {
            return JsonHelper.Serialize(new EvaluationItemsResult(
                EvaluationIndex: evaluationIndex,
                ProjectFile: eval.ProjectFile,
                ItemTypes: Array.Empty<EvaluationItemType>()
            ));
        }

        var addItems = itemsFolder.Children.OfType<AddItem>();

        HashSet<string>? filterNames = null;
        if (!string.IsNullOrWhiteSpace(itemTypeNames))
        {
            filterNames = itemTypeNames
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        if (filterNames != null)
        {
            addItems = addItems.Where(ai => ai.Name != null && filterNames.Contains(ai.Name));
        }

        var itemTypes = addItems.Select(addItem =>
        {
            var items = addItem.Children
                .OfType<Item>()
                .Take(maxItemsPerType)
                .Select(item =>
                {
                    var metadata = item.Children
                        .OfType<Metadata>()
                        .ToDictionary(m => m.Name, m => m.Value);

                    return new EvaluationItem(
                        Name: item.Name,
                        Metadata: metadata.Count > 0 ? metadata : null
                    );
                })
                .ToArray();

            return new EvaluationItemType(
                ItemType: addItem.Name,
                Count: addItem.Children.OfType<Item>().Count(),
                Truncated: addItem.Children.OfType<Item>().Count() > maxItemsPerType,
                Items: items
            );
        }).ToArray();

        return JsonHelper.Serialize(new EvaluationItemsResult(
            EvaluationIndex: evaluationIndex,
            ProjectFile: eval.ProjectFile,
            ItemTypes: itemTypes
        ));
    }

    [McpServerTool, Description("Returns the effective preprocessed MSBuild XML (equivalent to msbuild /pp) for a project evaluation with all <Import> elements recursively inlined. Supports optional filePath and 1-based line windowing (startLine/endLine).")]
    public static string binlog_preprocess_evaluation(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree Index of the ProjectEvaluation node (obtained from binlog_list_evaluations)")] int evaluationIndex,
        [Description("Optional embedded file path or unique suffix to preprocess. Defaults to the evaluation's own project file.")] string? filePath = null,
        [Description("First line to return (1-based, inclusive). Default: 1.")] int? startLine = null,
        [Description("Last line to return (1-based, inclusive). Default: startLine + 499. Capped at 5000 lines per call.")] int? endLine = null)
    {
        var data = sessions.GetData(path);
        var node = data.Build.FindDescendant(evaluationIndex);

        if (node is not ProjectEvaluation eval)
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {evaluationIndex} is not a ProjectEvaluation (found: {node?.TypeName ?? "null"})"));
        }

        var manager = data.PreprocessedFileManager;
        if (manager == null)
        {
            return JsonHelper.Serialize(new ErrorResult("Binlog has no PreprocessedFileManager (embedded source files are not available)."));
        }

        string sourceFilePath;
        if (string.IsNullOrWhiteSpace(filePath))
        {
            if (string.IsNullOrEmpty(eval.SourceFilePath))
            {
                return JsonHelper.Serialize(new ErrorResult($"ProjectEvaluation at index {evaluationIndex} has no SourceFilePath."));
            }
            sourceFilePath = eval.SourceFilePath;
        }
        else
        {
            if (!SourceFileTool.TryResolveEmbeddedFile(data, filePath, out var resolvedPath, out _, out var resolveError))
            {
                return JsonHelper.Serialize(new ErrorResult(resolveError!));
            }
            sourceFilePath = resolvedPath!;
        }

        string preprocessed;
        lock (manager)
        {
            preprocessed = manager.GetPreprocessedText(
                sourceFilePath,
                PreprocessedFileManager.GetEvaluationKey(eval));
        }

        if (string.IsNullOrEmpty(preprocessed))
        {
            return JsonHelper.Serialize(new ErrorResult(
                $"No preprocessed text available for '{sourceFilePath}' in evaluation {evaluationIndex}. The file may not be embedded or may not be part of this evaluation's import chain."));
        }

        var sourceText = new SourceText(preprocessed);
        if (!SourceFileTool.TrySliceLines(sourceText, startLine, endLine, out var slice, out var sliceError))
        {
            return JsonHelper.Serialize(new ErrorResult(sliceError!));
        }

        return JsonHelper.Serialize(new PreprocessedFileContent(
            FilePath: sourceFilePath,
            EvaluationIndex: evaluationIndex,
            ProjectFile: eval.ProjectFile,
            TotalLines: slice.TotalLines,
            StartLine: slice.StartLine,
            EndLine: slice.EndLine,
            Truncated: slice.Truncated,
            Content: slice.Content));
    }
}
