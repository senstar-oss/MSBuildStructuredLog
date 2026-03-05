using System;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;

namespace BinlogMcpServer.Tools;

public static class MessagesTool
{
    public static string binlog_get_messages(
        BinlogSessionManager sessions,
        string path,
        string importance = "normal",
        string? textFilter = null,
        string? projectFilter = null,
        string? targetFilter = null,
        int maxResults = 200,
        int skip = 0)
    {
        var build = sessions.OpenBuild(path);

        // FindChildrenRecursive<Message> returns only Message nodes (Error/Warning are separate types)
        IEnumerable<Message> filtered = build.FindChildrenRecursive<Message>();

        // Importance filter
        filtered = importance.ToLowerInvariant() switch
        {
            "low"  => filtered.Where(m => m.IsLowRelevance),
            "high" => filtered.Where(m => !m.IsLowRelevance),
            _      => filtered  // "normal" / "all" — return everything
        };

        if (!string.IsNullOrEmpty(textFilter))
            filtered = filtered.Where(m => m.Text != null &&
                m.Text.Contains(textFilter, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrEmpty(projectFilter))
            filtered = filtered.Where(m =>
            {
                var proj = m.GetNearestParent<Project>();
                return proj?.ProjectFile?.Contains(projectFilter, StringComparison.OrdinalIgnoreCase) == true;
            });

        if (!string.IsNullOrEmpty(targetFilter))
            filtered = filtered.Where(m =>
            {
                var target = m.GetNearestParent<Target>();
                return target?.Name?.Contains(targetFilter, StringComparison.OrdinalIgnoreCase) == true;
            });

        var all = filtered.ToArray();
        var totalCount = all.Length;

        var items = all
            .Skip(skip)
            .Take(maxResults)
            .Select(m =>
            {
                var proj = m.GetNearestParent<Project>();
                var target = m.GetNearestParent<Target>();
                var filePath = m is MessageWithLocation mwl ? mwl.FilePath : m.SourceFilePath;
                var lineNumber = m is MessageWithLocation mwl2 ? (int?)mwl2.Line : m.LineNumber;                var ts = m.Timestamp != DateTime.MinValue ? m.Timestamp.ToString("HH:mm:ss.fff") : null;

                return new MessageEntry(
                    Text: m.Text ?? "",
                    Importance: m.IsLowRelevance ? "low" : "high",
                    ProjectFile: proj?.ProjectFile,
                    TargetName: target?.Name,
                    FilePath: filePath,
                    LineNumber: lineNumber,
                    Timestamp: ts);
            })
            .ToArray();

        return JsonHelper.Serialize(new MessageListResult(
            TotalCount: totalCount,
            Count: items.Length,
            Truncated: skip + items.Length < totalCount,
            Messages: items));
    }
}
