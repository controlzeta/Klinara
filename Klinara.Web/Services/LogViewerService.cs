using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Klinara.Web.Services;

public enum LogEntryLevel
{
    Info,
    Warning,
    Error
}

public sealed record LogViewerFilter(DateOnly? FromDate, DateOnly? ToDate, LogEntryLevel? Level);

public sealed record LogViewerEntry(
    DateTimeOffset Timestamp,
    string Level,
    string CorrelationId,
    string SourceContext,
    string Message,
    string Exception);

public interface ILogViewerService
{
    Task<IReadOnlyList<LogViewerEntry>> GetEntriesAsync(LogViewerFilter filter, CancellationToken cancellationToken = default);
    Task<string> ExportAsync(LogViewerFilter filter, CancellationToken cancellationToken = default);
}

public sealed class LogViewerService : ILogViewerService
{
    private const int MaximumRangeDays = 31;
    private const int MaximumEntries = 1000;
    private const string FilePrefix = "klinara-";
    private static readonly Regex EntryPattern = new(
        @"^(?<timestamp>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2}) \[(?<level>INF|WRN|ERR|FTL)\] (?<correlation>\S+) (?<source>.+?) - (?<message>.*)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly string _logDirectory;

    public LogViewerService(string logDirectory)
    {
        _logDirectory = Path.GetFullPath(logDirectory);
    }

    public async Task<IReadOnlyList<LogViewerEntry>> GetEntriesAsync(
        LogViewerFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var (fromDate, toDate) = ValidateAndResolveRange(filter);
        if (filter.Level is not null && !Enum.IsDefined(filter.Level.Value))
            throw new ArgumentException("El nivel de log no es válido.", nameof(filter));

        if (!Directory.Exists(_logDirectory))
            return Array.Empty<LogViewerEntry>();

        var entries = new List<LogViewerEntry>();
        var files = Directory.EnumerateFiles(_logDirectory, $"{FilePrefix}*.log")
            .Select(path => new { Path = path, Date = GetFileDate(path) })
            .Where(file => file.Date.HasValue && file.Date.Value >= fromDate && file.Date.Value <= toDate)
            .OrderByDescending(file => file.Date)
            .ToArray();

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ParseFileAsync(file.Path, filter.Level, fromDate, toDate, entries, cancellationToken);
        }

        return entries
            .OrderByDescending(entry => entry.Timestamp)
            .Take(MaximumEntries)
            .ToArray();
    }

    public async Task<string> ExportAsync(LogViewerFilter filter, CancellationToken cancellationToken = default)
    {
        var entries = await GetEntriesAsync(filter, cancellationToken);
        var builder = new StringBuilder();
        foreach (var entry in entries)
        {
            builder.Append(entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture))
                .Append(" [").Append(entry.Level).Append("] ")
                .Append(entry.CorrelationId).Append(' ')
                .Append(entry.SourceContext).Append(" - ")
                .AppendLine(entry.Message);
            if (!string.IsNullOrWhiteSpace(entry.Exception))
                builder.AppendLine(entry.Exception);
        }

        return builder.ToString();
    }

    private static (DateOnly FromDate, DateOnly ToDate) ValidateAndResolveRange(LogViewerFilter filter)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var fromDate = filter.FromDate ?? today.AddDays(-(MaximumRangeDays - 1));
        var toDate = filter.ToDate ?? today;

        if (fromDate > toDate)
            throw new ArgumentException("La fecha inicial no puede ser posterior a la fecha final.", nameof(filter));
        if (toDate.DayNumber - fromDate.DayNumber >= MaximumRangeDays)
            throw new ArgumentException($"El rango máximo permitido es de {MaximumRangeDays} días.", nameof(filter));

        return (fromDate, toDate);
    }

    private static DateOnly? GetFileDate(string path)
    {
        var fileName = Path.GetFileNameWithoutExtension(path);
        if (!fileName.StartsWith(FilePrefix, StringComparison.OrdinalIgnoreCase))
            return null;

        return DateOnly.TryParseExact(fileName[FilePrefix.Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) ? date : null;
    }

    private static async Task ParseFileAsync(
        string path,
        LogEntryLevel? filterLevel,
        DateOnly fromDate,
        DateOnly toDate,
        List<LogViewerEntry> entries,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 4096, useAsync: true);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

        DateTimeOffset timestamp = default;
        string? level = null;
        string? correlationId = null;
        string? sourceContext = null;
        string? message = null;
        var exception = new StringBuilder();

        void CompleteEntry()
        {
            if (level is null || timestamp == default || timestamp.Date < fromDate.ToDateTime(TimeOnly.MinValue) || timestamp.Date > toDate.ToDateTime(TimeOnly.MaxValue))
                return;
            if (filterLevel.HasValue && !MatchesLevel(level, filterLevel.Value))
                return;

            entries.Add(new LogViewerEntry(timestamp, level, correlationId ?? string.Empty, sourceContext ?? string.Empty,
                message ?? string.Empty, exception.ToString()));
        }

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var match = EntryPattern.Match(line);
            if (match.Success)
            {
                CompleteEntry();
                if (!DateTimeOffset.TryParseExact(match.Groups["timestamp"].Value, "yyyy-MM-dd HH:mm:ss.fff zzz",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp))
                {
                    level = null;
                    continue;
                }

                level = NormalizeLevel(match.Groups["level"].Value);
                correlationId = match.Groups["correlation"].Value;
                sourceContext = match.Groups["source"].Value;
                message = match.Groups["message"].Value;
                exception.Clear();
            }
            else if (level is not null)
            {
                if (exception.Length > 0)
                    exception.AppendLine();
                exception.Append(line);
            }
        }

        CompleteEntry();
    }

    private static string NormalizeLevel(string level) => level switch
    {
        "INF" => "Info",
        "WRN" => "Warning",
        "ERR" or "FTL" => "Error",
        _ => level
    };

    private static bool MatchesLevel(string normalizedLevel, LogEntryLevel filterLevel) => filterLevel switch
    {
        LogEntryLevel.Info => normalizedLevel == "Info",
        LogEntryLevel.Warning => normalizedLevel == "Warning",
        LogEntryLevel.Error => normalizedLevel == "Error",
        _ => false
    };
}
