using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class SourceFileTool
{
    [McpServerTool, Description("Retrieves the content of a source file embedded in the binlog archive. Use binlog_list_source_files to discover available files first.")]
    public static string binlog_get_source_file(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The path of the embedded source file to retrieve")] string filePath)
    {
        var build = sessions.OpenBuild(path);
        var sourceFiles = build.SourceFiles;

        if (sourceFiles == null || sourceFiles.Count == 0)
        {
            return JsonHelper.Serialize(new ErrorResult("No embedded source files in this binlog."));
        }

        // Try exact match first, then substring match
        var file = sourceFiles.FirstOrDefault(f =>
            string.Equals(f.FullPath, filePath, StringComparison.OrdinalIgnoreCase));

        if (file == null)
        {
            file = sourceFiles.FirstOrDefault(f =>
                f.FullPath != null && f.FullPath.EndsWith(filePath, StringComparison.OrdinalIgnoreCase));
        }

        if (file == null)
        {
            file = sourceFiles.FirstOrDefault(f =>
                f.FullPath != null && f.FullPath.Contains(filePath, StringComparison.OrdinalIgnoreCase));
        }

        if (file == null)
        {
            return JsonHelper.Serialize(new ErrorResult($"File not found: {filePath}"));
        }

        return JsonHelper.Serialize(new SourceFileContent(
            FilePath: file.FullPath,
            Content: file.Text
        ));
    }

    [McpServerTool, Description("Lists all source files embedded in the binlog archive (project files, targets, props, etc.).")]
    public static string binlog_list_source_files(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional filename filter (case-insensitive substring match)")] string? filter = null)
    {
        var build = sessions.OpenBuild(path);
        var sourceFiles = build.SourceFiles;

        if (sourceFiles == null || sourceFiles.Count == 0)
        {
            return JsonHelper.Serialize(new SourceFileListResult(Count: 0, Files: Array.Empty<string?>()));
        }

        IEnumerable<ArchiveFile> files = sourceFiles;
        if (!string.IsNullOrEmpty(filter))
        {
            files = sourceFiles.Where(f => f.FullPath != null && f.FullPath.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        var result = files.Select(f => f.FullPath).Where(p => p != null).ToArray();
        return JsonHelper.Serialize(new SourceFileListResult(Count: result.Length, Files: result));
    }
}
