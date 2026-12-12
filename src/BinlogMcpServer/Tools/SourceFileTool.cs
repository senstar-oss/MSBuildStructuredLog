using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;

namespace BinlogMcpServer.Tools;

public static class SourceFileTool
{
    public const int DefaultReadWindow = 500;
    public const int MaxReadWindow = 5000;
    private const int DefaultSearchMaxResults = 200;
    private const int MaxSearchResults = 5000;
    private const int DefaultSearchMaxPerFile = 20;
    private const int MaxContextLines = 20;
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);

    [McpServerTool, Description("Retrieves a line-windowed slice of a source file embedded in the binlog archive. Supports exact path or unique suffix matching. Use binlog_list_source_files to discover available files first.")]
    public static string binlog_get_source_file(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The path or unique suffix of the embedded source file to retrieve")] string filePath,
        [Description("First line to return (1-based, inclusive). Default: 1.")] int? startLine = null,
        [Description("Last line to return (1-based, inclusive). Default: startLine + 499. Capped at 5000 lines per call.")] int? endLine = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return JsonHelper.Serialize(new ErrorResult("filePath is required."));
        }

        var data = sessions.GetData(path);
        if (!TryResolveEmbeddedFile(data, filePath, out var resolvedPath, out var sourceText, out var resolveError))
        {
            return JsonHelper.Serialize(new ErrorResult(resolveError!));
        }

        if (!TrySliceLines(sourceText!, startLine, endLine, out var slice, out var sliceError))
        {
            return JsonHelper.Serialize(new ErrorResult(sliceError!));
        }

        return JsonHelper.Serialize(new SourceFileContent(
            FilePath: resolvedPath,
            TotalLines: slice.TotalLines,
            StartLine: slice.StartLine,
            EndLine: slice.EndLine,
            Truncated: slice.Truncated,
            Content: slice.Content
        ));
    }

    [McpServerTool, Description("Searches text across embedded source files in the binlog (ripgrep-style, grouped by file). Supports plain substring, /regex/, and \"quoted\" case-sensitive literal queries.")]
    public static string binlog_search_source_files(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Search query: plain text = substring, /regex/ = regex, \"quoted\" = case-sensitive literal")] string query,
        [Description("Optional case-insensitive substring filter on embedded file path")] string? pathFilter = null,
        [Description("Case-insensitive matching for substring/regex queries (default: true; ignored for quoted literals)")] bool ignoreCase = true,
        [Description("Number of context lines before/after each match (0..20, default: 0)")] int contextLines = 0,
        [Description("Maximum total matches to return (default: 200, max: 5000)")] int maxResults = DefaultSearchMaxResults,
        [Description("Maximum matches per file (default: 20)")] int maxResultsPerFile = DefaultSearchMaxPerFile,
        [Description("Number of leading matches to skip for pagination (default: 0)")] int skip = 0)
    {
        if (string.IsNullOrEmpty(query))
        {
            return JsonHelper.Serialize(new ErrorResult("query is required."));
        }

        if (!TryParseQuery(query, ignoreCase, out var matcher, out var queryError))
        {
            return JsonHelper.Serialize(new ErrorResult(queryError!));
        }

        int offset = Math.Max(skip, 0);
        int take = Math.Clamp(maxResults, 1, MaxSearchResults);
        int perFile = Math.Max(maxResultsPerFile, 1);
        int context = Math.Clamp(contextLines, 0, MaxContextLines);

        var data = sessions.GetData(path);
        var allFiles = GetEmbeddedFiles(data);
        if (allFiles.Count == 0)
        {
            return JsonHelper.Serialize(new SourceFileSearchResult(
                Query: query,
                TotalMatches: 0,
                MatchedFileCount: 0,
                ReturnedMatches: 0,
                Truncated: false,
                Files: Array.Empty<SourceFileSearchFileMatches>()));
        }

        IEnumerable<KeyValuePair<string, SourceText>> candidates = allFiles;
        if (!string.IsNullOrEmpty(pathFilter))
        {
            string normalizedFilter = NormalizePathForLookup(pathFilter);
            candidates = candidates.Where(kvp =>
                NormalizePathForLookup(kvp.Key).Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = candidates
            .OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var perFileMatches = new List<(string FullPath, List<int> LineIndices, SourceText Text)>();
        int totalMatches = 0;

        try
        {
            foreach (var kvp in ordered)
            {
                var text = kvp.Value;
                if (text == null)
                {
                    continue;
                }

                var hits = new List<int>();
                int lineCount = text.Lines.Count;
                for (int i = 0; i < lineCount; i++)
                {
                    string lineText = text.GetLineText(i);
                    if (matcher!(lineText))
                    {
                        hits.Add(i);
                        if (hits.Count >= perFile)
                        {
                            break;
                        }
                    }
                }

                if (hits.Count > 0)
                {
                    perFileMatches.Add((kvp.Key, hits, text));
                    totalMatches += hits.Count;
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return JsonHelper.Serialize(new ErrorResult(
                $"Regex query '{query}' timed out after {RegexTimeout.TotalSeconds:0} seconds. Simplify the pattern or narrow pathFilter."));
        }

        var flat = new List<(int FileIdx, int LineIdx)>(totalMatches);
        for (int f = 0; f < perFileMatches.Count; f++)
        {
            foreach (var li in perFileMatches[f].LineIndices)
            {
                flat.Add((f, li));
            }
        }

        var page = flat.Skip(offset).Take(take).ToArray();
        bool truncated = offset + page.Length < totalMatches;

        var groupedFiles = new List<SourceFileSearchFileMatches>();
        for (int pageIndex = 0; pageIndex < page.Length;)
        {
            int fileIdx = page[pageIndex].FileIdx;
            var fileEntry = perFileMatches[fileIdx];
            int totalLines = fileEntry.Text.Lines.Count;

            var hitLines = new HashSet<int>();
            var ranges = new List<(int Start, int End)>();
            while (pageIndex < page.Length && page[pageIndex].FileIdx == fileIdx)
            {
                int lineIdx = page[pageIndex].LineIdx;
                hitLines.Add(lineIdx);
                ranges.Add((
                    Math.Max(0, lineIdx - context),
                    Math.Min(totalLines - 1, lineIdx + context)));
                pageIndex++;
            }

            ranges.Sort((left, right) => left.Start != right.Start
                ? left.Start.CompareTo(right.Start)
                : left.End.CompareTo(right.End));

            var merged = new List<(int Start, int End)>();
            foreach (var range in ranges)
            {
                if (merged.Count == 0 || range.Start > merged[^1].End + 1)
                {
                    merged.Add(range);
                }
                else if (range.End > merged[^1].End)
                {
                    merged[^1] = (merged[^1].Start, range.End);
                }
            }

            var lines = new List<SourceFileMatchLine>();
            foreach (var range in merged)
            {
                for (int i = range.Start; i <= range.End; i++)
                {
                    lines.Add(new SourceFileMatchLine(
                        LineNumber: i + 1,
                        IsContext: !hitLines.Contains(i),
                        Text: fileEntry.Text.GetLineText(i)));
                }
            }

            groupedFiles.Add(new SourceFileSearchFileMatches(
                FilePath: fileEntry.FullPath,
                Matches: lines.ToArray()));
        }

        return JsonHelper.Serialize(new SourceFileSearchResult(
            Query: query,
            TotalMatches: totalMatches,
            MatchedFileCount: perFileMatches.Count,
            ReturnedMatches: page.Length,
            Truncated: truncated,
            Files: groupedFiles.ToArray()));
    }

    [McpServerTool, Description("Lists all source files embedded in the binlog archive (project files, targets, props, etc.). Results are paginated.")]
    public static string binlog_list_source_files(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional filename filter (case-insensitive substring match)")] string? filter = null,
        [Description("Maximum number of results to return (default: 500)")] int maxResults = 500,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var sourceFiles = build.SourceFiles;

        if (sourceFiles == null || sourceFiles.Count == 0)
        {
            return JsonHelper.Serialize(new SourceFileListResult(TotalCount: 0, Count: 0, Truncated: false, Files: Array.Empty<string?>()));
        }

        IEnumerable<ArchiveFile> files = sourceFiles;
        if (!string.IsNullOrEmpty(filter))
        {
            files = sourceFiles.Where(f => f.FullPath != null && f.FullPath.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        var all = files.Select(f => f.FullPath).Where(p => p != null).ToArray();
        var totalCount = all.Length;
        var result = all.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new SourceFileListResult(
            TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, Files: result));
    }

    internal readonly record struct LineSlice(int TotalLines, int StartLine, int EndLine, bool Truncated, string Content);

    internal static bool TrySliceLines(
        SourceText text,
        int? startLine,
        int? endLine,
        out LineSlice slice,
        out string? error)
    {
        int total = text.Lines.Count;
        if (total == 0)
        {
            slice = new LineSlice(0, 0, 0, false, string.Empty);
            error = null;
            return true;
        }

        int start = Math.Max(startLine ?? 1, 1);
        if (start > total)
        {
            slice = default;
            error = $"startLine {start} is past end of file (totalLines={total}).";
            return false;
        }

        int end = endLine ?? (start + DefaultReadWindow - 1);
        if (end < start)
        {
            end = start;
        }

        int maxEnd = start + MaxReadWindow - 1;
        if (end > maxEnd)
        {
            end = maxEnd;
        }

        if (end > total)
        {
            end = total;
        }

        var sb = new StringBuilder();
        for (int i = start; i <= end; i++)
        {
            if (i > start)
            {
                sb.Append('\n');
            }
            sb.Append(text.GetLineText(i - 1));
        }

        slice = new LineSlice(
            TotalLines: total,
            StartLine: start,
            EndLine: end,
            Truncated: end < total,
            Content: sb.ToString());
        error = null;
        return true;
    }

    internal static IReadOnlyDictionary<string, SourceText> GetEmbeddedFiles(BinlogData data)
    {
        var archiveFiles = data.PreprocessedFileManager?.SourceFileResolver?.ArchiveFile?.Files;
        if (archiveFiles != null && archiveFiles.Count > 0)
        {
            return archiveFiles;
        }

        var sourceFiles = data.Build.SourceFiles;
        if (sourceFiles == null || sourceFiles.Count == 0)
        {
            return new Dictionary<string, SourceText>(0);
        }

        var dict = new Dictionary<string, SourceText>(sourceFiles.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var file in sourceFiles)
        {
            if (!string.IsNullOrEmpty(file.FullPath))
            {
                dict[file.FullPath] = new SourceText(file.Text ?? string.Empty);
            }
        }

        return dict;
    }

    internal static bool TryResolveEmbeddedFile(
        BinlogData data,
        string filePath,
        out string? resolvedPath,
        out SourceText? sourceText,
        out string? error)
    {
        var files = GetEmbeddedFiles(data);
        if (files.Count == 0)
        {
            resolvedPath = null;
            sourceText = null;
            error = "No embedded source files in this binlog.";
            return false;
        }

        // 1) Exact match after archive path normalization
        string normalizedArchive = ArchiveFile.CalculateArchivePath(filePath);
        if (files.TryGetValue(normalizedArchive, out var exact))
        {
            resolvedPath = normalizedArchive;
            sourceText = exact;
            error = null;
            return true;
        }

        // 2) Exact path match (normalizing '/' vs '\') or path-boundary suffix match (case-insensitive)
        string lookupTarget = NormalizePathForLookup(filePath);
        var suffixMatches = new List<string>();
        foreach (var key in files.Keys)
        {
            string lookupKey = NormalizePathForLookup(key);
            if (lookupKey.Equals(lookupTarget, StringComparison.OrdinalIgnoreCase))
            {
                resolvedPath = key;
                sourceText = files[key];
                error = null;
                return true;
            }

            bool isSuffixMatch = lookupTarget.StartsWith('/')
                ? lookupKey.EndsWith(lookupTarget, StringComparison.OrdinalIgnoreCase)
                : lookupKey.Length > lookupTarget.Length &&
                  lookupKey.EndsWith(lookupTarget, StringComparison.OrdinalIgnoreCase) &&
                  lookupKey[lookupKey.Length - lookupTarget.Length - 1] == '/';

            if (isSuffixMatch)
            {
                suffixMatches.Add(key);
            }
        }

        if (suffixMatches.Count == 1)
        {
            var match = suffixMatches[0];
            resolvedPath = match;
            sourceText = files[match];
            error = null;
            return true;
        }

        if (suffixMatches.Count > 1)
        {
            var sorted = suffixMatches.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).Take(20).ToArray();
            var sb = new StringBuilder();
            sb.Append('\'').Append(filePath).Append("' is an ambiguous suffix matching ")
              .Append(suffixMatches.Count).AppendLine(" embedded files (showing up to 20). Pass a longer/more specific path:");
            foreach (var candidate in sorted)
            {
                sb.Append("  ").AppendLine(candidate);
            }

            resolvedPath = null;
            sourceText = null;
            error = sb.ToString().TrimEnd();
            return false;
        }

        // 3) Last resort: substring match
        var containsMatches = files.Keys
            .Where(k => NormalizePathForLookup(k).Contains(lookupTarget, StringComparison.OrdinalIgnoreCase))
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (containsMatches.Length == 1)
        {
            var match = containsMatches[0];
            resolvedPath = match;
            sourceText = files[match];
            error = null;
            return true;
        }

        if (containsMatches.Length > 1)
        {
            var sb = new StringBuilder();
            sb.Append('\'').Append(filePath).Append("' matches ")
              .Append(containsMatches.Length).AppendLine(" embedded files (showing up to 20). Pass a longer/more specific path:");
            foreach (var candidate in containsMatches.Take(20))
            {
                sb.Append("  ").AppendLine(candidate);
            }

            resolvedPath = null;
            sourceText = null;
            error = sb.ToString().TrimEnd();
            return false;
        }

        resolvedPath = null;
        sourceText = null;
        error = $"No embedded source file matches '{filePath}'. Use entity='source_files' to discover available paths.";
        return false;
    }

    private static string NormalizePathForLookup(string path) => path.Replace('\\', '/');

    private static bool TryParseQuery(
        string query,
        bool ignoreCase,
        out Func<string, bool>? matcher,
        out string? error)
    {
        // /regex/
        if (query.Length >= 2 && query[0] == '/' && query[^1] == '/')
        {
            var pattern = query.Substring(1, query.Length - 2);
            var options = RegexOptions.CultureInvariant;
            if (ignoreCase)
            {
                options |= RegexOptions.IgnoreCase;
            }

            try
            {
                var regex = new Regex(pattern, options, RegexTimeout);
                matcher = line => regex.IsMatch(line);
                error = null;
                return true;
            }
            catch (ArgumentException ex)
            {
                matcher = null;
                error = $"Invalid regex '/{pattern}/': {ex.Message}";
                return false;
            }
        }

        // "quoted" case-sensitive literal
        if (query.Length >= 2 && query[0] == '"' && query[^1] == '"')
        {
            var literal = query.Substring(1, query.Length - 2);
            matcher = line => line.Contains(literal, StringComparison.Ordinal);
            error = null;
            return true;
        }

        // plain substring
        var cmp = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        matcher = line => line.IndexOf(query, cmp) >= 0;
        error = null;
        return true;
    }
}
