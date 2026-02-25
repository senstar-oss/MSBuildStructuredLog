using System.ComponentModel;
using System.Linq;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ProjectsTool
{
    [McpServerTool, Description("Lists all projects in the build with their name, file path, success status, duration, entry targets, and tree index for further navigation.")]
    public static string binlog_get_projects(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);
        var projects = build.FindChildrenRecursive<Project>();

        var result = projects.Select(p => new
        {
            name = p.Name,
            projectFile = p.ProjectFile,
            duration = p.DurationText,
            startTime = p.StartTime.ToString("O"),
            endTime = p.EndTime.ToString("O"),
            nodeId = p.NodeId,
            index = p.Index,
            targetCount = p.Children.OfType<Target>().Count(),
        }).ToArray();

        return JsonHelper.Serialize(new { count = result.Length, projects = result });
    }
}
