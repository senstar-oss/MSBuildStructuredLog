using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class CompilerInvocationsTool
{
    [McpServerTool, Description("Lists all C#/VB/F# compiler invocations from the build, including the project file, language, and full command-line arguments. Results are paginated.")]
    public static string binlog_compiler_invocations(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional project path filter (case-insensitive substring match)")] string? projectFilter = null,
        [Description("Optional language filter: 'C#', 'VB', or 'F#'")] string? language = null,
        [Description("Maximum number of results to return (default: 100)")] int maxResults = 100,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var invocations = CompilerInvocationsReader.ReadInvocations(build);

        IEnumerable<CompilerInvocation> filtered = invocations;
        if (!string.IsNullOrEmpty(projectFilter))
            filtered = filtered.Where(i => i.ProjectFilePath != null && i.ProjectFilePath.Contains(projectFilter, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(language))
            filtered = filtered.Where(i => string.Equals(i.Language, language, StringComparison.OrdinalIgnoreCase));

        var all = filtered.ToArray();
        var totalCount = all.Length;

        var result = all
            .Skip(skip)
            .Take(maxResults)
            .Select(i => new CompilerInvocationInfo(
                Language: i.Language,
                ProjectFilePath: i.ProjectFilePath,
                CommandLineArguments: i.CommandLineArguments
            )).ToArray();

        return JsonHelper.Serialize(new CompilerInvocationsResult(
            TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, Invocations: result));
    }
}
