# MCP Server Feature Gap Analysis

## Overview

This document catalogs features available in the MSBuildStructuredLog ObjectModel and Analyzers
that are **not yet exposed** through the MCP server. Each category includes the data source,
why it matters, and proposed new entity/scope values or tools.

Current state: **8 capability tools + 2 prompts** (as of v1.0.37).

The 8 tools and their routing keys:

| Tool | Routing | Values |
|------|---------|--------|
| `binlog_session` | `action` | `open \| close \| list \| redact` |
| `binlog_structure` | `entity` | `projects \| targets \| tasks \| tree \| project_references \| target_graph \| target_info \| task_info \| tasks_in_target` |
| `binlog_diagnostics` | `severity` | `all \| errors \| warnings` |
| `binlog_evaluation` | `entity` | `list \| properties_global \| properties \| items \| imports \| find_import \| build_properties \| reassignments` |
| `binlog_performance` | `scope` | `projects \| targets \| tasks \| analyzers \| task_analyzers \| timeline \| critical_path \| project_build_time \| project_target_times \| target_executions` |
| `binlog_artifacts` | `entity` | `compiler_invocations \| nuget \| tools \| source_files \| source_file \| double_writes` |
| `binlog_metadata` | `entity` | `stats \| environment` |
| `binlog_search` | `query` | MSBuild structured log viewer DSL |

---

## ✅ Previously Proposed — Now Covered

### A: Import Chain Analysis
**Now exposed via:** `binlog_evaluation` entity=`imports` (full tree, path-filtered) and entity=`find_import` (cross-evaluation search by file path).

### B: Property Reassignment Tracking
**Now exposed via:** `binlog_evaluation` entity=`reassignments` (chronological assignment history for a given property name within an evaluation).

### C: Project Reference / Dependency Graph
**Now exposed via:** `binlog_structure` entity=`project_references` (full dependency graph with incoming/outgoing references) and `binlog_performance` scope=`critical_path` (longest chain through the project reference graph).

### D: Target Dependency Graph
**Now exposed via:** `binlog_structure` entity=`target_graph` (BeforeTargets, AfterTargets, DependsOnTargets relationships per evaluation, optionally focused on one target).

### E: Environment Variables
**Now exposed via:** `binlog_metadata` entity=`environment` (all build environment variables with name-filter and pagination).

---

## Remaining Gaps

---

## Category F: File Copy Tracking (MEDIUM IMPACT)

**Data source:** `FileCopyMap` (in `Analyzers/FileCopyMap.cs`)

`FileCopyMap` tracks all `CopyTask` operations, building a map of source→destination file copies
with full project/target/task context. Each `FileData` node has `Incoming` and `Outgoing` lists
of `FileCopyInfo` objects. Directories are tracked via `DirectoryData` hierarchy. Note that
`binlog_artifacts` entity=`double_writes` already surfaces *conflicts*, but not the full copy map.

**Why it matters:** Understanding which files are copied where, diagnosing output directory
assembly conflicts, tracking file provenance, and verifying deployment correctness.

**Key types:**
- `FileCopyInfo` — `FileCopyOperation`, `Task`, `Target`, `Project`
- `FileData` — `Name`, `FilePath`, `Incoming[]`, `Outgoing[]`
- `DirectoryData` — `Name`, `Parent`, `Files[]`

### Proposed Addition

Add `file_copies` to `binlog_artifacts` entity routing:

| Entity | Description |
|--------|-------------|
| `file_copies` | Search for file copies by source or destination path substring. Return source, destination, project, target, task context. Paginated. |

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

### Proposed Addition

Add `assembly_references` to `binlog_artifacts` entity routing:

| Entity | Description |
|--------|-------------|
| `assembly_references` | Return resolved assembly references optionally filtered by project. Include used/unused search path locations and total RAR time. |

---

## Category H: Build Messages (LOW-MEDIUM IMPACT)

**Data source:** `Message` nodes throughout the build tree

Errors and warnings are surfaced through `binlog_diagnostics`, but regular build messages
(High/Normal/Low importance) are only accessible via `binlog_search` with `$message`. There is no
dedicated, filtered, paginated interface for browsing messages by importance level.

**Why it matters:** Normal importance messages often contain critical diagnostic info (RAR results,
NuGet restore details, SDK resolution). Low importance messages contain detailed traces. High
importance messages are user-facing output. All are invisible without a freeform DSL query.

**Key types:**
- `Message` — `Text`, `IsLowRelevance`
- `TimedMessage` — `Timestamp`
- `MessageWithLocation` — `FilePath`, `Line`

### Proposed Addition

Extend `binlog_diagnostics` with a `messages` severity value:

| Severity | Description |
|----------|-------------|
| `messages` | Return build messages filtered by importance (`high \| normal \| low`), project path, target name, or text pattern. Paginated. |

---

## Category I: Multi-Targeting Analysis (LOW-MEDIUM IMPACT)

**Data source:** `Project.TargetFramework`, `ProjectEvaluation.TargetFramework`

Both `Project` and `ProjectEvaluation` have `TargetFramework` properties. The existing
`binlog_structure` entity=`projects` and `binlog_performance` scope=`projects` return individual
invocations but do not aggregate or compare across TFMs for the same logical project.

**Why it matters:** In multi-targeted builds (e.g., `net8.0;net472`), comparing build times,
warnings, and behavior across TFMs surfaces TFM-specific issues. A target that takes 5× longer
on `net472` than `net8.0` is a concrete, actionable finding.

### Proposed Addition

Add `target_frameworks` to `binlog_structure` entity routing:

| Entity | Description |
|--------|-------------|
| `target_frameworks` | For a given project path, list all TFM-specific invocations with per-TFM build time, error count, warning count, and top targets by duration. |

---

## Category J: Additional Prompts (MEDIUM IMPACT)

Currently we have 2 prompts (`initial_build_analysis`, `compare_binlogs`). All the underlying
data for three more high-value workflows is now available through the new capability tools.

### Proposed Prompts

| Prompt | Workflow |
|--------|----------|
| `diagnose_build_failure` | Open → errors/warnings → trace to project/target/task → check imports → check property reassignments → identify root cause |
| `trace_property_value` | Open → evaluation list → `build_properties` to find property name → `reassignments` for each eval → `imports` to trace through import chain → explain final value |
| `optimize_build_performance` | Open → performance projects/targets/tasks → timeline → critical path → RAR costs (category G) → file copy overhead (category F) → recommendations |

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

### Proposed Addition

Add `cpp_analysis` to `binlog_artifacts` entity routing:

| Entity | Description |
|--------|-------------|
| `cpp_analysis` | For C++ builds, return per-project CL frontend/backend times, linker phase breakdown, Lib time, and MultiToolTask batch analysis. |

---

## Summary

| # | Category | Impact | Data Source | Status |
|---|----------|--------|-------------|--------|
| A | Import Chain | HIGH | `ImportsFolder`, `Import`, `NoImport` | ✅ `binlog_evaluation` imports/find_import |
| B | Property Reassignment | HIGH | `PropertyReassignmentFolder` | ✅ `binlog_evaluation` reassignments |
| C | Project Dependency Graph | HIGH | `ProjectReferenceGraph` | ✅ `binlog_structure` project_references + `binlog_performance` critical_path |
| D | Target Dependency Graph | MED-HIGH | `TargetGraphManager` | ✅ `binlog_structure` target_graph |
| E | Environment Variables | MEDIUM | `Build.EnvironmentFolder` | ✅ `binlog_metadata` environment |
| F | File Copy Tracking | MEDIUM | `FileCopyMap` | ❌ Not exposed |
| G | Assembly References | MEDIUM | `ResolveAssemblyReferenceAnalyzer` | ❌ Not exposed |
| H | Build Messages | LOW-MED | `Message` nodes | ⚠️ Only via `binlog_search` DSL |
| I | Multi-TFM Comparison | LOW-MED | `Project.TargetFramework` | ❌ Not aggregated |
| J | Additional Prompts | MEDIUM | All underlying tools exist | ⚠️ 2 of 5 prompts |
| K | C++ Analysis | NICHE | `CppAnalyzer` | ❌ Not exposed |

### Recommended Implementation Order

All remaining items fit within the existing 8-tool surface as new entity/scope/severity values —
no new top-level tools are needed.

1. **Phase 1 (F+G):** Add `file_copies` and `assembly_references` to `binlog_artifacts` — covers
   the remaining build I/O and dependency analysis gaps. Together they also unlock the
   `optimize_build_performance` prompt.

2. **Phase 2 (H):** Add `messages` severity to `binlog_diagnostics` — surfaces the last major
   data category currently hidden behind DSL-only access.

3. **Phase 3 (J):** Add 3 new prompts (`diagnose_build_failure`, `trace_property_value`,
   `optimize_build_performance`) — leverages all capabilities now available.

4. **Phase 4 (I):** Add `target_frameworks` to `binlog_structure` — useful for multi-targeted
   solutions; lower priority since individual invocations are already accessible.

5. **Phase 5 (K):** Add `cpp_analysis` to `binlog_artifacts` — niche but complete.

**Total new entity/scope values proposed:** 5 additions across existing tools + 3 prompts
