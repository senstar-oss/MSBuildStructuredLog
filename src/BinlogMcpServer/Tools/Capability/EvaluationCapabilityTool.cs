using System.ComponentModel;
using BinlogMcpServer.Tools;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools.Capability;

[McpServerToolType]
public static class EvaluationCapabilityTool
{
    [McpServerTool(ReadOnly = true, Idempotent = true), Description("""
        Queries MSBuild project evaluation data: properties, items, imports, reassignment history, and preprocessed XML.

        Entity values and their parameters:

          list             — List all project evaluations (MSBuild property/item evaluation phase).
                             Optional: nameFilter (substring match on project file path), maxResults, skip.

          properties_global — Global properties (passed via command line) for one evaluation.
                             Required: evaluationIndex.

          properties       — All evaluated MSBuild properties for one evaluation.
                             Required: evaluationIndex.
                             Optional: names (comma-separated exact property names to retrieve; if omitted, returns all).
                                       nameFilter (substring match on property name; ignored when 'names' is set).

          find_property    — Search for a named property across ALL evaluations. Returns the value in each evaluation.
                             Required: nameFilter (the property name to find, exact match).
                             Optional: pathFilter (substring filter on project file path), maxResults.

          items            — Evaluated MSBuild items grouped by type for one evaluation.
                             Required: evaluationIndex.
                             Optional: names (comma-separated item types, e.g. 'Compile,PackageReference'),
                                       maxItemsPerType (default: 100).

          imports          — The import tree (which .props/.targets files were imported) for one evaluation.
                             Required: evaluationIndex.
                             Optional: pathFilter (substring filter on file paths in output),
                                       includeNoImports (default: true, include failed/skipped imports).

          find_import      — Search across ALL evaluations to find which ones import a specific file.
                             Required: pathFilter (substring of the imported file path to search for).
                             Optional: maxResults, skip.

          build_properties — All MSBuild properties seen anywhere in the build (across all evaluations and starts).
                             Optional: nameFilter (substring match on property name), maxResults, skip.

          reassignments    — Property reassignment history for one evaluation (tracks how property values changed).
                             Required: evaluationIndex.
                             Optional: nameFilter (specific property name; if omitted, summarizes all reassigned properties).

          preprocess       — Effective MSBuild XML (equivalent to `msbuild /pp`) with all <Import> elements recursively inlined for one evaluation.
                             Required: evaluationIndex.
                             Optional: filePath (embedded file path or unique suffix; defaults to the evaluation's project file),
                                       startLine (1-based inclusive, default: 1),
                                       endLine (1-based inclusive, default: startLine + 499, hard cap: 5000 lines per call).
        """)]
    public static string binlog_evaluation(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Entity to query: 'list' | 'properties_global' | 'properties' | 'find_property' | 'items' | 'imports' | 'find_import' | 'build_properties' | 'reassignments' | 'preprocess'")] string entity,
        [Description("Tree index of the evaluation node — use entity='list' to discover (required for properties_global, properties, items, imports, reassignments, preprocess)")] int? evaluationIndex = null,
        [Description("Substring text filter used by: list (project file path), properties (property name substring), build_properties (property name), reassignments (property name to focus on), find_property (exact property name to search for — required)")] string? nameFilter = null,
        [Description("Comma-separated names filter used by: properties (property names), items (item type names like 'Compile,PackageReference')")] string? names = null,
        [Description("File path filter/search: for imports — filters output by path; for find_import — the file path fragment to search for (required)")] string? pathFilter = null,
        [Description("Include failed/skipped imports in the import tree (imports only, default: true)")] bool includeNoImports = true,
        [Description("Maximum items to return per item type (items only, default: 100)")] int maxItemsPerType = 100,
        [Description("Maximum number of results to return")] int maxResults = 200,
        [Description("Number of results to skip for pagination")] int skip = 0,
        [Description("Optional embedded file path or unique suffix to preprocess (preprocess only; defaults to the evaluation's project file)")] string? filePath = null,
        [Description("First line to return, 1-based inclusive (preprocess only, default: 1)")] int? startLine = null,
        [Description("Last line to return, 1-based inclusive (preprocess only, default: startLine + 499, hard cap: 5000 lines per call)")] int? endLine = null)
    {
        return entity.ToLowerInvariant() switch
        {
            "list"              => EvaluationTool.binlog_list_evaluations(sessions, path, nameFilter, maxResults, skip),
            "properties_global" => EvaluationTool.binlog_get_evaluation_global_properties(sessions, path, RequireInt(evaluationIndex, "evaluationIndex", "properties_global")),
            "properties"        => EvaluationTool.binlog_get_evaluation_properties_by_name(sessions, path, RequireInt(evaluationIndex, "evaluationIndex", "properties"), names, nameFilter),
            "find_property"     => EvaluationTool.binlog_find_property(sessions, path, RequireString(nameFilter, "nameFilter", "find_property"), pathFilter, maxResults),
            "items"             => EvaluationTool.binlog_get_evaluation_items_by_name(sessions, path, RequireInt(evaluationIndex, "evaluationIndex", "items"), names, maxItemsPerType),
            "imports"           => ImportTool.binlog_get_imports(sessions, path, RequireInt(evaluationIndex, "evaluationIndex", "imports"), pathFilter, includeNoImports, maxResults),
            "find_import"       => ImportTool.binlog_find_import(sessions, path, RequirePath(pathFilter, "pathFilter", "find_import"), maxResults, skip),
            "build_properties"  => PropertiesTool.binlog_list_properties(sessions, path, nameFilter, maxResults, skip),
            "reassignments"     => PropertyReassignmentTool.binlog_get_property_reassignments(sessions, path, RequireInt(evaluationIndex, "evaluationIndex", "reassignments"), nameFilter, maxResults),
            "preprocess"        => EvaluationTool.binlog_preprocess_evaluation(sessions, path, RequireInt(evaluationIndex, "evaluationIndex", "preprocess"), filePath, startLine, endLine),
            _ => $"{{\"error\": \"Unknown entity '{entity}'. Valid: list, properties_global, properties, find_property, items, imports, find_import, build_properties, reassignments, preprocess\"}}"
        };
    }

    private static int RequireInt(int? value, string paramName, string entity) =>
        value ?? throw new ArgumentException($"'{paramName}' is required for entity '{entity}'");

    private static string RequirePath(string? value, string paramName, string entity) =>
        value ?? throw new ArgumentException($"'{paramName}' is required for entity '{entity}'");

    private static string RequireString(string? value, string paramName, string entity) =>
        value ?? throw new ArgumentException($"'{paramName}' is required for entity '{entity}'");
}
