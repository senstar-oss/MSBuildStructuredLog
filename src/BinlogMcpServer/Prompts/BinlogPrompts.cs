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
}
