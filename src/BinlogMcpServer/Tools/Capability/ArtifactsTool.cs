using System.ComponentModel;
using BinlogMcpServer.Tools;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools.Capability;

[McpServerToolType]
public static class ArtifactsTool
{
    [McpServerTool(ReadOnly = true, Idempotent = true), Description("""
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

          file_copies          — All file copy operations (source → destination) tracked during the build.
                                 Optional: pathFilter (string matched against source OR destination path), maxResults, skip.

          assembly_references  — Resolved assembly references from all ResolveAssemblyReference (RAR) tasks.
                                 Includes total RAR duration, used/unused search path locations, and per-reference data.
                                 Optional: projectFilter (project path substring), maxResults, skip.

          cpp_analysis         — For C++ builds, returns per-task CL/Link/Lib timing summary. Requires /Bt+ and /TIME flags for per-file detail.
                                 Optional: projectFilter (project path substring).
        """)]
    public static string binlog_artifacts(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Entity to query: 'compiler_invocations' | 'nuget' | 'tools' | 'source_files' | 'source_file' | 'double_writes' | 'file_copies' | 'assembly_references' | 'cpp_analysis'")] string entity,
        [Description("Project path substring filter (compiler_invocations, assembly_references)")] string? projectFilter = null,
        [Description("Language filter for compiler invocations: 'C#' | 'VB' | 'F#'")] string? language = null,
        [Description("Name/path substring filter (nuget, source_files)")] string? nameFilter = null,
        [Description("Path of the embedded source file to retrieve (source_file)")] string? filePath = null,
        [Description("Destination path substring filter (double_writes, file_copies)")] string? pathFilter = null,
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
            "double_writes"         => DoubleWritesTool.binlog_double_writes(sessions, path, pathFilter, maxResults, skip),
            "file_copies"           => FileCopyTool.binlog_file_copies(sessions, path, pathFilter, maxResults, skip),
            "assembly_references"   => AssemblyReferencesTool.binlog_assembly_references(sessions, path, projectFilter, maxResults, skip),
            "cpp_analysis"          => CppAnalysisTool.binlog_cpp_analysis(sessions, path, projectFilter),
            _ => $"{{\"error\": \"Unknown entity '{entity}'. Valid: compiler_invocations, nuget, tools, source_files, source_file, double_writes, file_copies, assembly_references, cpp_analysis\"}}"
        };
    }

    private static string RequireString(string? value, string paramName, string entity) =>
        value ?? throw new ArgumentException($"'{paramName}' is required for entity '{entity}'");
}
