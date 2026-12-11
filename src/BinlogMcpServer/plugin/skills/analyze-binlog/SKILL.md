---
name: analyze-binlog
description: Analyze an MSBuild binary log (.binlog) to diagnose build failures, warnings, slow builds, property/import issues, or double-writes using the binlog-server MCP tools. Use when the user asks to inspect a .binlog file, debug an MSBuild/dotnet build failure, or profile build performance.
---

# Analyze an MSBuild Binary Log

Use the `binlog-server` MCP tools to inspect `.binlog` files efficiently without dumping raw log text.

## If No `.binlog` Exists Yet

Ask the user for the `.binlog` path, or suggest generating one:
- .NET SDK: `dotnet build -bl:msbuild.binlog`
- MSBuild: `msbuild /bl:msbuild.binlog`
- Native C++ timing detail: add `/p:UseStructuredOutput=true` and `/Bt+` / `/TIME` when profiling CL/Link.

## Recommended Investigation Workflow

1. **Open the session:** Call `binlog_session` (`action: "open"`, `path`) first to get the build summary (success/failure, duration, error/warning counts, project count).
2. **Triage by user goal:**
   - **Build failure / errors:**
     1. Call `binlog_diagnostics` (`severity: "errors"`) — group by code and project.
     2. For missing references, wrong properties, or unexpected targets, inspect `binlog_evaluation` (`list` → `properties`, `reassignments`, `imports`, or `find_property`).
     3. For compiler flags or assembly resolution issues, use `binlog_artifacts` (`compiler_invocations`, `assembly_references`, `double_writes`, `nuget`).
     4. For targeted tree inspection, use `binlog_search` (e.g., `$error`, `project(Foo.csproj) $task Csc`) or `binlog_structure` (`projects` → `targets` → `target_info`).
   - **Slow build / performance profiling:**
     1. Call `binlog_performance` with `scope: "projects"` (exclusive time), `scope: "targets"`, `scope: "tasks"`, and `scope: "critical_path"`.
     2. For C# builds, check `scope: "analyzers"` to spot slow Roslyn analyzers or source generators.
     3. For C++ builds, check `binlog_artifacts` (`entity: "cpp_analysis"`).
     4. Check `scope: "timeline"` if parallelism looks underutilized.
3. **Clean up:** Call `binlog_session` (`action: "close"`, `path`) when finished with large binlogs to free memory.

## Output Guidelines

- Lead with the root cause (or top bottleneck) and concrete fix, not a raw dump of diagnostics.
- Cite exact project files, target/task names, error codes, and exclusive durations.
