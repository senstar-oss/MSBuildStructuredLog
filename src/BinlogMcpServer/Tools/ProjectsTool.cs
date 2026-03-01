using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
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

        var result = projects.Select(p => new ProjectInfo(
            Name: p.Name,
            ProjectFile: p.ProjectFile,
            Duration: p.DurationText,
            StartTime: p.StartTime.ToString("O"),
            EndTime: p.EndTime.ToString("O"),
            NodeId: p.NodeId,
            Index: p.Index,
            TargetCount: p.Children.OfType<Target>().Count()
        )).ToArray();

        return JsonHelper.Serialize(new ProjectListResult(Count: result.Length, Projects: result));
    }
}
