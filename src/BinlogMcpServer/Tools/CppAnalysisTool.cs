using System;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;

namespace BinlogMcpServer.Tools;

public static class CppAnalysisTool
{
    public static string binlog_cpp_analysis(
        BinlogSessionManager sessions,
        string path,
        string? projectFilter = null)
    {
        var build = sessions.OpenBuild(path);

        // Find the CppAnalyzerNode to get the analyzer
        var cppAnalyzerNode = build.FindChildrenRecursive<CppAnalyzer.CppAnalyzerNode>().FirstOrDefault();
        if (cppAnalyzerNode == null)
        {
            return JsonHelper.Serialize(new CppAnalysisResult(
                HasCppProjects: false, TotalCLDuration: "00:00:00",
                TotalLinkDuration: "00:00:00", TotalLibDuration: "00:00:00",
                PerFileTimingAvailable: false, PerFileTimingHint: null,
                CppFileCount: 0, Tasks: []));
        }

        var cppAnalyzer = cppAnalyzerNode.GetCppAnalyzer();
        var timedNodes = cppAnalyzer.GetAnalyzedTimedNode().ToArray();

        // Find all CppTask nodes in the build
        var cppTasks = build.FindChildrenRecursive<CppAnalyzer.CppTask>().ToArray();
        if (!string.IsNullOrEmpty(projectFilter))
        {
            cppTasks = cppTasks
                .Where(t => t.GetNearestParent<Project>()?.ProjectFile?.Contains(projectFilter, StringComparison.OrdinalIgnoreCase) == true)
                .ToArray();
        }

        var clTasks = cppTasks.Where(t => t.Name == "CL" || t.Name == "MultiToolTask").ToArray();
        var linkTasks = cppTasks.Where(t => t.Name == "Link").ToArray();
        var libTasks = cppTasks.Where(t => t.Name == "LIB").ToArray();

        var totalCL = clTasks.Aggregate(TimeSpan.Zero, (a, t) => a + t.Duration);
        var totalLink = linkTasks.Aggregate(TimeSpan.Zero, (a, t) => a + t.Duration);
        var totalLib = libTasks.Aggregate(TimeSpan.Zero, (a, t) => a + t.Duration);

        // Summarize per task, with optional per-file detail from analyzer data
        var tasks = cppTasks
            .Select(t =>
            {
                var project = t.GetNearestParent<Project>();

                // Get per-file times from analyzer data associated with this task's node
                var fileNodes = timedNodes
                    .Where(n => n.Node != null && IsDescendantOf(n.Node, t))
                    .OrderByDescending(n => n.EndTime - n.StartTime)
                    .Take(5)
                    .Select(n => new CppFileEntry(
                        FileName: n.Text ?? "",
                        Duration: FormatDuration(n.EndTime - n.StartTime)))
                    .ToArray();

                return new CppTaskSummary(
                    TaskType: t.Name ?? "",
                    ProjectFile: project?.ProjectFile,
                    Duration: t.DurationText,
                    FileCount: fileNodes.Length,
                    TopFiles: fileNodes.Length > 0 ? fileNodes : null);
            })
            .ToArray();

        bool hasPerFileTiming = timedNodes.Length > 0;
        string? hint = hasPerFileTiming ? null :
            "No per-file timing data found. Enable with: /Bt+ in _CL_ env var (CL), /TIME in _LINK_ (Link), or /TIME in _LIB_ (LIB).";

        return JsonHelper.Serialize(new CppAnalysisResult(
            HasCppProjects: true,
            TotalCLDuration: totalCL.ToString(@"hh\:mm\:ss\.fff"),
            TotalLinkDuration: totalLink.ToString(@"hh\:mm\:ss\.fff"),
            TotalLibDuration: totalLib.ToString(@"hh\:mm\:ss\.fff"),
            PerFileTimingAvailable: hasPerFileTiming,
            PerFileTimingHint: hint,
            CppFileCount: timedNodes.Length,
            Tasks: tasks));
    }

    private static bool IsDescendantOf(BaseNode node, BaseNode ancestor)
    {
        var current = node.Parent;
        while (current != null)
        {
            if (ReferenceEquals(current, ancestor)) return true;
            current = current.Parent;
        }
        return false;
    }

    private static string FormatDuration(TimeSpan ts) => ts.ToString(@"mm\:ss\.fff");
}
