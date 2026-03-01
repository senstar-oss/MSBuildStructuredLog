# BinlogMcpServer — Gap Closure Plan

Competitive analysis against `baronfel.binlog.mcp` identified feature gaps. This plan closes all of them while preserving our 9 unique tools (tree navigation, NuGet packages, double-writes, compiler invocations, tool listing, stats, redaction, close, list-loaded).

---

## Phase 1: Infrastructure Upgrades (Foundation)

These changes are required by Phase 2–4 tools.

| # | Task | Details | Files |
|---|------|---------|-------|
| 1.1 | **Build evaluation/project indices on load** | After `BinaryLog.ReadBuild`, build lookup maps: projects-by-ID (`Dictionary<int, Project>`), evaluations-by-path, projects-by-evaluation. Store alongside Build in a `BinlogData` wrapper. These indices are required by Phase 2–4 tools. | Modify `BinlogSessionManager.cs` |
| 1.2 | **File freshness checking** | Store `File.GetLastWriteTime` alongside cached build. On lookup, if the file is newer, invalidate and reload. Prevents stale data when a binlog is re-created. | Modify `BinlogSessionManager.cs` |
| 1.3 | **Progress reporting during load** | Accept `IProgress<ProgressNotificationValue>` in `binlog_open`. Report phases (reading, analyzing) while loading. | Modify `BinlogSessionManager.cs`, `OpenBinlogTool.cs` |
| 1.4 | **Post-load callback system** | `RegisterPostLoadCallback(Action<string, Build>)` so features like Timeline can hook into load and pre-compute caches. | Modify `BinlogSessionManager.cs` |
| 1.5 | **CancellationToken plumbing** | Pass `CancellationToken` through search, diagnostics, and any long-running tools instead of hardcoding `CancellationToken.None`. | Modify `SearchTool.cs`, `ErrorsAndWarningsTool.cs`, new tools |

### BinlogData wrapper (1.1)

```csharp
public class BinlogData
{
    public Build Build { get; init; }
    public DateTime LastWriteTime { get; init; }
    public Dictionary<int, Project> ProjectsById { get; init; }
    public Dictionary<string, List<ProjectEvaluation>> EvaluationsByPath { get; init; }
}
```

All existing tools that call `sessions.OpenBuild(path)` currently get a `Build`. They should be updated to get `BinlogData` and use `.Build` where needed, or `BinlogSessionManager` should expose both `.GetBuild()` and `.GetData()`.

---

## Phase 2: Performance Profiling Tools (Highest value gap)

The competitor's primary value proposition. Requires Phase 1.1 indices.

| # | Task | Details | Files |
|---|------|---------|-------|
| 2.1 | **TargetTimeCalculator** | Calculate exclusive target duration by subtracting MSBuild task calls to ProjectReference Protocol targets (GetTargetFrameworks, Build, Clean, Rebuild, GetCopyToOutputDirectoryItems, GetNativeManifest, etc.). Static helper method. | New `Helpers/TargetTimeCalculator.cs` |
| 2.2 | **ProjectBuildTimeCache** | Cache keyed by `(path, excludeTargetsSorted)`. Computes exclusive/inclusive per-project using `TargetTimeCalculator` on cache miss. | New `Helpers/ProjectBuildTimeCache.cs` |
| 2.3 | **`binlog_get_expensive_targets`** | Aggregate all targets by name across entire build. Track execution count, skip count, inclusive/exclusive durations. Sort by exclusive descending. Parameters: `path`, `topN` (default 20). | New `Tools/ExpensiveTargetsTool.cs` |
| 2.4 | **`binlog_get_expensive_projects`** | Top N projects by exclusive/inclusive time. Parameters: `path`, `topN`, `excludeTargets` (comma-separated), `sortByExclusive` (default true). | New `Tools/ExpensiveProjectsTool.cs` |
| 2.5 | **`binlog_get_project_build_time`** | Exclusive/inclusive/targetCount for a specific project by index. Supports `excludeTargets`. | New `Tools/ProjectBuildTimeTool.cs` |
| 2.6 | **`binlog_get_project_target_times`** | Inclusive + exclusive durations for all targets in a project. Parameters: `path`, `projectIndex`. | New `Tools/ProjectTargetTimesTool.cs` |
| 2.7 | **`binlog_get_expensive_tasks`** | Aggregate all tasks by name. Total/average/min/max duration + execution count. Parameters: `path`, `topN` (default 20). | New `Tools/ExpensiveTasksTool.cs` |

### TargetTimeCalculator logic (2.1)

The known ProjectReference Protocol targets to subtract:
- `GetTargetFrameworks`, `GetTargetFrameworksWithPlatformForSingleTargetFramework`
- `Build`, `Clean`, `Rebuild`, `Restore`
- `GetCopyToOutputDirectoryItems`, `GetNativeManifest`
- `_GetProjectReferenceTargetFrameworkProperties`

For each Target, iterate its child Tasks. If a task is named `MSBuild` or `CallTarget`, check the child subtree for these protocol targets. Subtract their duration from the target's total to get exclusive time.

### ProjectBuildTimeCache logic (2.2)

```
For each project:
  inclusiveTime = project.Duration
  exclusiveTime = sum of target exclusive times (excluding targets in excludeTargets)
  targetCount = number of targets
```

Cache key: `(normalizedPath, string.Join(",", excludeTargets.OrderBy()))`.

---

## Phase 3: Evaluation Analysis

| # | Task | Details | Files |
|---|------|---------|-------|
| 3.1 | **`binlog_list_evaluations`** | List evaluations for a project file path. Walk build tree for `ProjectEvaluation` nodes matching the project path. Return id, projectFile, durationMs. | New `Tools/EvaluationTool.cs` |
| 3.2 | **`binlog_get_evaluation_global_properties`** | Return global properties dict for a specific evaluation by walking evaluation children for `Property` nodes under a "Global Properties" folder. | Same file |
| 3.3 | **`binlog_get_evaluation_properties_by_name`** | Return specific or all properties for an evaluation. Walk the `Properties` folder child of the evaluation. Supports `propertyNames` filter. | Same file |
| 3.4 | **`binlog_get_evaluation_items_by_name`** | Return items by type name (Compile, PackageReference, etc.) with metadata. Walk the `Items` folder. Support `maxItemsPerType` (default 100). | Same file |

### Object model notes

`ProjectEvaluation` extends `TimedNode` and has children:
- `Folder("Properties")` → `Property` children with Name/Value
- `Folder("Items")` → `AddItem`/`RemoveItem` with metadata
- `Folder("Imports")` → import chain

The evaluation tree index for a `ProjectEvaluation` node uniquely identifies it.

---

## Phase 4: Roslyn Analyzer Analysis

| # | Task | Details | Files |
|---|------|---------|-------|
| 4.1 | **AnalyzerParser** | Parse Csc task output messages for "Total analyzer execution time:" and "Total generator execution time:" sections. Regex-based extraction of assembly names (lines with `Version=`) and individual analyzer timing lines (format: `0.123 s`). Returns structured data per Csc task. | New `Helpers/AnalyzerParser.cs` |
| 4.2 | **`binlog_get_expensive_analyzers`** | Aggregate analyzer/generator durations across all Csc tasks. Return execution count, total/avg/min/max per analyzer. Parameters: `path`, `topN`. | New `Tools/AnalyzerTool.cs` |
| 4.3 | **`binlog_get_task_analyzers`** | Extract analyzer data from a specific Csc task by project/target/task index. | Same file |

### Csc output format to parse

```
  Total analyzer execution time: 1.234 seconds.
    NOTE: Elapsed time may overlap with other analyzers and/or generators.
    SomeAnalyzer.dll (SomeAnalyzer.Analyzer): 0.456 s
    AnotherOne.dll (AnotherOne.Fixer): 0.123 s
  Total generator execution time: 0.567 seconds.
    ...
```

Lines with `Version=` are assembly headers. Lines matching `^\s+(.+?):\s+([\d.]+)\s+s$` are individual analyzer durations.

---

## Phase 5: Enhanced Existing Tools

| # | Task | Details | Files |
|---|------|---------|-------|
| 5.1 | **Unified `binlog_get_diagnostics`** | Single tool replacing separate errors/warnings. Filters: `includeErrors`, `includeWarnings`, `projectIndex`, `targetIndex`, `taskIndex`, `maxResults`, `includeDetails`. Return counts + truncation indicator. Keep `binlog_get_errors` and `binlog_get_warnings` as convenience wrappers. | Rewrite `ErrorsAndWarningsTool.cs` |
| 5.2 | **`binlog_get_target_info`** | Target detail by project index + target name or index. Return build reason (DependsOn/BeforeTargets/AfterTargets), success, skipped, duration, messages. | New `Tools/TargetInfoTool.cs` |
| 5.3 | **`binlog_search_targets`** | Find all executions of a named target across all projects. Return per-execution inclusive/exclusive times, project info. | New `Tools/SearchTargetsTool.cs` |
| 5.4 | **`binlog_get_task_info`** | Detailed task info by project/target/task index. Return parameters dict, messages, assembly, duration. | New `Tools/TaskInfoTool.cs` |
| 5.5 | **`binlog_list_tasks_in_target`** | List all tasks within a specific target by project + target index. | Add to `TaskInfoTool.cs` |
| 5.6 | **`binlog_search_tasks`** | Find all invocations of a named task across all projects. Nested by project → task. | Add to `TasksTool.cs` |
| 5.7 | **Glob file listing** | Add glob pattern support (via `Microsoft.Extensions.FileSystemGlobbing`) to `binlog_list_source_files` alongside existing substring filter. | Modify `SourceFileTool.cs`, add NuGet package |
| 5.8 | **Enhanced search results** | Add `matchedFields`, `projectId`, `targetId`, `taskId` context IDs to search results. Expand query syntax documentation. | Modify `SearchTool.cs` |

---

## Phase 6: MCP Prompts & AI Guidance

| # | Task | Details | Files |
|---|------|---------|-------|
| 6.1 | **`initial_build_analysis` prompt** | Multi-turn prompt: build with `/bl` → load binlog → find expensive targets → check evaluations. Uses `[McpServerPrompt]`. | New `Prompts/BinlogPrompts.cs` |
| 6.2 | **`compare_binlogs` prompt** | Prompt: load two binlogs → compare projects → display timing comparison table. | Same file |
| 6.3 | **CLAUDE.md** | AI development guide: architecture, coding standards, performance patterns, anti-patterns. | New `CLAUDE.md` |

---

## Phase 7: Serialization, Logging & Packaging

| # | Task | Details | Files |
|---|------|---------|-------|
| 7.1 | **Source-generated JSON context** | Create `BinlogJsonContext` with `[JsonSerializable]` for all model types. Chain into MCP's default options. Replace anonymous objects with `record struct` models. Tools return typed results via `UseStructuredContent = true`. | New `BinlogJsonContext.cs`, modify all tools |
| 7.2 | **Typed model records** | Create `record struct` types: `ProjectData`, `TargetExecutionData`, `DiagnosticInfo`, `SearchResultInfo`, `EvaluationData`, `AnalyzerInfo`, etc. with `[Description]` attributes. | New model files |
| 7.3 | **Serilog logging** | Add Serilog with Debug + Console (stderr) + File sinks. | Modify `Program.cs`, `.csproj` |
| 7.4 | **NuGet tool packaging** | Add `PackAsTool`, `PackageType=McpServer`, `PackageId`, readme. | Modify `.csproj` |
| 7.5 | **`.mcp/server.json`** | MCP server discovery manifest. | New `.mcp/server.json` |
| 7.6 | **CHANGELOG.md** | Start tracking changes per version. | New `CHANGELOG.md` |

---

## Dependency Order

```
Phase 1 (Infrastructure) ──► Phase 2 (Perf Profiling) ──► Phase 4 (Analyzers)
         │                                                        │
         ├──► Phase 3 (Evaluations)                              │
         │                                                        │
         ├──► Phase 5 (Enhanced Tools) ◄──────────────────────────┘
         │
         └──► Phase 6 (Prompts) ──► Phase 7 (Serialization & Packaging)
```

Phase 7.1–7.2 (JSON source-gen + typed models) is the most pervasive change — touches every tool. Recommend doing it last as a refactor pass.

---

## Estimated Scope

| Phase | New Files | Modified Files | New Tools/Prompts | Effort |
|-------|-----------|----------------|-------------------|--------|
| 1 | 0 | 3–4 | 0 | Medium |
| 2 | 5–6 | 0–1 | 5 tools | Large |
| 3 | 1 | 0 | 4 tools | Medium |
| 4 | 2 | 0 | 2 tools | Medium |
| 5 | 3–4 | 3–4 | 6 tools | Large |
| 6 | 2 | 0 | 2 prompts | Small |
| 7 | 3+ | All tools | 0 | Very Large |

**Total: ~17 new tools + 2 prompts** bringing us to full feature parity while keeping our 9 unique capabilities.
