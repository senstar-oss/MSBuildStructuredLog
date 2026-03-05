using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Prompts;

[McpServerPromptType]
public static class BinlogPrompts
{
    [McpServerPrompt(Name = "initial_build_analysis", Title = "Analyze a Build Log")]
    public static IEnumerable<PromptMessage> InitialBuildAnalysis(
        [Description("Path to the .binlog file to analyze")] string path)
    {
        yield return new PromptMessage
        {
            Role = Role.User,
            Content = new TextContentBlock
            {
                Text = $"Please perform a comprehensive analysis of the MSBuild binary log at: {path}\n\n" +
                    "Follow these steps:\n" +
                    "1. Open the binlog using binlog_session with action=open\n" +
                    "2. Check binlog_metadata with entity=stats for an overview\n" +
                    "3. Check binlog_diagnostics with severity=errors and severity=warnings for build health\n" +
                    "4. Use binlog_structure with entity=projects to see all projects\n" +
                    "5. Use binlog_performance with scope=projects to find performance bottlenecks\n" +
                    "6. Use binlog_performance with scope=targets to find slow targets\n" +
                    "7. Use binlog_performance with scope=tasks to find slow tasks\n" +
                    "8. Use binlog_performance with scope=analyzers to check Roslyn analyzer impact\n" +
                    "9. Summarize findings with:\n" +
                    "   - Build result (success/failure) and duration\n" +
                    "   - Error and warning summary\n" +
                    "   - Top 5 slowest projects with exclusive times\n" +
                    "   - Top 5 slowest targets\n" +
                    "   - Any Roslyn analyzer performance concerns\n" +
                    "   - Actionable recommendations for improving build performance"
            }
        };
    }

    [McpServerPrompt(Name = "compare_binlogs", Title = "Compare Two Build Logs")]
    public static IEnumerable<PromptMessage> CompareBinlogs(
        [Description("Path to the first (baseline) .binlog file")] string baselinePath,
        [Description("Path to the second (comparison) .binlog file")] string comparisonPath)
    {
        yield return new PromptMessage
        {
            Role = Role.User,
            Content = new TextContentBlock
            {
                Text = $"Please compare these two MSBuild binary logs:\n" +
                    $"- Baseline: {baselinePath}\n" +
                    $"- Comparison: {comparisonPath}\n\n" +
                    "Follow these steps:\n" +
                    "1. Open both binlogs using binlog_session with action=open\n" +
                    "2. Get stats for both using binlog_metadata with entity=stats\n" +
                    "3. Compare errors and warnings using binlog_diagnostics with severity=all for each\n" +
                    "4. Compare project build times using binlog_performance with scope=projects for both\n" +
                    "5. Compare target times using binlog_performance with scope=targets for both\n" +
                    "6. Identify projects that got significantly slower or faster\n" +
                    "7. Present a comparison table showing:\n" +
                    "   | Metric | Baseline | Comparison | Delta |\n" +
                    "   Including: total duration, error count, warning count, project count\n" +
                    "8. List the top 5 projects with the biggest time increase\n" +
                    "9. List the top 5 projects with the biggest time decrease\n" +
                    "10. Provide actionable recommendations based on the comparison"
            }
        };
    }

    [McpServerPrompt(Name = "diagnose_build_failure", Title = "Diagnose a Build Failure")]
    public static IEnumerable<PromptMessage> DiagnoseBuildFailure(
        [Description("Path to the .binlog file to diagnose")] string path)
    {
        yield return new PromptMessage
        {
            Role = Role.User,
            Content = new TextContentBlock
            {
                Text = $"Please diagnose the build failure in the MSBuild binary log at: {path}\n\n" +
                    "Follow these steps:\n" +
                    "1. Open the binlog using binlog_session with action=open\n" +
                    "2. Get all errors using binlog_diagnostics with severity=errors\n" +
                    "3. For each error, use binlog_structure with entity=tree and the error's node index to see its context (parent project, target, task)\n" +
                    "4. For the failing project(s), use binlog_evaluation with entity=list to find evaluations\n" +
                    "5. Check imports using binlog_evaluation with entity=imports to understand which .props/.targets files were loaded\n" +
                    "6. For any suspicious property values, use binlog_evaluation with entity=reassignments to trace where the property was set\n" +
                    "7. Check binlog_diagnostics with severity=warnings for any warnings that preceded the failure\n" +
                    "8. Provide a diagnosis including:\n" +
                    "   - Root cause of the failure (exact error message and location)\n" +
                    "   - The project, target, and task where it occurred\n" +
                    "   - Any relevant property values that contributed to the failure\n" +
                    "   - Import chain that brought in the failing logic\n" +
                    "   - Concrete steps to fix the issue"
            }
        };
    }

    [McpServerPrompt(Name = "trace_property_value", Title = "Trace an MSBuild Property Value")]
    public static IEnumerable<PromptMessage> TracePropertyValue(
        [Description("Path to the .binlog file")] string path,
        [Description("The MSBuild property name to trace (e.g. OutputPath, Configuration, TargetFramework)")] string propertyName)
    {
        yield return new PromptMessage
        {
            Role = Role.User,
            Content = new TextContentBlock
            {
                Text = $"Please trace where the MSBuild property '{propertyName}' gets its value in: {path}\n\n" +
                    "Follow these steps:\n" +
                    "1. Open the binlog using binlog_session with action=open\n" +
                    $"2. Use binlog_evaluation with entity=build_properties and nameFilter='{propertyName}' to find which evaluations set it\n" +
                    "3. Use binlog_evaluation with entity=list to get all evaluation indices\n" +
                    $"4. For each relevant evaluation, use binlog_evaluation with entity=reassignments and nameFilter='{propertyName}' to get the full assignment history\n" +
                    "5. For each assignment location, use binlog_evaluation with entity=imports to understand how that file was imported\n" +
                    "6. Provide a complete trace including:\n" +
                    $"   - The final value of '{propertyName}' and where it was last set\n" +
                    "   - Every location where the property was set or overridden, in order\n" +
                    "   - The import chain that brought in each setter\n" +
                    "   - Which file 'wins' and why\n" +
                    "   - If the value is unexpected, which earlier assignment was overridden and by what"
            }
        };
    }

    [McpServerPrompt(Name = "optimize_build_performance", Title = "Optimize Build Performance")]
    public static IEnumerable<PromptMessage> OptimizeBuildPerformance(
        [Description("Path to the .binlog file to analyze")] string path)
    {
        yield return new PromptMessage
        {
            Role = Role.User,
            Content = new TextContentBlock
            {
                Text = $"Please analyze build performance and suggest optimizations for: {path}\n\n" +
                    "Follow these steps:\n" +
                    "1. Open the binlog using binlog_session with action=open\n" +
                    "2. Get overall stats using binlog_metadata with entity=stats\n" +
                    "3. Find slow projects using binlog_performance with scope=projects (topN=20)\n" +
                    "4. Find slow targets using binlog_performance with scope=targets (topN=20)\n" +
                    "5. Find slow tasks using binlog_performance with scope=tasks (topN=20)\n" +
                    "6. Check Roslyn analyzer cost using binlog_performance with scope=analyzers\n" +
                    "7. Examine the critical dependency path using binlog_performance with scope=critical_path\n" +
                    "8. Check parallelism using binlog_performance with scope=timeline\n" +
                    "9. Check assembly reference resolution cost using binlog_artifacts with entity=assembly_references (look at RAR duration and unused search paths)\n" +
                    "10. Check file copy overhead using binlog_artifacts with entity=file_copies (look for excessive or redundant copies)\n" +
                    "Provide a prioritized list of recommendations:\n" +
                    "   - Critical path bottlenecks (projects that block everything else)\n" +
                    "   - Slow targets or tasks worth optimizing\n" +
                    "   - Parallelism opportunities (sequential projects that could run in parallel)\n" +
                    "   - Roslyn analyzer overhead (analyzers taking >10% of compile time)\n" +
                    "   - RAR inefficiencies (unused search paths causing wasted I/O)\n" +
                    "   - Redundant file copies\n" +
                    "   - Estimated impact of each recommendation"
            }
        };
    }
}
