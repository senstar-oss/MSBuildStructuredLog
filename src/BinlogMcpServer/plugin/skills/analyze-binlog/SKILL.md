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

1. **Open the session:** Call `binlog_session` (`action: "open"`, `path`) first to get the build summary (success/failure, duration, MSBuild version, error/warning counts, project count).
2. **Triage by user goal:**
   - **Build failure / errors:**
     1. Call `binlog_diagnostics` (`severity: "errors"`) — group by code and project.
     2. For missing references, wrong properties, or unexpected targets, inspect `binlog_evaluation` (`list` → `properties`, `reassignments`, `imports`, `find_property`, or `preprocess` for effective `msbuild /pp` XML with `startLine`/`endLine` paging).
     3. For compiler flags, embedded `.props`/`.targets`, or assembly resolution issues, use `binlog_artifacts` (`compiler_invocations`, `assembly_references`, `double_writes`, `nuget`, `search_files` for ripgrep-style text/regex search across embedded files, and line-windowed `source_file` with `startLine`/`endLine`).
     4. For targeted tree inspection, use `binlog_search` (e.g., `$error`, `project(Foo.csproj) $task Csc`; pass `countOnly: true` for exact uncapped totals, and use returned `nodeIndex` values to jump directly into `binlog_structure` `tree`, `target_info`, or `task_info`).
   - **Slow build / performance profiling:**
     1. Call `binlog_performance` with `scope: "projects"` (exclusive time), `scope: "targets"`, `scope: "tasks"`, and `scope: "critical_path"`.
     2. For C# builds, check `scope: "analyzers"` to spot slow Roslyn analyzers or source generators.
     3. For C++ builds, check `binlog_artifacts` (`entity: "cpp_analysis"`).
     4. Check `scope: "timeline"` if parallelism looks underutilized.
3. **Clean up:** Call `binlog_session` (`action: "close"`, `path`) when finished with large binlogs to free memory.

## Debugging Recipes

### Pin Down the `.NET SDK` Version
Same source often builds clean on one SDK and fails on another (new analyzers, default changes, `Sdk.props`/`Sdk.targets`, NuGet resolver). Check the SDK version early — especially for "works here, breaks on CI" issues:
1. Call `binlog_artifacts` (`entity: "source_files"`, `nameFilter: "Sdk.props"`).
2. Read the SDK version directly from the embedded path, e.g. `C:\Program Files\dotnet\sdk\10.0.202\Sdks\Microsoft.NET.Sdk\Sdk\Sdk.props` (or `/usr/share/dotnet/sdk/<version>/...` on Linux) → SDK `10.0.202`.
3. Multiple SDK paths (`Microsoft.NET.Sdk`, `Microsoft.NET.Sdk.Web`, etc.) should share the same `dotnet/sdk/<version>` folder; a mismatch points to a `global.json` or SDK-resolver issue.
4. Cross-check against `msbuildVersion` from `binlog_session` (`action: "open"`) or `binlog_artifacts` (`entity: "tools"`). Comparing `Sdk.props` paths across two binlogs often isolates environment drift immediately.

### Diagnose Incremental Builds (Up-to-Date Checks)
- **Quick check first:** If the user only needs to know whether a rebuild would be up-to-date, recommend `msbuild /question` (or `dotnet build -question`) before collecting deeper binlogs.
- **Full diagnosis:** Capture a clean build (`1.binlog`) and an immediate no-change repeat (`2.binlog`), then inspect `2.binlog`:
  1. Call `binlog_search` with `"Building target" "completely"` (or `"Building target" "completely" under($target CoreCompile)` to isolate `Csc` reruns). MSBuild logs this whenever a target fails its up-to-date check; the next message under that target explains *why* (newer input, missing output, timestamp inversion, volatile glob, or missing `Outputs`).
  2. Inspect the target's messages and timing via `binlog_structure` (`entity: "target_info"` or `entity: "tree"`).
  3. Ignore expected housekeeping targets without `Inputs`/`Outputs` (`GenerateTargetFrameworkMonikerAttribute`, `GetCopyToOutputDirectoryItems`, `_*`, `Restore`); focus on heavy targets (`CoreCompile`, `ResolveAssemblyReferences`, `_CopyOutOfDateSourceItemsToOutputDirectory`, `GenerateDepsFile`, `_CopyFilesMarkedCopyLocal`) and cross-check with `binlog_performance` (`scope: "tasks"`).

### Explain Why a File Was Copied to Output
1. Run `binlog_search` with `$copy Foo.dll` (or `binlog_artifacts` with `entity: "file_copies"`, `pathFilter: "Foo.dll"`) to find candidate copy paths.
2. Run `binlog_search` with `$copy <fullpath>` using the exact source or destination path. The expanded result traces provenance across build outputs, RAR `Resolved file path`, `_CopyFilesMarkedCopyLocal`, NuGet content files, `CopyToOutputDirectory`, project reference outputs, and publish flows.

### Correlate `ProjectEvaluation` ↔ `Project` Execution
`ProjectEvaluation` titles end with `id:N` (matching the `id` from `binlog_evaluation` `entity: "list"`), and `Project` execution nodes reference their evaluation via a message containing `id:N`.
- Run `binlog_search` with `id:N` to locate both the `ProjectEvaluation` and every `Project` execution that used it.
- Run `binlog_search` with `$projectevaluation id:N` to match only the evaluation node.
- Remember: **evaluation ≠ execution** — `binlog_evaluation` reflects post-evaluation snapshots, whereas target-time mutations appear as `$property`, `$additem`, and `$removeitem` under `$project` execution nodes.

### When the Binlog Lacks Enough Detail
Ask the user to recapture the binlog with extra MSBuild instrumentation:
- **Property lifetime during evaluation:** Set environment variable `MSBUILDLOGPROPERTYTRACKING=15` before building, then recapture the binlog. Without it, `binlog_evaluation` (`entity: "reassignments"`) only reflects final values and inferred reassignments rather than every evaluation-time assignment.
- **Roslyn analyzers / source generators:** Rebuild with `/p:ReportAnalyzer=true` (e.g., `dotnet build -bl /p:ReportAnalyzer=true`) to populate detailed per-analyzer and generator timing under `Csc` for `binlog_performance` (`scope: "analyzers"` / `scope: "task_analyzers"`).
- **Evaluation-phase profiling:** Pass `/profileevaluation` to MSBuild when diagnosing slow evaluation itself.
- **Up-to-date check:** Run `msbuild /question` to verify whether a subsequent build would do work.

### Inspect Preprocessed MSBuild XML & Search Embedded `.props`/`.targets`
- **Effective project XML (`msbuild /pp`):** Call `binlog_evaluation` (`entity: "list"`) to get an `evaluationIndex`, then `binlog_evaluation` (`entity: "preprocess"`, `evaluationIndex`, `startLine: 1`, `endLine: 500`) — optionally pass `filePath` to preprocess a specific imported `.props`/`.targets` file in that evaluation's import chain.
- **Search across embedded files:** Call `binlog_artifacts` (`entity: "search_files"`, `query`, optional `pathFilter`, `contextLines`) with plain substring (`TargetFramework`), `/regex/` (`/^<Target\s+Name=/`), or `"quoted"` case-sensitive literals.
- **Read large embedded files:** Call `binlog_artifacts` (`entity: "source_file"`, `filePath`, `startLine`, `endLine`) — defaults to lines `1..500` (cap `5000`); ambiguous suffixes return candidate paths.

## `binlog_search` DSL Cheat Sheet

Space-separated terms are ANDed case-insensitive substrings. Use `"exact phrase"` for literal phrases and `"Word"` (quoted single word) for whole-string matches. Set `countOnly: true` for exact uncapped totals; use `nodeIndex` from search hits to jump directly to `binlog_structure` (`tree`, `target_info`, `task_info`).

| Syntax | Purpose | Examples |
|---|---|---|
| `$kind` | Filter by node type (`$project`, `$projectevaluation`, `$target`, `$task`, `$error`, `$warning`, `$message`, `$property`, `$item`, `$additem`, `$removeitem`, `$metadata`, `$import`, `$noimport`, `$csc`, `$rar`, `$42` by index) | `$error`, `$csc`, `$noimport Foo.targets`, `$42` |
| `under(Q)` / `notunder(Q)` | Match or exclude nodes by ancestor query | `$csc under($project Core)`, `$warning notunder($task Csc)` |
| `project(Q)` | Match by **nearest** parent project | `$error project(App.csproj)` |
| `not(Q)` | Exclude nodes matching `Q` | `$task not($task Message)` |
| `name=` / `value=` | Filter NameValue nodes (`$property`, `$item`, `$metadata`); quote for exact match | `$property name="Configuration" value=Release` |
| `skipped=` / `height=` | Target skip status (`true`/`false`); project reference depth (`0`, `N`, `max`) | `$target skipped=false`, `$project height=max` |
| `$time` / `$start` / `$end` | Annotate and sort by duration (desc), start, or end time; also filter with `start<"..."` / `end>"..."` | `$task $time`, `$target $time project(App.csproj)` |
| `$copy` | File copy provenance via `FileCopyMap` | `$copy Foo.dll`, `$copy C:\out\Foo.dll` |
| `$nuget` | NuGet dependency graph from embedded `project.assets.json` | `$nuget project(App.csproj) Newtonsoft.Json 13.0.3` |
| `$projectreference` | Bidirectional project-to-project reference graph | `$projectreference project(App.csproj)` |

## Output Guidelines

- Lead with the root cause (or top bottleneck) and concrete fix, not a raw dump of diagnostics.
- Cite exact project files, target/task names, error codes, and exclusive durations.
