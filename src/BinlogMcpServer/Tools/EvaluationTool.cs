using System.ComponentModel;
using System.Linq;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class EvaluationTool
{
    [McpServerTool, Description("Lists all project evaluations in the binlog. Evaluations represent MSBuild's property/item evaluation phase before targets run. Optionally filter by project file path. Returns evaluation id, projectFile, duration, name, targetFramework, configuration, platform, and tree index for further inspection.")]
    public static string binlog_list_evaluations(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional filter: only return evaluations whose project file path contains this string (case-insensitive substring match)")] string? projectFilePath = null)
    {
        var data = sessions.GetData(path);

        IEnumerable<KeyValuePair<string, List<ProjectEvaluation>>> entries = data.EvaluationsByPath;

        if (!string.IsNullOrEmpty(projectFilePath))
        {
            entries = entries.Where(kvp => kvp.Key.Contains(projectFilePath, StringComparison.OrdinalIgnoreCase));
        }

        var evaluations = entries
            .SelectMany(kvp => kvp.Value)
            .Select(eval => new
            {
                id = eval.Id,
                projectFile = eval.ProjectFile,
                durationMs = Math.Round(eval.Duration.TotalMilliseconds, 1),
                name = eval.Name,
                targetFramework = eval.TargetFramework,
                configuration = eval.Configuration,
                platform = eval.Platform,
                index = eval.Index,
            })
            .ToArray();

        return JsonHelper.Serialize(new { count = evaluations.Length, evaluations });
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
            return JsonHelper.Serialize(new { error = $"Node at index {evaluationIndex} is not a ProjectEvaluation (found: {node?.TypeName ?? "null"})" });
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
            return JsonHelper.Serialize(new
            {
                evaluationIndex,
                projectFile = eval.ProjectFile,
                count = 0,
                properties = new Dictionary<string, string>()
            });
        }

        var properties = new Dictionary<string, string>();
        foreach (var prop in globalFolder.Children.OfType<Property>())
        {
            properties[prop.Name] = prop.Value;
        }

        return JsonHelper.Serialize(new
        {
            evaluationIndex,
            projectFile = eval.ProjectFile,
            count = properties.Count,
            properties
        });
    }

    [McpServerTool, Description("Gets properties from a specific project evaluation. Returns the final evaluated values of MSBuild properties. Optionally filter by property names. Use binlog_list_evaluations to find the evaluationIndex first.")]
    public static string binlog_get_evaluation_properties_by_name(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree Index of the ProjectEvaluation node (obtained from binlog_list_evaluations)")] int evaluationIndex,
        [Description("Optional comma-separated list of property names to retrieve (case-insensitive). If empty or null, returns all properties.")] string? propertyNames = null)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(evaluationIndex);

        if (node is not ProjectEvaluation eval)
        {
            return JsonHelper.Serialize(new { error = $"Node at index {evaluationIndex} is not a ProjectEvaluation (found: {node?.TypeName ?? "null"})" });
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
        else
        {
            result = allProperties;
        }

        return JsonHelper.Serialize(new
        {
            evaluationIndex,
            projectFile = eval.ProjectFile,
            count = result.Count,
            properties = result
        });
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
            return JsonHelper.Serialize(new { error = $"Node at index {evaluationIndex} is not a ProjectEvaluation (found: {node?.TypeName ?? "null"})" });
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
            return JsonHelper.Serialize(new
            {
                evaluationIndex,
                projectFile = eval.ProjectFile,
                itemTypes = Array.Empty<object>()
            });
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

                    return new
                    {
                        name = item.Name,
                        metadata = metadata.Count > 0 ? metadata : null,
                    };
                })
                .ToArray();

            return new
            {
                itemType = addItem.Name,
                count = addItem.Children.OfType<Item>().Count(),
                truncated = addItem.Children.OfType<Item>().Count() > maxItemsPerType,
                items,
            };
        }).ToArray();

        return JsonHelper.Serialize(new
        {
            evaluationIndex,
            projectFile = eval.ProjectFile,
            itemTypes
        });
    }
}
