# BinlogMcpServer — AI Development Guide

## Architecture Overview

BinlogMcpServer is a **Model Context Protocol (MCP) server** that exposes MSBuild binary log (`.binlog`) analysis capabilities through MCP tools and prompts. It uses:

- **MCP SDK** (`ModelContextProtocol` NuGet package) for tool/prompt registration and stdio transport
- **Dependency Injection** via `Microsoft.Extensions.Hosting` — `BinlogSessionManager` is registered as a singleton
- **StructuredLogger** for parsing and navigating `.binlog` files

The server is launched as a console app that communicates over stdin/stdout using the MCP protocol.

## Project Structure

```
src/BinlogMcpServer/
├── Program.cs               # Host setup, DI, MCP server registration
├── BinlogSessionManager.cs  # Singleton managing open binlog sessions (caching)
├── JsonHelper.cs            # Shared JSON serialization options
├── Helpers/
│   └── TargetTimeCalculator.cs  # Exclusive duration calculation for targets
├── Tools/                   # MCP tools (one class per tool group)
│   ├── ProjectsTool.cs
│   ├── TargetsTool.cs
│   ├── TasksTool.cs
│   ├── ErrorsAndWarningsTool.cs
│   ├── DiagnosticsTool.cs
│   ├── SearchTool.cs
│   ├── SearchTargetsTool.cs
│   ├── TargetInfoTool.cs
│   ├── TaskInfoTool.cs
│   ├── SourceFileTool.cs
│   └── TreeNavigationTool.cs
├── Prompts/                 # MCP prompts (AI guidance templates)
│   └── BinlogPrompts.cs
└── CLAUDE.md                # This file
```

## Coding Conventions

### Tool Classes
- One static class per tool file in the `BinlogMcpServer.Tools` namespace
- Class attribute: `[McpServerToolType]`
- Method attribute: `[McpServerTool, Description("...")]`
- Methods are `public static string` returning `JsonHelper.Serialize(...)` results
- First parameter is `BinlogSessionManager sessions` (DI-injected)
- Other parameters use `[Description("...")]` for MCP parameter descriptions
- Method names match MCP tool names (e.g., `binlog_get_projects`)

### Prompt Classes
- Static classes in `BinlogMcpServer.Prompts` namespace
- Class attribute: `[McpServerPromptType]`
- Method attribute: `[McpServerPrompt(Name = "...", Title = "...")]`
- Return types: `string` (auto-wraps), `PromptMessage`, or `IEnumerable<PromptMessage>`
- Use `Role.User` / `Role.Assistant` for message roles
- Use `TextContentBlock` for content

### General
- Project uses `<ImplicitUsings>enable</ImplicitUsings>` — no need to import `System`, `System.Collections.Generic`, `System.Linq`, `System.Threading`, `System.IO`
- All serialization goes through `JsonHelper.Serialize<T>(value)`
- Error responses: return `JsonHelper.Serialize(new { error = "message" })`
- `BinlogSessionManager.OpenBuild(path)` returns a `Build` node (root of the tree)
- `BinlogSessionManager.GetData(path)` returns `BinlogData` with precomputed indexes

## Key StructuredLogger Types

| Type | Description |
|------|-------------|
| `Build` | Root node of the tree. Use `FindChildrenRecursive<T>()` and `FindDescendant(index)` |
| `Project` | A project invocation. Properties: `Name`, `ProjectFile`, `Duration`, `Index`, `NodeId` |
| `ProjectEvaluation` | MSBuild evaluation phase for a project |
| `Target` | A target execution. Properties: `Name`, `Succeeded`, `Skipped`, `Duration`, `ParentTarget`, `DependsOnTargets`, `SourceFilePath` |
| `Task` | A task execution. Properties: `Name`, `FromAssembly`, `Duration`, `SourceFilePath`, `LineNumber` |
| `Property` | A name-value pair. Properties: `Name`, `Value` |
| `Message` | A log message. Properties: `Text` |
| `Folder` | A grouping node (e.g., "Parameters", "OutputItems") |
| `Error` | Build error (extends `AbstractDiagnostic`) |
| `Warning` | Build warning (extends `AbstractDiagnostic`) |
| `AbstractDiagnostic` | Base for Error/Warning. Properties: `Code`, `File`, `LineNumber`, `ColumnNumber`, `Text`, `ProjectFile` |
| `NamedNode` | Base with `Name` property |
| `TimedNode` | Base with `Duration`, `StartTime`, `EndTime`, `DurationText` |
| `TreeNode` | Base with `Children` collection, `Index`, `GetNearestParent<T>()` |
| `BaseNode` | Root base. `TypeName`, `Index` |
| `ArchiveFile` | Embedded source file in the binlog |

## How to Add a New Tool

1. Create a new file in `Tools/` (e.g., `Tools/MyTool.cs`)
2. Use this template:

```csharp
using System.ComponentModel;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
// Add this alias if you use StructuredLogger's Task type:
// using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class MyTool
{
    [McpServerTool, Description("Description of what this tool does.")]
    public static string binlog_my_tool(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path)
    {
        var build = sessions.OpenBuild(path);
        // ... query the build tree ...
        return JsonHelper.Serialize(new { /* result */ });
    }
}
```

3. The tool is automatically discovered via `.WithToolsFromAssembly()` in `Program.cs`

## How to Add a New Prompt

1. Create or add to a file in `Prompts/` (e.g., `Prompts/MyPrompts.cs`)
2. Use this template:

```csharp
using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Prompts;

[McpServerPromptType]
public static class MyPrompts
{
    [McpServerPrompt(Name = "my_prompt", Title = "My Prompt Title")]
    public static IEnumerable<PromptMessage> MyPrompt(
        [Description("Parameter description")] string param1)
    {
        yield return new PromptMessage
        {
            Role = Role.User,
            Content = new TextContentBlock { Text = $"Instructions using {param1}" }
        };
    }
}
```

3. Prompts are automatically discovered via `.WithPromptsFromAssembly()` in `Program.cs`

## Build Command

```bash
cd src/BinlogMcpServer
dotnet build
```

## Anti-Patterns to Avoid

1. **Missing Task alias**: Any file referencing `Microsoft.Build.Logging.StructuredLogger.Task` MUST include:
   ```csharp
   using Task = Microsoft.Build.Logging.StructuredLogger.Task;
   ```
   Without this, `Task` resolves to `System.Threading.Tasks.Task` causing compile errors.

2. **Unchecked FindDescendant**: `build.FindDescendant(index)` returns `BaseNode?` — always null-check and type-check with pattern matching:
   ```csharp
   var node = build.FindDescendant(index);
   if (node is not Target target)
       return JsonHelper.Serialize(new { error = "..." });
   ```

3. **Using StructuredLogViewer.Core types**: This project only references `StructuredLogger` and `StructuredLogger.Utils`. Do NOT use types from `StructuredLogViewer.Core`.

4. **Forgetting DI parameter**: Tool methods must have `BinlogSessionManager sessions` as the first parameter for DI injection.

5. **Not using JsonHelper**: Always serialize responses via `JsonHelper.Serialize(...)` for consistent JSON output.
