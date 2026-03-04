using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class PropertyReassignmentTool
{
    [McpServerTool, Description("Gets property reassignment history for a specific project evaluation. Shows how a property's value changed during evaluation. If propertyName is null, returns a summary of all reassigned properties. Use binlog_list_evaluations to find the evaluationIndex first.")]
    public static string binlog_get_property_reassignments(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree Index of the ProjectEvaluation node (obtained from binlog_list_evaluations)")] int evaluationIndex,
        [Description("Specific property name to look up (case-insensitive). If null, lists all properties with reassignments.")] string? propertyName = null,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(evaluationIndex);

        if (node is not ProjectEvaluation eval)
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {evaluationIndex} is not a ProjectEvaluation (found: {node?.TypeName ?? "null"})"));
        }

        var entries = new List<PropertyReassignmentEntry>();
        var summaries = new List<PropertyReassignmentSummary>();

        // Collect from PropertyReassignmentFolder
        var reassignmentFolder = eval.PropertyReassignmentFolder;
        if (reassignmentFolder != null && reassignmentFolder.HasChildren)
        {
            foreach (var child in reassignmentFolder.Children)
            {
                if (child is Folder propertyFolder)
                {
                    var folderName = propertyFolder.Name;

                    if (propertyName != null)
                    {
                        if (!string.Equals(folderName, propertyName, StringComparison.OrdinalIgnoreCase))
                            continue;
                    }

                    if (propertyFolder.HasChildren)
                    {
                        int reassignmentCount = 0;
                        foreach (var msg in propertyFolder.Children)
                        {
                            if (propertyName != null)
                            {
                                // Return detailed entries
                                if (msg is PropertyReassignmentMessage reassignment)
                                {
                                    entries.Add(new PropertyReassignmentEntry(
                                        PropertyName: folderName,
                                        PreviousValue: reassignment.PreviousValue,
                                        NewValue: reassignment.NewValue,
                                        FilePath: reassignment.FilePath,
                                        Line: reassignment.Line,
                                        Text: reassignment.Text));
                                    reassignmentCount++;
                                }
                                else if (msg is TextNode textNode)
                                {
                                    entries.Add(new PropertyReassignmentEntry(
                                        PropertyName: folderName,
                                        PreviousValue: null,
                                        NewValue: null,
                                        FilePath: null,
                                        Line: null,
                                        Text: textNode.Text));
                                    reassignmentCount++;
                                }
                            }
                            else
                            {
                                reassignmentCount++;
                            }
                        }

                        if (propertyName == null)
                        {
                            summaries.Add(new PropertyReassignmentSummary(
                                PropertyName: folderName,
                                ReassignmentCount: reassignmentCount));
                        }
                    }
                }
            }
        }

        if (propertyName != null)
        {
            var totalCount = entries.Count;
            var result = entries.Take(maxResults).ToArray();

            return JsonHelper.Serialize(new PropertyReassignmentResult(
                EvaluationIndex: evaluationIndex,
                ProjectFile: eval.ProjectFile,
                PropertyName: propertyName,
                TotalCount: totalCount,
                Count: result.Length,
                Truncated: result.Length < totalCount,
                Entries: result,
                Summaries: null));
        }
        else
        {
            var totalCount = summaries.Count;
            var result = summaries.Take(maxResults).ToArray();

            return JsonHelper.Serialize(new PropertyReassignmentResult(
                EvaluationIndex: evaluationIndex,
                ProjectFile: eval.ProjectFile,
                PropertyName: null,
                TotalCount: totalCount,
                Count: result.Length,
                Truncated: result.Length < totalCount,
                Entries: null,
                Summaries: result));
        }
    }

    [McpServerTool, Description("Traces a property across all project evaluations. Shows the final value and any reassignment history for the given property in every evaluation that defines it.")]
    public static string binlog_trace_property(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The property name to trace (case-insensitive)")] string propertyName,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var data = sessions.GetData(path);
        var build = data.Build;
        var traceEntries = new List<PropertyTraceEntry>();

        foreach (var kvp in data.EvaluationsByPath)
        {
            foreach (var eval in kvp.Value)
            {
                string? finalValue = null;
                var reassignments = new List<PropertyReassignmentEntry>();

                // Get final value from properties
                var propertiesFolder = eval.FindChild<Folder>("Properties");
                if (propertiesFolder != null && propertiesFolder.HasChildren)
                {
                    var prop = propertiesFolder.Children
                        .OfType<Property>()
                        .FirstOrDefault(p => string.Equals(p.Name, propertyName, StringComparison.OrdinalIgnoreCase));
                    if (prop != null)
                    {
                        finalValue = prop.Value;
                    }
                }

                // Collect reassignments
                var reassignmentFolder = eval.PropertyReassignmentFolder;
                if (reassignmentFolder != null && reassignmentFolder.HasChildren)
                {
                    foreach (var child in reassignmentFolder.Children)
                    {
                        if (child is Folder propertyFolder &&
                            string.Equals(propertyFolder.Name, propertyName, StringComparison.OrdinalIgnoreCase) &&
                            propertyFolder.HasChildren)
                        {
                            foreach (var msg in propertyFolder.Children)
                            {
                                if (msg is PropertyReassignmentMessage reassignment)
                                {
                                    reassignments.Add(new PropertyReassignmentEntry(
                                        PropertyName: propertyFolder.Name,
                                        PreviousValue: reassignment.PreviousValue,
                                        NewValue: reassignment.NewValue,
                                        FilePath: reassignment.FilePath,
                                        Line: reassignment.Line,
                                        Text: reassignment.Text));
                                }
                                else if (msg is TextNode textNode)
                                {
                                    reassignments.Add(new PropertyReassignmentEntry(
                                        PropertyName: propertyFolder.Name,
                                        PreviousValue: null,
                                        NewValue: null,
                                        FilePath: null,
                                        Line: null,
                                        Text: textNode.Text));
                                }
                            }
                        }
                    }
                }

                if (finalValue != null || reassignments.Count > 0)
                {
                    traceEntries.Add(new PropertyTraceEntry(
                        EvaluationIndex: eval.Index,
                        ProjectFile: eval.ProjectFile,
                        FinalValue: finalValue,
                        ReassignmentCount: reassignments.Count,
                        Reassignments: reassignments.Count > 0 ? reassignments.ToArray() : null));
                }
            }
        }

        var totalCount = traceEntries.Count;
        var result = traceEntries.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new PropertyTraceResult(
            PropertyName: propertyName,
            TotalCount: totalCount,
            Count: result.Length,
            Truncated: skip + result.Length < totalCount,
            Entries: result));
    }
}
