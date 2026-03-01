using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class CompilerInvocationsTool
{
    [McpServerTool, Description("Lists all C#/VB/F# compiler invocations from the build, including the project file, language, and full command-line arguments.")]
    public static string binlog_compiler_invocations(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);
        var invocations = CompilerInvocationsReader.ReadInvocations(build);

        var result = invocations.Select(i => new CompilerInvocationInfo(
            Language: i.Language,
            ProjectFilePath: i.ProjectFilePath,
            CommandLineArguments: i.CommandLineArguments
        )).ToArray();

        return JsonHelper.Serialize(new CompilerInvocationsResult(Count: result.Length, Invocations: result));
    }
}
