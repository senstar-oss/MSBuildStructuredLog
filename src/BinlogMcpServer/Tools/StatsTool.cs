using System.ComponentModel;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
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
            return JsonHelper.Serialize(new { error = $"File not found: {fullPath}" });
        }

        var stats = BinlogStats.Calculate(fullPath);

        return JsonHelper.Serialize(new
        {
            fileSize = stats.FileSize,
            fileSizeKB = stats.FileSize / 1024,
            uncompressedStreamSize = stats.UncompressedStreamSize,
            recordCount = stats.RecordCount,
            stringCount = stats.StringCount,
            stringTotalSize = stats.StringTotalSize,
            stringLargest = stats.StringLargest,
            blobCount = stats.BlobCount,
            blobTotalSize = stats.BlobTotalSize,
            blobLargest = stats.BlobLargest,
            nameValueListCount = stats.NameValueListCount,
            nameValueListTotalSize = stats.NameValueListTotalSize,
        });
    }
}
