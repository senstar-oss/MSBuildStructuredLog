---
name: compare-binlogs
description: Compare two MSBuild binary logs (.binlog) — baseline vs. candidate — to identify build time regressions, new errors/warnings, or changed properties/targets using the binlog-server MCP tools. Use when the user wants to diff two builds or investigate why a build got slower.
---

# Compare Two MSBuild Binary Logs

Use the `binlog-server` MCP tools to produce a structured regression report between a **baseline** `.binlog` and a **comparison** `.binlog`.

## Workflow

1. **Open both logs:** Call `binlog_session` (`action: "open"`) on both `baseline` and `comparison` paths (in parallel).
2. **Collect high-level metrics** for both logs:
   - `binlog_metadata` (`entity: "stats"`)
   - `binlog_diagnostics` (`severity: "all"`)
   - `binlog_performance` (`scope: "projects"`, `topN: 30`)
   - `binlog_performance` (`scope: "targets"`, `topN: 20`)
   - `binlog_performance` (`scope: "analyzers"`, `topN: 15`) when C# compilation regressed
3. **Drill into regressions:**
   - For the top regressed project(s), compare `binlog_performance` (`scope: "project_target_times"`) and `binlog_evaluation` (`properties_global` / `reassignments`) between both logs to see *why* it slowed down (e.g., disabled incremental build, new analyzer, changed build flags, cache miss, or double-write).
4. **Close both sessions** with `binlog_session` (`action: "close"`) when done.

## Report Format

1. **Summary table:**

   | Metric | Baseline | Comparison | Delta |
   | --- | --- | --- | --- |
   | Result | | | |
   | Total duration | | | |
   | Errors / Warnings | | | |
   | Projects built | | | |

2. **Top regressions & improvements** (by exclusive project time and target time).
3. **New or resolved diagnostics** (if any).
4. **Root cause & actionable recommendations.**
