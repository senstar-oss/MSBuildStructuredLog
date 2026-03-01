using System.ComponentModel;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using BinlogMcpServer.Helpers;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class AnalyzerTool
{
    [McpServerTool, Description("Lists the most expensive Roslyn analyzers and source generators across all Csc compiler task invocations in the build, aggregated by analyzer name. Roslyn analyzers run during compilation to detect code issues and enforce rules; profiling them helps identify which analyzers contribute most to build time. Returns execution count, total/avg/min/max seconds for each analyzer and generator.")]
    public static string binlog_get_expensive_analyzers(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Number of top analyzers/generators to return (default 20)")] int topN = 20)
    {
        var build = sessions.OpenBuild(path);
        var cscTasks = build.FindChildrenRecursive<Task>()
            .Where(t => string.Equals(t.Name, "Csc", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (cscTasks.Count == 0)
        {
            return JsonHelper.Serialize(new AnalyzerAggregateResult(
                Analyzers: Array.Empty<AnalyzerAggregateInfo>(),
                Generators: Array.Empty<AnalyzerAggregateInfo>()
            ));
        }

        // Collect per-analyzer durations across all Csc tasks
        var analyzerDurations = new Dictionary<string, List<double>>(StringComparer.OrdinalIgnoreCase);
        var generatorDurations = new Dictionary<string, List<double>>(StringComparer.OrdinalIgnoreCase);

        foreach (var task in cscTasks)
        {
            var data = AnalyzerParser.ParseCscTask(task);
            if (data == null)
            {
                continue;
            }

            CollectDurations(data.AnalyzerAssemblies, analyzerDurations);
            CollectDurations(data.GeneratorAssemblies, generatorDurations);
        }

        var analyzers = Aggregate(analyzerDurations, topN);
        var generators = Aggregate(generatorDurations, topN);

        return JsonHelper.Serialize(new AnalyzerAggregateResult(Analyzers: analyzers, Generators: generators));
    }

    [McpServerTool, Description("Extracts Roslyn analyzer and source generator execution data from a specific Csc compiler task, identified by its tree index. Use binlog_get_tasks to find Csc task indices first. Returns per-assembly breakdown of analyzer and generator timing data.")]
    public static string binlog_get_task_analyzers(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree index of a specific Csc task (from binlog_get_tasks output)")] int taskIndex)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(taskIndex);

        if (node is not Task task || !string.Equals(task.Name, "Csc", StringComparison.OrdinalIgnoreCase))
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {taskIndex} is not a Csc task."));
        }

        var data = AnalyzerParser.ParseCscTask(task);
        if (data == null)
        {
            return JsonHelper.Serialize(new ErrorResult("No analyzer or generator data found for this Csc task. The build may not have been run with /reportanalyzer."));
        }

        return JsonHelper.Serialize(data);
    }

    private static void CollectDurations(
        List<AssemblyAnalyzerData> assemblies,
        Dictionary<string, List<double>> durations)
    {
        foreach (var assembly in assemblies)
        {
            foreach (var analyzer in assembly.Analyzers)
            {
                if (!durations.TryGetValue(analyzer.Name, out var list))
                {
                    list = new List<double>();
                    durations[analyzer.Name] = list;
                }

                list.Add(analyzer.DurationSeconds);
            }
        }
    }

    private static AnalyzerAggregateInfo[] Aggregate(Dictionary<string, List<double>> durations, int topN)
    {
        return durations
            .Select(kvp =>
            {
                var name = kvp.Key;
                var values = kvp.Value;
                return new AnalyzerAggregateInfo(
                    Name: name,
                    ExecutionCount: values.Count,
                    TotalSeconds: Math.Round(values.Sum(), 3),
                    AvgSeconds: Math.Round(values.Sum() / values.Count, 3),
                    MinSeconds: Math.Round(values.Min(), 3),
                    MaxSeconds: Math.Round(values.Max(), 3)
                );
            })
            .OrderByDescending(x => x.TotalSeconds)
            .Take(topN)
            .ToArray();
    }
}
