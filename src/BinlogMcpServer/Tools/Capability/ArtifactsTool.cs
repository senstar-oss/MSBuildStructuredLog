using System.ComponentModel;
using BinlogMcpServer.Tools;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools.Capability;

[McpServerToolType]
public static class ArtifactsTool
{
    [McpServerTool, Description("""
        Queries build artifacts and outputs embedded in the binlog.

        Entity values and their parameters:

          compiler_invocations — All C#/VB/F# compiler invocations including project path, language, and full command-line arguments.
                                 Optional: projectFilter (project path substring), language ('C#'|'VB'|'F#'), maxResults, skip.

          nuget                — All NuGet packages referenced in the build (from embedded project.assets.json files).
                                 Optional: nameFilter (package name substring), maxResults, skip.

          tools                — External tools and executables invoked during the build (compilers, code generators, etc.).
                                 Also includes MSBuild version and git commit if available.

          source_files         — Lists all source files embedded in the binlog archive (project files, .targets, .props, etc.).
                                 Optional: nameFilter (filename substring), maxResults, skip.

          source_file          — Retrieves the full content of one embedded source file.
                                 Required: filePath (exact path or suffix; use source_files to discover paths).

          double_writes        — Detects destination files written by more than one source during the build, which can indicate ordering bugs.
                                 Optional: pathFilter (destination path substring), maxResults, skip.
        """)]
    public static string binlog_artifacts(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Entity to query: 'compiler_invocations' | 'nuget' | 'tools' | 'source_files' | 'source_file' | 'double_writes'")] string entity,
        [Description("Project path substring filter (compiler_invocations)")] string? projectFilter = null,
        [Description("Language filter for compiler invocations: 'C#' | 'VB' | 'F#'")] string? language = null,
        [Description("Name/path substring filter (nuget, source_files)")] string? nameFilter = null,
        [Description("Path of the embedded source file to retrieve (source_file)")] string? filePath = null,
        [Description("Destination path substring filter (double_writes)")] string? pathFilter = null,
        [Description("Maximum number of results to return")] int maxResults = 200,
        [Description("Number of results to skip for pagination")] int skip = 0)
    {
        return entity.ToLowerInvariant() switch
        {
            "compiler_invocations" => CompilerInvocationsTool.binlog_compiler_invocations(sessions, path, projectFilter, language, maxResults, skip),
            "nuget"        => NuGetPackagesTool.binlog_list_nuget_packages(sessions, path, nameFilter, maxResults, skip),
            "tools"        => ListToolsTool.binlog_list_tools(sessions, path),
            "source_files" => SourceFileTool.binlog_list_source_files(sessions, path, nameFilter, maxResults, skip),
            "source_file"  => SourceFileTool.binlog_get_source_file(sessions, path, RequireString(filePath, "filePath", "source_file")),
            "double_writes" => DoubleWritesTool.binlog_double_writes(sessions, path, pathFilter, maxResults, skip),
            _ => $"{{\"error\": \"Unknown entity '{entity}'. Valid: compiler_invocations, nuget, tools, source_files, source_file, double_writes\"}}"
        };
    }

    private static string RequireString(string? value, string paramName, string entity) =>
        value ?? throw new ArgumentException($"'{paramName}' is required for entity '{entity}'");
}
