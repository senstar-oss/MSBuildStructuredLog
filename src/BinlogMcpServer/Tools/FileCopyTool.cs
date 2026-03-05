using System;
using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

public static class FileCopyTool
{
    [McpServerTool, Description("Lists all file copy operations in the build. Filter by source or destination path substring. Results are paginated.")]
    public static string binlog_file_copies(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional path filter — case-insensitive substring match against source OR destination path")] string? pathFilter = null,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var fileCopyMap = build.FileCopyMap;

        if (fileCopyMap == null)
        {
            return JsonHelper.Serialize(new FileCopyResult(0, 0, false, []));
        }

        // Enumerate all copy operations by iterating incoming edges
        // (each operation appears once as an incoming edge on its destination file)
        var allCopies = fileCopyMap.GetAllFiles()
            .SelectMany(fileData => fileData.Incoming.Select(info => new FileCopyEntry(
                Source: info.FileCopyOperation.Source ?? string.Empty,
                Destination: fileData.FilePath ?? string.Empty,
                Copied: info.FileCopyOperation.Copied,
                Project: info.Project?.ProjectFile,
                Target: info.Target?.Name,
                Task: info.Task?.Name)))
            .OrderBy(c => c.Destination)
            .ThenBy(c => c.Source);

        if (!string.IsNullOrEmpty(pathFilter))
        {
            allCopies = allCopies.Where(c =>
                c.Source.Contains(pathFilter, StringComparison.OrdinalIgnoreCase) ||
                c.Destination.Contains(pathFilter, StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.Destination)
                .ThenBy(c => c.Source);
        }

        var all = allCopies.ToArray();
        var result = all.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new FileCopyResult(
            TotalCount: all.Length,
            Count: result.Length,
            Truncated: skip + result.Length < all.Length,
            Copies: result));
    }
}
