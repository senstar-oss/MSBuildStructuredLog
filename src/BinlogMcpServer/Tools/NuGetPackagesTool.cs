using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class NuGetPackagesTool
{
    [McpServerTool, Description("Lists all NuGet packages referenced in the build, extracted from the binlog's embedded project.assets.json files. Results are paginated.")]
    public static string binlog_list_nuget_packages(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional package name filter (case-insensitive substring match)")] string? nameFilter = null,
        [Description("Maximum number of results to return (default: 500)")] int maxResults = 500,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var nuget = new NuGetSearch(build);
        var report = nuget.ListAllPackages();

        if (report?.Packages == null)
        {
            return JsonHelper.Serialize(new NuGetPackagesResult(TotalCount: 0, Count: 0, Truncated: false, Packages: Array.Empty<string>()));
        }

        IEnumerable<string> packages = report.Packages.Select(p => p.ToString());
        if (!string.IsNullOrEmpty(nameFilter))
            packages = packages.Where(p => p.Contains(nameFilter, StringComparison.OrdinalIgnoreCase));

        var all = packages.ToArray();
        var totalCount = all.Length;
        var result = all.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new NuGetPackagesResult(
            TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, Packages: result));
    }
}
