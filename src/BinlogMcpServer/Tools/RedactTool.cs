using System.ComponentModel;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using StructuredLogger.Utils;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class RedactTool
{
    [McpServerTool, Description("Redacts secrets and sensitive data from a binlog file. Produces a new redacted binlog. Supports auto-detection of common secret patterns and username redaction.")]
    public static string binlog_redact(
        BinlogSessionManager sessions,
        [Description("Path to the input .binlog file")] string inputPath,
        [Description("Path for the output redacted .binlog file. If not specified, creates a .redacted.binlog alongside the input.")] string? outputPath = null,
        [Description("Comma-separated list of additional secret tokens to redact")] string? tokens = null)
    {
        var fullInputPath = Path.GetFullPath(inputPath);
        if (!File.Exists(fullInputPath))
        {
            return JsonHelper.Serialize(new { error = $"File not found: {fullInputPath}" });
        }

        outputPath ??= Path.ChangeExtension(fullInputPath, ".redacted.binlog");
        outputPath = Path.GetFullPath(outputPath);

        var tokenList = string.IsNullOrEmpty(tokens)
            ? Array.Empty<string>()
            : tokens.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var options = new BinlogRedactorOptions(fullInputPath)
        {
            OutputFileName = outputPath,
            TokensToRedact = tokenList,
            IdentifyReplacemenets = true,
            AutodetectCommonPatterns = true,
            AutodetectUsername = true,
            ProcessEmbeddedFiles = true,
        };

        var inputSize = new FileInfo(fullInputPath).Length;

        BinlogRedactor.RedactSecrets(options, progress: null);

        var outputSize = new FileInfo(outputPath).Length;

        return JsonHelper.Serialize(new
        {
            inputPath = fullInputPath,
            outputPath,
            inputSizeKB = inputSize / 1024,
            outputSizeKB = outputSize / 1024,
            tokensRedacted = tokenList.Length,
        });
    }
}
