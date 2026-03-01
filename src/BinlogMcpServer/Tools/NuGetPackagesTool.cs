using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class NuGetPackagesTool
{
    [McpServerTool, Description("Lists all NuGet packages referenced in the build, extracted from the binlog's embedded project.assets.json files.")]
    public static string binlog_list_nuget_packages(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);
        var nuget = new NuGetSearch(build);
        var report = nuget.ListAllPackages();

        if (report?.Packages == null)
        {
            return JsonHelper.Serialize(new NuGetPackagesResult(Count: 0, Packages: Array.Empty<string>()));
        }

        var packages = report.Packages.Select(p => p.ToString()).ToArray();
        return JsonHelper.Serialize(new NuGetPackagesResult(Count: packages.Length, Packages: packages));
    }
}
