using System.Collections.Concurrent;
using Microsoft.Build.Logging.StructuredLogger;

namespace BinlogMcpServer.Helpers;

public record ProjectBuildTimeData(double InclusiveMs, double ExclusiveMs, int TargetCount);

public static class ProjectBuildTimeCache
{
    private static readonly ConcurrentDictionary<string, Dictionary<int, ProjectBuildTimeData>> _cache = new();

    public static Dictionary<int, ProjectBuildTimeData> GetOrCompute(Build build, string binlogPath, string[]? excludeTargets = null)
    {
        var sortedExcludes = excludeTargets != null
            ? string.Join(",", excludeTargets.OrderBy(t => t, StringComparer.OrdinalIgnoreCase))
            : "";
        var key = $"{binlogPath}|{sortedExcludes}";

        return _cache.GetOrAdd(key, _ => ComputeProjectBuildTimes(build, excludeTargets));
    }

    private static Dictionary<int, ProjectBuildTimeData> ComputeProjectBuildTimes(Build build, string[]? excludeTargets)
    {
        var excludeSet = excludeTargets != null && excludeTargets.Length > 0
            ? new HashSet<string>(excludeTargets, StringComparer.OrdinalIgnoreCase)
            : null;

        var result = new Dictionary<int, ProjectBuildTimeData>();

        foreach (var project in build.FindChildrenRecursive<Project>())
        {
            var targets = project.Children.OfType<Target>().ToList();
            double exclusiveMs = 0;
            int targetCount = 0;

            foreach (var target in targets)
            {
                if (excludeSet != null && excludeSet.Contains(target.Name))
                    continue;

                targetCount++;
                exclusiveMs += TargetTimeCalculator.CalculateExclusiveDuration(target).TotalMilliseconds;
            }

            result[project.Id] = new ProjectBuildTimeData(
                InclusiveMs: project.Duration.TotalMilliseconds,
                ExclusiveMs: exclusiveMs,
                TargetCount: targetCount);
        }

        return result;
    }

    public static void Invalidate(string binlogPath)
    {
        var keysToRemove = _cache.Keys
            .Where(k => k.StartsWith(binlogPath + "|", StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var key in keysToRemove)
            _cache.TryRemove(key, out _);
    }
}
