# MCP Server Feature Gap Analysis

## Overview

This document catalogs features available in the MSBuildStructuredLog ObjectModel and Analyzers
that are **not yet exposed** through the MCP server. Each category includes the data source,
why it matters, and proposed new entity/scope values or tools.

Current state: **8 capability tools + 5 prompts** (as of v1.0.40).

The 8 tools and their routing keys:

| Tool | Routing | Values |
|------|---------|--------|
| `binlog_session` | `action` | `open \| close \| list \| redact` |
| `binlog_structure` | `entity` | `projects \| targets \| tasks \| tree \| project_references \| target_graph \| target_info \| task_info \| tasks_in_target \| target_frameworks` |
| `binlog_diagnostics` | `severity` | `all \| errors \| warnings` |
| `binlog_evaluation` | `entity` | `list \| properties_global \| properties \| items \| imports \| find_import \| build_properties \| reassignments` |
| `binlog_performance` | `scope` | `projects \| targets \| tasks \| analyzers \| task_analyzers \| timeline \| critical_path \| project_build_time \| project_target_times \| target_executions` |
| `binlog_artifacts` | `entity` | `compiler_invocations \| nuget \| tools \| source_files \| source_file \| double_writes \| file_copies \| assembly_references \| cpp_analysis` |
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

### F: File Copy Tracking
**Now exposed via:** `binlog_artifacts` entity=`file_copies` (all Copy task operations filtered by source or destination path, paginated).

### G: Assembly Reference Resolution
**Now exposed via:** `binlog_artifacts` entity=`assembly_references` (RAR duration, used/unused search paths, resolved assembly list with optional project filter).

### I: Multi-Targeting Analysis
**Now exposed via:** `binlog_structure` entity=`target_frameworks` (groups all TFM-specific project invocations by project file, with per-TFM build time, error count, warning count, and tree index).

### J: Additional Prompts
**Now exposed via:** Three new prompts added — `diagnose_build_failure` (error triage workflow), `trace_property_value` (full property assignment trace), and `optimize_build_performance` (comprehensive perf analysis workflow). Total prompt count is now 5.

### K: C++ Build Analysis
**Now exposed via:** `binlog_artifacts` entity=`cpp_analysis` (CppAnalyzer integration — per-task CL/Link/Lib timing summary with optional per-file breakdown when /Bt+ and /TIME flags are set).

---

### H: Build Messages
**Now exposed via:** `binlog_diagnostics` severity=`messages` — filtered by importance (`high|low|all`), text substring, project path, and target name. Paginated with skip. Returns `text`, `importance`, `projectFile`, `targetName`, `filePath`, `lineNumber`, `timestamp`.

---

## Remaining Gaps

None — all categories A–K are fully implemented.

---

## Category H: Build Messages (LOW-MEDIUM IMPACT) — ARCHIVED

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

## Summary

| # | Category | Impact | Data Source | Status |
|---|----------|--------|-------------|--------|
| A | Import Chain | HIGH | `ImportsFolder`, `Import`, `NoImport` | ✅ `binlog_evaluation` imports/find_import |
| B | Property Reassignment | HIGH | `PropertyReassignmentFolder` | ✅ `binlog_evaluation` reassignments |
| C | Project Dependency Graph | HIGH | `ProjectReferenceGraph` | ✅ `binlog_structure` project_references + `binlog_performance` critical_path |
| D | Target Dependency Graph | MED-HIGH | `TargetGraphManager` | ✅ `binlog_structure` target_graph |
| E | Environment Variables | MEDIUM | `Build.EnvironmentFolder` | ✅ `binlog_metadata` environment |
| F | File Copy Tracking | MEDIUM | `FileCopyMap` | ✅ `binlog_artifacts` entity=file_copies |
| G | Assembly References | MEDIUM | `ResolveAssemblyReferenceAnalyzer` | ✅ `binlog_artifacts` entity=assembly_references |
| H | Build Messages | LOW-MED | `Message` nodes | ✅ `binlog_diagnostics` severity=messages |
| I | Multi-TFM Comparison | LOW-MED | `Project.TargetFramework` | ✅ `binlog_structure` target_frameworks |
| J | Additional Prompts | MEDIUM | All underlying tools exist | ✅ 5 of 5 prompts |
| K | C++ Analysis | NICHE | `CppAnalyzer` | ✅ `binlog_artifacts` cpp_analysis |

### Recommended Implementation Order

All remaining items fit within the existing 8-tool surface as new entity/scope/severity values —
no new top-level tools are needed.

1. **Phase 1 (F+G):** ✅ Complete — `file_copies` and `assembly_references` added to `binlog_artifacts`.
   Together they also unlock the `optimize_build_performance` prompt.

2. **Phase 2 (H):** Add `messages` severity to `binlog_diagnostics` — surfaces the last major
   data category currently hidden behind DSL-only access.

3. **Phase 3 (J):** ✅ Complete — 3 new prompts added (`diagnose_build_failure`, `trace_property_value`,
   `optimize_build_performance`) — leverages all capabilities now available.

4. **Phase 4 (I):** ✅ Complete — `target_frameworks` added to `binlog_structure` — groups all TFM
   invocations per logical project file with per-TFM timing and diagnostic counts.

5. **Phase 5 (K):** ✅ Complete — `cpp_analysis` added to `binlog_artifacts` — CppAnalyzer integration
   surfaces CL/Link/Lib task timing with optional per-file detail.

**Total new entity/scope values proposed:** 5 additions across existing tools + 3 prompts
