namespace BinlogMcpServer.Models;

// Generic wrapper for tool results
public record ErrorResult(string Error);

// OpenBinlogTool
public record BuildSummary(
    bool Succeeded, string? Duration, DateTime StartTime, DateTime EndTime,
    string? MsbuildVersion, int ProjectCount, int ErrorCount, int WarningCount,
    string? LogFilePath, int FileFormatVersion, bool HasSourceFiles);

// ProjectsTool
public record ProjectListResult(int TotalCount, int Count, bool Truncated, ProjectInfo[] Projects);
public record ProjectInfo(
    string? Name, string? ProjectFile, string? Duration,
    string StartTime, string EndTime, int NodeId, int Index, int TargetCount);

// TargetsTool
public record TargetListResult(string? ProjectName, int TotalCount, int Count, bool Truncated, TargetInfo[] Targets);
public record TargetInfo(
    string? Name, bool Succeeded, bool Skipped, string? Duration,
    string StartTime, string EndTime, string? ParentTarget, string? DependsOnTargets,
    string? SourceFile, int Index, int TaskCount);

// TasksTool — binlog_get_tasks
public record TaskListResult(int TotalCount, int Count, bool Truncated, TaskSummary[] Tasks);
public record TaskSummary(
    string? Name, string? FromAssembly, string? Duration,
    string StartTime, string EndTime, string? SourceFile,
    int? LineNumber, int Index, string? Project, string? Target);

// TasksTool — binlog_search_tasks
public record TaskSearchResult(string TaskName, int TotalExecutions, TaskSearchEntry[] Results);
public record TaskSearchEntry(
    string? Name, string? ProjectName, string? ProjectFile, int ProjectIndex,
    string? TargetName, int TargetIndex, int TaskIndex,
    double DurationMs, string? DurationText);

// ErrorsAndWarningsTool
public record DiagnosticListResult(int TotalCount, int Count, bool Truncated, DiagnosticInfo[] Items);
public record DiagnosticInfo(
    string? Code, string? File, int LineNumber, int ColumnNumber,
    string? Message, string? ProjectFile);

// DiagnosticsTool (unified)
public record UnifiedDiagnosticsResult(
    int TotalErrors, int TotalWarnings, int ReturnedCount, bool Truncated,
    UnifiedDiagnosticInfo[] Diagnostics);
public record UnifiedDiagnosticInfo(
    string Severity, string? Code, string? File, int LineNumber,
    int ColumnNumber, string? Message, string? ProjectFile);

// SearchTool
public record SearchResult(int Count, string Query, SearchResultEntry[] Results);
public record SearchResultEntry(
    string? Type, string? Text, string[]? ParentChain,
    string? Duration, string? StartTime, string? EndTime);

// SourceFileTool
public record SourceFileContent(string? FilePath, string? Content);
public record SourceFileListResult(int TotalCount, int Count, bool Truncated, string?[] Files);

// StatsTool
public record BinlogStats(
    long FileSize, long FileSizeKB, long UncompressedStreamSize,
    long RecordCount, long StringCount, long StringTotalSize, long StringLargest,
    long BlobCount, long BlobTotalSize, long BlobLargest,
    long NameValueListCount, long NameValueListTotalSize);

// CompilerInvocationsTool
public record CompilerInvocationsResult(int TotalCount, int Count, bool Truncated, CompilerInvocationInfo[] Invocations);
public record CompilerInvocationInfo(string? Language, string? ProjectFilePath, string? CommandLineArguments);

// DoubleWritesTool
public record DoubleWritesResult(int TotalCount, int Count, bool Truncated, DoubleWriteEntry[] DoubleWrites);
public record DoubleWriteEntry(string Destination, string[] Sources);

// PropertiesTool
public record PropertyListResult(int TotalCount, int Count, bool Truncated, PropertyEntry[] Properties);
public record PropertyEntry(string Name, string[] Values);

// NuGetPackagesTool
public record NuGetPackagesResult(int TotalCount, int Count, bool Truncated, string[] Packages);

// RedactTool
public record RedactResult(string InputPath, string OutputPath, long InputSizeKB, long OutputSizeKB, int TokensRedacted);

// TimelineTool
public record TimelineResult(int LaneCount, int TotalBlocks, bool Truncated, TimelineLane[] Lanes);
public record TimelineLane(int NodeId, int BlockCount, TimelineBlock[] Blocks);
public record TimelineBlock(
    string? Type, string? Text, string StartTime, string EndTime,
    double DurationMs, int Index, bool HasError);

// ExpensiveTargetsTool
public record ExpensiveTargetsResult(int Count, ExpensiveTargetInfo[] Targets);
public record ExpensiveTargetInfo(
    string? Name, int ExecutionCount, int SkipCount,
    double TotalInclusiveMs, double TotalExclusiveMs, double AvgExclusiveMs);

// ExpensiveProjectsTool
public record ExpensiveProjectsResult(int Count, ExpensiveProjectInfo[] Projects);
public record ExpensiveProjectInfo(
    string? Name, string? ProjectFile, int Index,
    double InclusiveMs, double ExclusiveMs, int TargetCount);

// ProjectBuildTimeTool
public record ProjectBuildTimeResult(
    string? Name, string? ProjectFile, int Index,
    double InclusiveMs, double ExclusiveMs, int TargetCount, string? Duration);

// ProjectTargetTimesTool
public record ProjectTargetTimesResult(string? ProjectName, string? ProjectFile, int TotalCount, int Count, bool Truncated, ProjectTargetTimeInfo[] Targets);
public record ProjectTargetTimeInfo(
    string? Name, int Index, double InclusiveMs, double ExclusiveMs,
    bool Succeeded, bool Skipped, int TaskCount);

// ExpensiveTasksTool
public record ExpensiveTasksResult(int Count, ExpensiveTaskInfo[] Tasks);
public record ExpensiveTaskInfo(
    string? Name, int ExecutionCount, double TotalMs,
    double AvgMs, double MinMs, double MaxMs);

// EvaluationTool
public record EvaluationListResult(int TotalCount, int Count, bool Truncated, EvaluationInfo[] Evaluations);
public record EvaluationInfo(
    int Id, string? ProjectFile, double DurationMs,
    string? Name, string? TargetFramework, string? Configuration,
    string? Platform, int Index);

public record EvaluationGlobalPropertiesResult(
    int EvaluationIndex, string? ProjectFile, int Count,
    Dictionary<string, string> Properties);

public record EvaluationPropertiesResult(
    int EvaluationIndex, string? ProjectFile, int Count,
    Dictionary<string, string> Properties);

public record EvaluationItemsResult(int EvaluationIndex, string? ProjectFile, EvaluationItemType[] ItemTypes);
public record EvaluationItemType(string? ItemType, int Count, bool Truncated, EvaluationItem[] Items);
public record EvaluationItem(string? Name, Dictionary<string, string>? Metadata);

// AnalyzerTool
public record AnalyzerAggregateResult(AnalyzerAggregateInfo[] Analyzers, AnalyzerAggregateInfo[] Generators);
public record AnalyzerAggregateInfo(
    string Name, int ExecutionCount, double TotalSeconds,
    double AvgSeconds, double MinSeconds, double MaxSeconds);

// TargetInfoTool
public record TargetDetailResult(
    string? Name, bool Succeeded, bool Skipped, string? Duration,
    string StartTime, string EndTime, string? SourceFile,
    string? ParentTarget, string? DependsOnTargets, int Index,
    string? ProjectName, int ProjectIndex,
    ChildTypeSummary[] ChildrenSummary, TargetMessage[] Messages);
public record ChildTypeSummary(string Type, int Count);
public record TargetMessage(string? Text);

// SearchTargetsTool
public record SearchTargetResult(string TargetName, int ExecutionCount, SearchTargetEntry[] Results);
public record SearchTargetEntry(
    string? ProjectName, string? ProjectFile, int ProjectIndex, int TargetIndex,
    double InclusiveDurationMs, double ExclusiveDurationMs, bool Succeeded, bool Skipped);

// TaskInfoTool
public record TaskDetailResult(
    string? Name, string? FromAssembly, string? Duration,
    string StartTime, string EndTime, string? SourceFile, int? LineNumber,
    ParentRef? ParentProject, ParentRef? ParentTarget,
    NameValuePair[] Parameters, NameValuePair[] OutputItems, string[] Messages);
public record ParentRef(string? Name, int Index);
public record NameValuePair(string Name, string? Value);

public record TasksInTargetResult(string? TargetName, string? ProjectName, TaskInTargetInfo[] Tasks);
public record TaskInTargetInfo(string? Name, string? Duration, int Index, bool Succeeded);

// TreeNavigationTool
public record TreeNodeInfo(
    string? Type, string? Text, int? Index, string? Duration,
    string? StartTime, string? EndTime, int? NodeId,
    string? Name, string? SourceFile,
    string? Code, string? File, int? Line,
    int? ChildCount, TreeNodeInfo[]? Children);
