using Microsoft.Build.Logging.StructuredLogger;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Helpers;

public static class TargetTimeCalculator
{
    /// <summary>
    /// Calculates the exclusive duration of a target.
    /// Exclusive = target.Duration minus the duration of any MSBuild tasks that invoke
    /// other projects (cross-project calls).
    /// </summary>
    public static TimeSpan CalculateExclusiveDuration(Target target)
    {
        var totalMs = target.Duration.TotalMilliseconds;

        foreach (var child in target.Children)
        {
            if (child is Task task && IsCrossProjectMSBuildTask(task))
            {
                totalMs -= task.Duration.TotalMilliseconds;
            }
        }

        return TimeSpan.FromMilliseconds(Math.Max(0, totalMs));
    }

    private static bool IsCrossProjectMSBuildTask(Task task)
    {
        // Only MSBuild and CallTarget tasks can invoke other projects
        if (!string.Equals(task.Name, "MSBuild", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(task.Name, "CallTarget", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // MSBuildTask is a subclass used for MSBuild cross-project calls
        if (task is MSBuildTask)
            return true;

        // Check children for Project nodes (cross-project calls)
        foreach (var child in task.Children)
        {
            if (child is Project)
                return true;
        }

        return false;
    }
}
