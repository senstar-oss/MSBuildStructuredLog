using BinlogMcpServer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol;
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

    builder.Services
        .AddMcpServer()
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
