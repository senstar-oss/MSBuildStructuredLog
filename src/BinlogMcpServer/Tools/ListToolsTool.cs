using System.ComponentModel;
using System.Linq;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ListToolsTool
{
    [McpServerTool, Description("Lists external tools and executables invoked during the build (e.g., compilers, code generators). Includes MSBuild version and git commit if available.")]
    public static string binlog_list_tools(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);

        var info = new Dictionary<string, object?>();
        info["msbuildVersion"] = build.MSBuildVersion;

        // Try to find git commit
        var environment = build.FindChild<Folder>("Environment");
        if (environment != null)
        {
            var commitProp = environment.FindChild<Property>(static p => p.Name == "SOURCECOMMITID");
            if (commitProp != null)
            {
                info["gitCommit"] = commitProp.Value;
            }
        }

        // Collect tools from tasks
        var tools = new HashSet<string>();
        var tasks = build.FindChildrenRecursive<Task>();
        foreach (var task in tasks)
        {
            var toolInfo = GetToolInfo(task);
            if (toolInfo != null)
            {
                tools.Add(toolInfo);
            }
        }

        info["count"] = tools.Count;
        info["tools"] = tools.OrderBy(t => t).ToArray();

        return JsonHelper.Serialize(info);
    }

    private static readonly HashSet<string> IgnoreTasks = new(StringComparer.OrdinalIgnoreCase)
    {
        "GetRestoreProjectStyleTask", "GetRestoreSettingsTask", "GetRestoreDotnetCliToolsTask",
        "GetProjectTargetFrameworksTask", "GetRestoreProjectReferencesTask", "GetRestorePackageReferencesTask",
        "GetRestorePackageDownloadsTask", "GetRestoreFrameworkReferencesTask", "RestoreTask",
        "GetReferenceNearestTargetFrameworkTask", "ResolvePackageFileConflicts", "Touch", "UnpackLibraryResources"
    };

    private static string? GetToolInfo(Task task)
    {
        if (IgnoreTasks.Contains(task.Name)) return null;

        if (task.Name == "Exec")
        {
            var args = task.FindChild<Property>(static p => p.Name == "CommandLineArguments");
            string? arguments = null;
            if (args == null)
            {
                var parameters = task.FindChild<Folder>("Parameters");
                if (parameters != null)
                {
                    var command = parameters.FindChild<Property>(static p => p.Name == "Command");
                    if (command != null)
                    {
                        arguments = command.Value;
                    }
                }
            }
            else
            {
                arguments = args.Value;
            }

            if (arguments != null)
            {
                arguments = arguments.TrimStart('\'', '"');
                int space = arguments.IndexOf(' ');
                if (space > 0)
                {
                    arguments = arguments.Substring(0, space);
                }
                arguments = arguments.TrimEnd('\'', '"');
                if (arguments == "chmod") return null;
                return arguments;
            }
            return null;
        }

        var assembly = task.FindChild<Property>(static p => p.Name == "Assembly");
        if (assembly == null) return null;

        string result = assembly.Value;
        if (string.IsNullOrEmpty(result)) return null;
        if (result.StartsWith("Microsoft.Build.Tasks.Core")) return null;

        var versionMessage = task.FindChild<Message>(static m =>
            m.Text is string message &&
            message.Length < 200 &&
            !message.Contains("\n") &&
            !message.Contains("Leaving it untouched") &&
            !message.StartsWith("ILLink:") &&
            (message.StartsWith("Using Xcode") ||
             message.Contains("version", StringComparison.OrdinalIgnoreCase)));

        if (versionMessage != null) return versionMessage.Text;

        return result;
    }
}
