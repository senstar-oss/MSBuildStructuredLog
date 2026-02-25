using System.ComponentModel;
using System.Linq;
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

        var result = invocations.Select(i => new
        {
            language = i.Language,
            projectFilePath = i.ProjectFilePath,
            commandLineArguments = i.CommandLineArguments,
        }).ToArray();

        return JsonHelper.Serialize(new { count = result.Length, invocations = result });
    }
}
