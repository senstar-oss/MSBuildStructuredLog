using System.Text.Json;
using BinlogMcpServer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Serilog;

// Configure Serilog — stderr for console (stdout is reserved for MCP stdio transport)
var logPath = Path.Combine(Path.GetTempPath(), "BinlogMcpServer", "log-.txt");

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .WriteTo.Console(standardErrorFromLevel: Serilog.Events.LogEventLevel.Verbose)
    .WriteTo.Debug()
    .WriteTo.File(
        logPath,
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7,
        fileSizeLimitBytes: 10 * 1024 * 1024)
    .CreateLogger();

var version = typeof(BinlogSessionManager).Assembly
    .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
    .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
    .FirstOrDefault()?.InformationalVersion
    ?? typeof(BinlogSessionManager).Assembly.GetName().Version?.ToString()
    ?? "unknown";

Log.Information("BinlogMcpServer starting — version {Version}", version);

try
{
    var builder = Host.CreateApplicationBuilder(args);

    builder.Services.AddSerilog();
    builder.Services.AddSingleton<BinlogSessionManager>();

    const string serverInstructions = """
        MSBuild .binlog analyzer exposing 8 capability tools:
        - binlog_session: open, close, list, or redact .binlog files (start with action="open" for a build summary).
        - binlog_diagnostics: query errors, warnings, or messages (severity="errors"|"warnings"|"all"|"messages").
        - binlog_structure: navigate projects, targets, tasks, tree nodes, project_references, target_graph, target_info, task_info, tasks_in_target, target_frameworks.
        - binlog_evaluation: inspect evaluations, properties, items, imports, find_import, find_property, build_properties, reassignments, and preprocess (effective msbuild /pp XML with line windowing).
        - binlog_performance: profile projects, targets, tasks, analyzers, task_analyzers, timeline, critical_path, project_build_time, project_target_times, target_executions.
        - binlog_artifacts: inspect compiler_invocations, nuget, tools, source_files, source_file (line-windowed), search_files (ripgrep-style text/regex search), double_writes, file_copies, assembly_references, cpp_analysis.
        - binlog_metadata: inspect binlog stats and build environment variables.
        - binlog_search: query the build tree with Structured Log Viewer DSL ($error, $task, $target, $project, under(), notunder(), project(), $time, $copy, $nuget, $projectreference). Returns nodeIndex for jumping to binlog_structure; supports countOnly=true for exact uncapped totals.

        Recommended flow: call binlog_session (action="open") first, then drill in with binlog_diagnostics, binlog_performance, binlog_evaluation, binlog_artifacts, binlog_structure, or binlog_search. Close large binlogs with binlog_session (action="close") when finished.
        """;

    builder.Services
        .AddMcpServer(options =>
        {
            options.ServerInstructions = serverInstructions;

            options.Filters.Request.CallToolFilters.Add(next => async (context, ct) =>
            {
                if (context.MatchedPrimitive is McpServerTool tool &&
                    context.Params?.Arguments is { Count: > 0 } arguments &&
                    tool.ProtocolTool.InputSchema.TryGetProperty("properties", out var props) &&
                    props.ValueKind == JsonValueKind.Object)
                {
                    var valid = props.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
                    var unknown = arguments.Keys.Where(k => !valid.Contains(k)).ToList();
                    if (unknown.Count > 0)
                    {
                        throw new McpException(
                            $"Unknown argument(s) for tool '{tool.ProtocolTool.Name}': " +
                            $"{string.Join(", ", unknown)}. Valid arguments: {string.Join(", ", valid.OrderBy(s => s))}.");
                    }
                }

                try
                {
                    return await next(context, ct);
                }
                catch (Exception ex) when (ex is not McpException and not OperationCanceledException)
                {
                    throw new McpException(ex.Message, ex);
                }
            });
        })
        .WithStdioServerTransport()
        .WithToolsFromAssembly()
        .WithPromptsFromAssembly();

    var app = builder.Build();
    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "BinlogMcpServer terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();
}
