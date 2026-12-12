using System.Collections;
using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Framework;
using Microsoft.Build.Logging;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

public static class PropertiesTool
{
    [McpServerTool, Description("Lists all MSBuild properties found in the binlog from project evaluations and project start events. Optionally filtered by property name. Results are paginated.")]
    public static string binlog_list_properties(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional property name filter (case-insensitive substring match)")] string? nameFilter = null,
        [Description("Maximum number of results to return (default: 300)")] int maxResults = 300,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            return JsonHelper.Serialize(new ErrorResult($"File not found: {fullPath}"));
        }

        var propertyValues = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        using (var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
        {
            var records = BinaryLog.ReadRecords(stream);
            foreach (var record in records)
            {
                var args = record.Args;
                if (args is ProjectEvaluationFinishedEventArgs evaluationFinished)
                {
                    VisitProperties(evaluationFinished.Properties, propertyValues);
                }
                else if (args is ProjectStartedEventArgs projectStarted)
                {
                    VisitProperties(projectStarted.Properties, propertyValues);
                }
            }
        }

        IEnumerable<KeyValuePair<string, HashSet<string>>> filtered = propertyValues;
        if (!string.IsNullOrEmpty(nameFilter))
        {
            filtered = propertyValues.Where(kvp => kvp.Key.Contains(nameFilter, StringComparison.OrdinalIgnoreCase));
        }

        var all = filtered
            .OrderBy(kvp => kvp.Key)
            .Select(kvp => new PropertyEntry(
                Name: kvp.Key,
                Values: kvp.Value.OrderBy(s => s).ToArray()
            ))
            .ToArray();

        var totalCount = all.Length;
        var result = all.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new PropertyListResult(
            TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, Properties: result));
    }

    private static void VisitProperties(IEnumerable? properties, Dictionary<string, HashSet<string>> propertyValues)
    {
        if (properties == null) return;

        foreach (var kvp in properties)
        {
            string? key = null, value = null;
            if (kvp is KeyValuePair<string, string> kv)
            {
                key = kv.Key;
                value = kv.Value;
            }
            else if (kvp is DictionaryEntry entry)
            {
                key = Convert.ToString(entry.Key);
                value = Convert.ToString(entry.Value);
            }

            if (key != null)
            {
                if (!propertyValues.TryGetValue(key, out var bucket))
                {
                    bucket = new HashSet<string>();
                    propertyValues[key] = bucket;
                }
                bucket.Add(value ?? "");
            }
        }
    }
}
