using System.ComponentModel;
using System.Reflection;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using BinlogStatsModel = BinlogMcpServer.Models.BinlogStats;

namespace BinlogMcpServer.Tools;

public static class StatsTool
{
    [McpServerTool, Description("Returns binlog file statistics including file size, record count, record type breakdown, string count, blob count, and size information.")]
    public static string binlog_get_stats(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            return JsonHelper.Serialize(new ErrorResult($"File not found: {fullPath}"));
        }

        var stats = Microsoft.Build.Logging.StructuredLogger.BinlogStats.Calculate(fullPath);

        var serverVersion = typeof(StatsTool).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
            ?? typeof(StatsTool).Assembly.GetName().Version?.ToString();

        return JsonHelper.Serialize(new BinlogStatsModel(
            ServerVersion: serverVersion,
            FileSize: stats.FileSize,
            FileSizeKB: stats.FileSize / 1024,
            UncompressedStreamSize: stats.UncompressedStreamSize,
            RecordCount: stats.RecordCount,
            StringCount: stats.StringCount,
            StringTotalSize: stats.StringTotalSize,
            StringLargest: stats.StringLargest,
            BlobCount: stats.BlobCount,
            BlobTotalSize: stats.BlobTotalSize,
            BlobLargest: stats.BlobLargest,
            NameValueListCount: stats.NameValueListCount,
            NameValueListTotalSize: stats.NameValueListTotalSize
        ));
    }
}
