using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class TreeNavigationTool
{
    [McpServerTool, Description("Gets a subtree of the build by node tree index. Use this to drill into any part of the build tree. Returns the node and its children down to the specified depth.")]
    public static string binlog_get_tree(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree index of the node to inspect (from project/target/task Index fields)")] int nodeIndex,
        [Description("How many levels of children to include (default: 2)")] int depth = 2)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(nodeIndex);

        if (node == null)
        {
            return JsonHelper.Serialize(new ErrorResult($"No node found at index {nodeIndex}"));
        }

        var tree = SerializeNode(node, depth);
        return JsonHelper.Serialize(tree);
    }

    private static object SerializeNode(BaseNode node, int remainingDepth)
    {
        var result = new Dictionary<string, object?>
        {
            ["type"] = node.TypeName,
            ["text"] = Truncate(node.GetFullText(), 500),
        };

        if (node is TimedNode timed)
        {
            result["index"] = timed.Index;
            result["duration"] = timed.DurationText;
            result["startTime"] = timed.StartTime.ToString("O");
            result["endTime"] = timed.EndTime.ToString("O");
            result["nodeId"] = timed.NodeId;
        }

        if (node is NamedNode named)
        {
            result["name"] = named.Name;
        }

        if (node is IHasSourceFile sourceFile)
        {
            result["sourceFile"] = sourceFile.SourceFilePath;
        }

        if (node is AbstractDiagnostic diagnostic)
        {
            result["code"] = diagnostic.Code;
            result["file"] = diagnostic.File;
            result["line"] = diagnostic.LineNumber;
        }

        if (node is TreeNode treeNode && treeNode.HasChildren && remainingDepth > 0)
        {
            var children = treeNode.Children.Select(c => SerializeNode(c, remainingDepth - 1)).ToArray();
            result["children"] = children;
            result["childCount"] = treeNode.Children.Count;
        }
        else if (node is TreeNode tn && tn.HasChildren)
        {
            result["childCount"] = tn.Children.Count;
        }

        return result;
    }

    private static string? Truncate(string? s, int maxLength)
    {
        if (s == null) return null;
        return s.Length <= maxLength ? s : s.Substring(0, maxLength) + "...";
    }
}
