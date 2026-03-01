using System.Text.RegularExpressions;
using Microsoft.Build.Logging.StructuredLogger;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Helpers;

public record AnalyzerInfo(string Name, double DurationSeconds);

public record AssemblyAnalyzerData(string AssemblyName, double TotalDurationSeconds, List<AnalyzerInfo> Analyzers);

public record CscAnalyzerData(List<AssemblyAnalyzerData> AnalyzerAssemblies, List<AssemblyAnalyzerData> GeneratorAssemblies);

public static class AnalyzerParser
{
    private static readonly Regex TotalAnalyzerExecutionTimeRegex =
        new(@"Total analyzer execution time:\s+[\d\.]+\s+seconds", RegexOptions.Compiled);

    private static readonly Regex TotalGeneratorExecutionTimeRegex =
        new(@"Total generator execution time:\s+[\d\.]+\s+seconds", RegexOptions.Compiled);

    private static readonly Regex AnalyzerLineRegex =
        new(@"^\s*(.+\.dll)\s+\((.+?)\s*\)\s*:\s*([\d.]+)\s*s\s*$", RegexOptions.Compiled);

    /// <summary>
    /// Parse a Csc task's messages looking for analyzer/generator timing sections.
    /// Returns null if no analyzer data was found.
    /// </summary>
    public static CscAnalyzerData? ParseCscTask(Task task)
    {
        // Collect all message texts from the task
        var messages = new List<string>();

        foreach (var msg in task.GetMessages())
        {
            if (!string.IsNullOrEmpty(msg.Text))
            {
                messages.Add(msg.Text);
            }
        }

        // Also check direct children recursively for Message nodes not captured by GetMessages
        CollectMessages(task, messages);

        if (messages.Count == 0)
        {
            return null;
        }

        // Parse sections
        var analyzerEntries = new List<(string Assembly, string Analyzer, double Duration)>();
        var generatorEntries = new List<(string Assembly, string Analyzer, double Duration)>();

        List<(string Assembly, string Analyzer, double Duration)>? currentSection = null;

        foreach (var text in messages)
        {
            if (TotalAnalyzerExecutionTimeRegex.IsMatch(text))
            {
                currentSection = analyzerEntries;
                continue;
            }

            if (TotalGeneratorExecutionTimeRegex.IsMatch(text))
            {
                currentSection = generatorEntries;
                continue;
            }

            if (currentSection == null)
            {
                continue;
            }

            var match = AnalyzerLineRegex.Match(text);
            if (match.Success)
            {
                var assemblyName = match.Groups[1].Value.Trim();
                var analyzerName = match.Groups[2].Value.Trim();
                if (double.TryParse(match.Groups[3].Value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var duration))
                {
                    currentSection.Add((assemblyName, analyzerName, duration));
                }
            }
        }

        if (analyzerEntries.Count == 0 && generatorEntries.Count == 0)
        {
            return null;
        }

        var analyzerAssemblies = GroupByAssembly(analyzerEntries);
        var generatorAssemblies = GroupByAssembly(generatorEntries);

        return new CscAnalyzerData(analyzerAssemblies, generatorAssemblies);
    }

    private static List<AssemblyAnalyzerData> GroupByAssembly(
        List<(string Assembly, string Analyzer, double Duration)> entries)
    {
        return entries
            .GroupBy(e => e.Assembly, StringComparer.OrdinalIgnoreCase)
            .Select(g => new AssemblyAnalyzerData(
                g.Key,
                Math.Round(g.Sum(e => e.Duration), 3),
                g.Select(e => new AnalyzerInfo(e.Analyzer, e.Duration)).ToList()))
            .OrderByDescending(a => a.TotalDurationSeconds)
            .ToList();
    }

    private static void CollectMessages(TreeNode node, List<string> messages)
    {
        if (node.Children == null)
        {
            return;
        }

        foreach (var child in node.Children)
        {
            if (child is Message msg && !string.IsNullOrEmpty(msg.Text) && !messages.Contains(msg.Text))
            {
                messages.Add(msg.Text);
            }

            if (child is TreeNode treeChild && child is not Task)
            {
                CollectMessages(treeChild, messages);
            }
        }
    }
}
