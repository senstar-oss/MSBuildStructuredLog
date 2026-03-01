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

    private static TreeNodeInfo SerializeNode(BaseNode node, int remainingDepth)
    {
        int? index = null;
        string? duration = null;
        string? startTime = null;
        string? endTime = null;
        int? nodeId = null;

        if (node is TimedNode timed)
        {
            index = timed.Index;
            duration = timed.DurationText;
            startTime = timed.StartTime.ToString("O");
            endTime = timed.EndTime.ToString("O");
            nodeId = timed.NodeId;
        }

        string? name = node is NamedNode named ? named.Name : null;
        string? sourceFile = node is IHasSourceFile sf ? sf.SourceFilePath : null;
        string? code = null;
        string? file = null;
        int? line = null;

        if (node is AbstractDiagnostic diagnostic)
        {
            code = diagnostic.Code;
            file = diagnostic.File;
            line = diagnostic.LineNumber;
        }

        int? childCount = null;
        TreeNodeInfo[]? children = null;

        if (node is TreeNode treeNode && treeNode.HasChildren)
        {
            childCount = treeNode.Children.Count;
            if (remainingDepth > 0)
            {
                children = treeNode.Children
                    .Select(c => SerializeNode(c, remainingDepth - 1))
                    .ToArray();
            }
        }

        return new TreeNodeInfo(
            Type: node.TypeName,
            Text: Truncate(node.GetFullText(), 500),
            Index: index,
            Duration: duration,
            StartTime: startTime,
            EndTime: endTime,
            NodeId: nodeId,
            Name: name,
            SourceFile: sourceFile,
            Code: code,
            File: file,
            Line: line,
            ChildCount: childCount,
            Children: children);
    }

    private static string? Truncate(string? s, int maxLength)
    {
        if (s == null) return null;
        return s.Length <= maxLength ? s : s.Substring(0, maxLength) + "...";
    }
}
