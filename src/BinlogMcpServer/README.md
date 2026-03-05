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
      "version": "1.0.37"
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

The server exposes 8 capability-driven tools for binlog analysis:

### Session Management

| Tool | Description |
|------|-------------|
| `binlog_session` | Manages binlog lifecycle. Actions: `open` (load & cache a binlog), `close` (free memory), `list` (show loaded files), `redact` (write a secrets-redacted copy). |

### Search

| Tool | Description |
|------|-------------|
| `binlog_search` | Searches the build tree using the structured log viewer query syntax. Supports type filters (`$error`, `$warning`, `$message`, `$task`, `$target`, `$project`), hierarchical queries (`under()`, `notunder()`, `project()`), name/value filters (`name=`, `value=`), time constraints (`start<`, `start>`, `end<`, `end>`), duration (`$time`), and more. |

### Diagnostics

| Tool | Description |
|------|-------------|
| `binlog_diagnostics` | Returns build diagnostics. Use `severity=all`, `severity=errors`, or `severity=warnings`. Supports filtering by diagnostic code and project path. |

### Build Structure

| Tool | Description |
|------|-------------|
| `binlog_structure` | Navigates build structure. Entities: `projects`, `targets`, `tasks`, `tree`, `project_references`, `target_graph`, `target_info`, `task_info`, `tasks_in_target`. |

### Evaluation & Properties

| Tool | Description |
|------|-------------|
| `binlog_evaluation` | Queries MSBuild evaluation data. Entities: `list`, `properties`, `properties_global`, `items`, `imports`, `find_import`, `build_properties`, `reassignments`. |

### Performance

| Tool | Description |
|------|-------------|
| `binlog_performance` | Analyzes build performance. Scopes: `projects`, `targets`, `tasks`, `analyzers`, `task_analyzers`, `timeline`, `critical_path`, `project_build_time`, `project_target_times`, `target_executions`. |

### Artifacts & Outputs

| Tool | Description |
|------|-------------|
| `binlog_artifacts` | Queries build artifacts. Entities: `compiler_invocations`, `nuget`, `tools`, `source_files`, `source_file`, `double_writes`. |

### Metadata

| Tool | Description |
|------|-------------|
| `binlog_metadata` | Returns binlog or environment metadata. Entities: `stats` (file size, record counts, compression), `environment` (build environment variables). |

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

Binlogs are parsed once on `binlog_session` (`action=open`) and cached in memory for fast subsequent queries using `BinlogSessionManager`.
