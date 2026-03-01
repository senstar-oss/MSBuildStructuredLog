# MCP Server Feature Gap Analysis

## Overview

This document catalogs features available in the MSBuildStructuredLog ObjectModel and Analyzers
that are **not yet exposed** through the MCP server. Each category includes the data source,
why it matters, and proposed new tools/prompts.

Current state: **38 tools + 2 prompts** across 27 tool files.

---

## Category A: Import Chain Analysis (HIGH IMPACT)

**Data source:** `ProjectEvaluation.ImportsFolder`, `Import`, `NoImport`, `GetAllImportsTransitive()`

The `ProjectEvaluation` node has a full `ImportsFolder` containing an `Import` tree where each
node maps source file → imported file with line/column. `NoImport` nodes capture failed imports
with reasons (false condition, file not found, expression evaluated to empty, invalid file).
`GetAllImportsTransitive()` returns all imports as a flat list. The `ImportTreeAnalyzer` parses
these from `ProjectImportedEventArgs`.

**Why it matters:** Understanding *where* properties and targets come from is one of the most
common MSBuild debugging tasks. "Why does my `OutputPath` have this value?" → it was set in
`Directory.Build.props` which was imported at line 3 of `Sdk.props`.

**Key types:**
- `Import` — `ProjectFilePath`, `ImportedProjectFilePath`, `Line`, `Column`
- `NoImport` — `ProjectFilePath`, `ImportedFileSpec`, `Reason`, `Line`, `Column`

### Proposed Tools

| Tool | Description |
|------|-------------|
| `binlog_get_imports` | Given an evaluationIndex, return the full import tree (source file → imported file, line, column). Filter by path substring. Include NoImport entries with reasons. |
| `binlog_find_import` | Search across all evaluations for who imports a specific file (e.g., "who imports Directory.Build.props?"). |

---

## Category B: Property Reassignment Tracking (HIGH IMPACT)

**Data source:** `ProjectEvaluation.PropertyReassignmentFolder`, `ProjectEvaluation.PropertyAssignmentFolder`

These folders contain `PropertyReassignmentMessage` nodes (`NewValue`, `PreviousValue`, `FilePath`,
`Line`) and `PropertyInitialAssignmentMessage` nodes (`NewValue`, `Source`, `FilePath`, `Line`).
The viewer's `PropertyGraph` class builds a full dependency graph of property assignments. Each
property name has its own sub-folder with chronological assignment entries.

**Why it matters:** "Why does `$(Configuration)` equal `Release` when I expected `Debug`?" — this
shows every place the property was set/overwritten, in order, with file paths and line numbers.
This is the #1 debugging workflow in the structured log viewer.

**Key types:**
- `PropertyAssignmentMessage` — `NewValue`, `FilePath`, `Line`
- `PropertyInitialAssignmentMessage` — `NewValue`, `Source`, `FilePath`, `Line`
- `PropertyReassignmentMessage` — `NewValue`, `PreviousValue`, `FilePath`, `Line`

### Proposed Tools

| Tool | Description |
|------|-------------|
| `binlog_get_property_reassignments` | Given an evaluationIndex and property name, return all assignments/reassignments with file, line, old value, new value. |
| `binlog_trace_property` | Higher-level: given a property name, find across all evaluations where it was set and overwritten. Returns a chronological trace per evaluation. |

---

## Category C: Project Reference / Dependency Graph (HIGH IMPACT)

**Data source:** `ProjectReferenceGraph` (in `Analyzers/ProjectReferenceGraph.cs`)

`ProjectReferenceGraph` is built by `BuildAnalyzer` during tree construction. It uses `Digraph`
with vertices (projects) and edges (ProjectReference items from evaluations). It computes
height/depth per vertex, detects cycles (circular references), and performs transitive reduction.
This is a fully-featured project dependency graph.

**Why it matters:** Understanding the build dependency order, finding the critical path, identifying
which projects block others, and detecting circular references are essential for build optimization
and CI pipeline tuning.

**Key capabilities:**
- `Graph.Vertices` — all projects as graph nodes
- `vertex.Outgoing` / `vertex.Incoming` — project references (edges)
- `vertex.Height` / `vertex.Depth` — distance from leaves / roots
- Cycle detection built in
- Transitive reduction computed

### Proposed Tools

| Tool | Description |
|------|-------------|
| `binlog_get_project_references` | Return the project dependency graph (or a subtree for a specific project). Include height, depth, and incoming/outgoing references. |
| `binlog_get_critical_path` | Return the longest chain of project dependencies (the build's critical path for parallelism). |

---

## Category D: Target Dependency Graph (MEDIUM-HIGH IMPACT)

**Data source:** `TargetGraphManager`, `TargetGraph` (in `Analyzers/TargetGraph.cs`)

`TargetGraphManager` parses preprocessed project XML to extract BeforeTargets, AfterTargets,
and DependsOnTargets relationships. For any target, it computes:
- Which targets have this as a BeforeTarget
- Which targets have this as an AfterTarget
- Which targets this depends on (DependsOnTargets)
- Reverse: which targets depend on this one

The `TargetGraph` is per-evaluation, not per-project-invocation, so it reflects the *declared*
dependency structure rather than the runtime execution order.

**Why it matters:** "Why does target X run?" or "What caused target Y to execute before Z?" —
essential for understanding build flow and debugging target ordering issues.

**Key types:**
- `TargetNode` — `Name`, `BeforeTargets[]`, `AfterTargets[]`, `DependsOnTargets[]`
- `TargetGraph` — `AllTargets`, `RootTargets`, `GetTarget(name)`

### Proposed Tools

| Tool | Description |
|------|-------------|
| `binlog_get_target_graph` | Given a project evaluation and target name, return its full dependency graph (BeforeTargets, AfterTargets, DependsOnTargets, and reverse relationships). |

---

## Category E: Environment Variables (MEDIUM IMPACT)

**Data source:** `Build.EnvironmentFolder`

`Build.EnvironmentFolder` contains all environment variables as `Property` nodes. These come from
`BuildStartedEventArgs.BuildEnvironment` and are populated during `Construction.BuildStarted()`.
Additionally, `Construction.AddEnvironmentVariable()` adds variables used during evaluation.

**Why it matters:** Environment variables like `PATH`, `VSINSTALLDIR`, `MSBUILDTERMINALLOGGER`,
`NUGET_PACKAGES`, `DOTNET_ROOT` directly affect build behavior. Comparing environments between
builds helps diagnose "works on my machine" problems. This is also useful for reproducing builds.

### Proposed Tools

| Tool | Description |
|------|-------------|
| `binlog_get_environment` | Return all environment variables from the build. Support name filter (substring match). |

---

## Category F: File Copy Tracking (MEDIUM IMPACT)

**Data source:** `FileCopyMap` (in `Analyzers/FileCopyMap.cs`)

`FileCopyMap` tracks all `CopyTask` operations, building a map of source→destination file copies
with full project/target/task context. Each `FileData` node has `Incoming` and `Outgoing` lists
of `FileCopyInfo` objects. Directories are tracked via `DirectoryData` hierarchy. This goes well
beyond `binlog_double_writes` which only reports conflicts.

**Why it matters:** Understanding which files are copied where, diagnosing output directory
assembly conflicts, tracking file provenance, and verifying deployment correctness.

**Key types:**
- `FileCopyInfo` — `FileCopyOperation`, `Task`, `Target`, `Project`
- `FileData` — `Name`, `FilePath`, `Incoming[]`, `Outgoing[]`
- `DirectoryData` — `Name`, `Parent`, `Files[]`

### Proposed Tools

| Tool | Description |
|------|-------------|
| `binlog_get_file_copies` | Search for file copies by source or destination path. Return source, destination, project, target, task context. |

---

## Category G: Assembly Reference Resolution (MEDIUM IMPACT)

**Data source:** `ResolveAssemblyReferenceAnalyzer` (in `Analyzers/ResolveAssemblyReferenceAnalyzer.cs`)

`ResolveAssemblyReferenceAnalyzer` tracks RAR (ResolveAssemblyReference) task execution, including:
- Resolved file paths for each assembly reference
- Search path locations (used vs unused)
- Private metadata on references
- Total RAR duration across all invocations

**Why it matters:** RAR is often one of the slowest tasks in large .NET builds. Understanding
which assemblies are resolved from where, and which search paths are unused (wasted I/O), helps
optimize build performance. Also useful for diagnosing assembly version conflicts.

**Key properties:**
- `TotalRARDuration` — total time spent in RAR across all projects
- `UsedLocations` / `UnusedLocations` — search paths that produced results vs not

### Proposed Tools

| Tool | Description |
|------|-------------|
| `binlog_get_assembly_references` | For a project, return resolved assembly references with search path locations and Private metadata. Include used vs unused search paths and total RAR time. |

---

## Category H: Build Messages (LOW-MEDIUM IMPACT)

**Data source:** `Message` nodes throughout the build tree

Currently errors and warnings have dedicated tools (`binlog_get_errors`, `binlog_get_diagnostics`),
but regular build messages (High/Normal/Low importance) are only accessible via `binlog_search`
with `$message`. There's no dedicated tool for browsing/filtering messages by importance level.

**Why it matters:** Normal importance messages often contain critical diagnostic info (RAR results,
NuGet restore details, SDK resolution). Low importance messages contain detailed traces. High
importance messages are user-facing output.

**Key types:**
- `Message` — `Text`, `IsLowRelevance`
- `TimedMessage` — `Timestamp`
- `MessageWithLocation` — `FilePath`, `Line`

### Proposed Tools

| Tool | Description |
|------|-------------|
| `binlog_get_messages` | Filter messages by importance (High/Normal/Low), project, target, or text pattern. Paginated. |

---

## Category I: Multi-Targeting Analysis (LOW-MEDIUM IMPACT)

**Data source:** `Project.TargetFramework`, `ProjectEvaluation.TargetFramework`

Both `Project` and `ProjectEvaluation` have `TargetFramework` properties. Currently our tools
show individual project invocations but don't aggregate by TFM or compare across TFMs.

**Why it matters:** In multi-targeted builds (e.g., `net8.0;net472`), comparing build times,
warnings, and behavior across TFMs surfaces TFM-specific issues. For example, a target that
takes 5x longer on net472 than net8.0 indicates a potential problem.

### Proposed Tools

| Tool | Description |
|------|-------------|
| `binlog_compare_target_frameworks` | For a given project, compare build times, errors, warnings, and target execution across target frameworks. |

---

## Category J: Additional Prompts (MEDIUM IMPACT)

Currently we have 2 prompts (`initial_build_analysis`, `compare_binlogs`). Based on the analysis
capabilities available and common MSBuild investigation workflows:

### Proposed Prompts

| Prompt | Description |
|--------|-------------|
| `diagnose_build_failure` | Step-by-step workflow: check errors → trace to project/target/task → check imports → check property values → identify root cause |
| `trace_property_value` | Workflow: find evaluations → get property assignments/reassignments → trace through import chain → explain final value and where it was set |
| `optimize_build_performance` | Workflow: expensive projects/targets/tasks → timeline analysis → parallelism assessment → RAR costs → file copy overhead → recommendations |

---

## Category K: C++ Build Analysis (NICHE)

**Data source:** `CppAnalyzer` (in `Analyzers/CppAnalyzer.cs`)

`CppAnalyzer` parses CL, Link, Lib, MIDL task messages for detailed timing information:
- `c1.dll` / `c1xx.dll` (frontend) and `c2.dll` (backend) per-file compilation times
- MultiToolTask batching analysis (files per batch, startup/cleanup phases)
- Link total time and pass breakdowns
- Lib final time

**Why it matters:** For C++ projects, understanding compiler frontend vs backend time, linker
phases, and MIDL compilation is critical for build optimization. The CL task often dominates
C++ build time.

### Proposed Tools

| Tool | Description |
|------|-------------|
| `binlog_get_cpp_analysis` | For C++ projects, return detailed compiler phase timings (frontend/backend), link times, and file-level compile times from CL/Link/Lib/MIDL tasks. |

---

## Summary

| # | Category | Impact | Data Available | Status |
|---|----------|--------|---------------|--------|
| A | Import Chain | **HIGH** | `ProjectEvaluation.ImportsFolder`, `Import`, `NoImport` | Not exposed |
| B | Property Reassignment | **HIGH** | `PropertyReassignmentFolder`, `PropertyAssignmentMessage` | Not exposed |
| C | Project Dependency Graph | **HIGH** | `ProjectReferenceGraph`, `Digraph` | Not exposed |
| D | Target Dependency Graph | **MED-HIGH** | `TargetGraphManager`, `TargetGraph` | Not exposed |
| E | Environment Variables | **MEDIUM** | `Build.EnvironmentFolder` | Not exposed |
| F | File Copy Tracking | **MEDIUM** | `FileCopyMap` | Not exposed |
| G | Assembly References | **MEDIUM** | `ResolveAssemblyReferenceAnalyzer` | Not exposed |
| H | Build Messages | **LOW-MED** | `Message` nodes in tree | Only via search |
| I | Multi-TFM Comparison | **LOW-MED** | `Project.TargetFramework` | Not aggregated |
| J | Additional Prompts | **MEDIUM** | All underlying tools exist | 2 of 5 prompts |
| K | C++ Analysis | **NICHE** | `CppAnalyzer` | Not exposed |

### Recommended Implementation Order

1. **Phase 1 (A+B):** Import Chain + Property Reassignment — covers the #1 MSBuild debugging workflow
2. **Phase 2 (C+D):** Project + Target Dependency Graphs — covers build structure understanding
3. **Phase 3 (E+F+G):** Environment + File Copies + Assembly References — covers build environment and I/O
4. **Phase 4 (H+I):** Messages + Multi-TFM — covers remaining data access gaps
5. **Phase 5 (J):** Additional Prompts — leverages all new tools
6. **Phase 6 (K):** C++ Analysis — niche but valuable for C++ projects

**Total new tools proposed:** 16 tools + 3 prompts
**Post-implementation total:** 54 tools + 5 prompts
