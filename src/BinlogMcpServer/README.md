# BinlogMcpServer

An [MCP (Model Context Protocol)](https://modelcontextprotocol.io/) server that exposes MSBuild binary log (binlog) analysis capabilities to AI agents and LLM-based tools. It allows AI assistants to open, search, and analyze `.binlog` files produced by MSBuild.

## Building

Requires the .NET 8.0 SDK (or later).

```bash
cd src/BinlogMcpServer
dotnet build
```

Or from the repository root:

```bash
dotnet build src/BinlogMcpServer/BinlogMcpServer.csproj
```

## Installation

The MCP server uses **stdio** transport. There are several ways to install and configure it.

### From NuGet package (recommended)

The server is published as a .NET tool NuGet package with `PackageType=McpServer`. VS Code and other MCP clients can install it directly.

#### VS Code / GitHub Copilot

Add to your `.vscode/mcp.json` (or user settings):

```jsonc
{
  "servers": {
    "binlog": {
      "type": "nupkg",
      "package": "senstar.binlog.mcp",
      "version": "1.0.33"
    }
  }
}
```
0
#### Manual dotnet tool install

```bash
dotnet tool install -g senstar.binlog.mcp
```

Then configure your MCP client to use the installed tool:

```jsonc
{
  "servers": {
    "binlog": {
      "type": "stdio",
      "command": "binlog-mcp-server"
    }
  }
}
```

### From source

#### VS Code / GitHub Copilot

Add the following to your `.vscode/mcp.json` (or user settings):

```jsonc
{
  "servers": {
    "binlog": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["run", "--project", "src/BinlogMcpServer/BinlogMcpServer.csproj"]
    }
  }
}
```

A sample configuration file is included: [mcp.json](mcp.json).

#### Claude Desktop

Add to your `claude_desktop_config.json`:

```json
{
  "mcpServers": {
    "binlog": {
      "command": "dotnet",
      "args": ["run", "--project", "/path/to/src/BinlogMcpServer/BinlogMcpServer.csproj"]
    }
  }
}
```

#### Pre-built executable

You can also publish a self-contained executable and point to it directly:

```bash
dotnet publish src/BinlogMcpServer/BinlogMcpServer.csproj -c Release -o ./bin/BinlogMcpServer
```

Then use the path to `BinlogMcpServer.exe` (Windows) or `BinlogMcpServer` (Linux/macOS) as the command in your MCP configuration.

## Tools

The server exposes 20 tools for binlog analysis:

### Session Management

| Tool | Description |
|------|-------------|
| `binlog_open` | Opens and analyzes a binlog file. Returns a summary of the build including success/failure, duration, MSBuild version, project count, error count, and warning count. The binlog is cached for subsequent queries. |
| `binlog_close` | Closes a previously opened binlog and frees its memory. |
| `binlog_list_loaded` | Lists all currently loaded/cached binlog file paths. |

### Errors and Diagnostics

| Tool | Description |
|------|-------------|
| `binlog_get_errors` | Returns all build errors with file, line, column, code, message, and project file information. |
| `binlog_get_warnings` | Returns all build warnings with file, line, column, code, message, and project file information. |

### Search

| Tool | Description |
|------|-------------|
| `binlog_search` | Searches the build tree using the structured log viewer query syntax. Supports type filters (`$error`, `$warning`, `$message`, `$task`, `$target`, `$project`), hierarchical queries (`under()`, `notunder()`, `project()`), name/value filters (`name=`, `value=`), time constraints (`start<`, `start>`, `end<`, `end>`), duration (`$time`), and more. |

### Build Structure

| Tool | Description |
|------|-------------|
| `binlog_get_projects` | Lists all projects with name, file path, success status, duration, entry targets, and tree index. |
| `binlog_get_targets` | Lists all targets for a specific project (by tree index). Returns target name, success, skipped status, duration, parent target, and tree index. |
| `binlog_get_tasks` | Lists all tasks in the build, optionally filtered by name. Returns task name, assembly, duration, source file, line number, and tree index. |
| `binlog_get_tree` | Gets a subtree of the build by node tree index. Use this to drill into any part of the build tree at a specified depth. |

### Properties and Packages

| Tool | Description |
|------|-------------|
| `binlog_list_properties` | Lists all MSBuild properties from project evaluations, optionally filtered by name. |
| `binlog_list_nuget_packages` | Lists all NuGet packages referenced in the build, extracted from embedded `project.assets.json` files. |

### Build Analysis

| Tool | Description |
|------|-------------|
| `binlog_double_writes` | Detects files written to by multiple sources during the build (indicating potential non-determinism). |
| `binlog_compiler_invocations` | Lists all C#/VB/F# compiler invocations including project file, language, and full command-line arguments. |
| `binlog_list_tools` | Lists external tools and executables invoked during the build (compilers, code generators, etc.). |
| `binlog_get_stats` | Returns binlog file statistics including file size, record count, record type breakdown, string count, and blob count. |
| `binlog_get_timeline` | Returns the parallel build timeline showing which targets/tasks executed on which MSBuild nodes and when. Useful for identifying bottlenecks. |

### Source Files

| Tool | Description |
|------|-------------|
| `binlog_list_source_files` | Lists all source files embedded in the binlog archive (project files, targets, props, etc.). |
| `binlog_get_source_file` | Retrieves the content of a source file embedded in the binlog archive. |

### Redaction

| Tool | Description |
|------|-------------|
| `binlog_redact` | Redacts secrets and sensitive data from a binlog file. Produces a new redacted binlog with auto-detection of common secret patterns. |

## Example Usage

Once configured, you can ask your AI assistant things like:

- *"Open `msbuild.binlog` and tell me what errors occurred"*
- *"What NuGet packages does this build use?"*
- *"Search for all tasks named `Csc` in the build"*
- *"Show me the build timeline to find bottlenecks"*
- *"Are there any double-writes in this build?"*
- *"What properties were set during the build?"*

## Architecture

The server is built with:

- [ModelContextProtocol](https://www.nuget.org/packages/ModelContextProtocol) 1.0.0 — C# MCP SDK
- [Microsoft.Extensions.Hosting](https://www.nuget.org/packages/Microsoft.Extensions.Hosting) — dependency injection and hosting
- **StructuredLogger** — MSBuild binlog parsing and analysis
- **StructuredLogger.Utils** — NuGet search and binlog redaction

Binlogs are parsed once on `binlog_open` and cached in memory for fast subsequent queries using `BinlogSessionManager`.
