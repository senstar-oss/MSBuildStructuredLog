using System;
using System.Collections.Generic;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;

namespace BinlogMcpServer.Tools;

public static class TargetFrameworksTool
{
    public static string binlog_target_frameworks(
        BinlogSessionManager sessions,
        string path,
        string? nameFilter = null)
    {
        var build = sessions.OpenBuild(path);
        var allProjects = build.FindChildrenRecursive<Project>();

        IEnumerable<Project> filtered = allProjects;
        if (!string.IsNullOrEmpty(nameFilter))
        {
            filtered = filtered.Where(p =>
                (p.ProjectFile ?? p.Name ?? "").Contains(nameFilter, StringComparison.OrdinalIgnoreCase));
        }

        // Group by project file; only show projects that actually have multiple TFM invocations
        // (or all if nameFilter is set)
        var grouped = filtered
            .GroupBy(p => p.ProjectFile ?? p.Name ?? "")
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var invocations = g
                    .OrderBy(p => p.StartTime)
                    .Select(p => new TargetFrameworkInvocation(
                        TargetFramework: p.TargetFramework ?? ExtractTfmFromName(p.Name),
                        Duration: p.DurationText,
                        ErrorCount: p.FindChildrenRecursive<Error>().Count(),
                        WarningCount: p.FindChildrenRecursive<Warning>().Count(),
                        Index: p.Index))
                    .ToArray();

                return new TargetFrameworkProject(
                    ProjectFile: g.Key,
                    TfmCount: invocations.Length,
                    Invocations: invocations);
            })
            .Where(p => p.TfmCount > 1 || !string.IsNullOrEmpty(nameFilter))
            .ToArray();

        return JsonHelper.Serialize(new TargetFrameworksResult(ProjectCount: grouped.Length, Projects: grouped));
    }

    private static string? ExtractTfmFromName(string? name)
    {
        if (name == null) return null;
        var paren = name.LastIndexOf('(');
        if (paren >= 0 && name.EndsWith(")"))
            return name.Substring(paren + 1, name.Length - paren - 2);
        return null;
    }
}
