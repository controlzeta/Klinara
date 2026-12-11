using Klinara.Web.Services;

namespace Klinara.Tests;

public sealed class LogViewerServiceTests : IDisposable
{
    private readonly string _logDirectory = Path.Combine(Path.GetTempPath(), "klinara-log-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task GetEntriesAsync_FiltersByDateAndLevelAndKeepsExceptionLines()
    {
        Directory.CreateDirectory(_logDirectory);
        await File.WriteAllTextAsync(Path.Combine(_logDirectory, "klinara-2026-12-10.log"),
            "2026-12-10 08:12:10.123 -06:00 [INF] corr-1 Klinara.Tests.Source - Inicio\n" +
            "2026-12-10 09:15:22.456 -06:00 [ERR] corr-2 Klinara.Tests.Source - Falló operación\nSystem.InvalidOperationException: detalle\n   at Klinara.Tests.Source.Run()\n");
        await File.WriteAllTextAsync(Path.Combine(_logDirectory, "klinara-2026-12-11.log"),
            "2026-12-11 10:00:00.000 -06:00 [WRN] corr-3 Klinara.Tests.Source - Advertencia\n");

        var service = new LogViewerService(_logDirectory);
        var entries = await service.GetEntriesAsync(new LogViewerFilter(
            DateOnly.Parse("2026-12-10"), DateOnly.Parse("2026-12-10"), LogEntryLevel.Error));

        var entry = Assert.Single(entries);
        Assert.Equal("Error", entry.Level);
        Assert.Equal("Falló operación", entry.Message);
        Assert.Contains("InvalidOperationException: detalle", entry.Exception);
        Assert.Contains("Klinara.Tests.Source.Run()", entry.Exception);
    }

    [Fact]
    public async Task GetEntriesAsync_RejectsDateRangeLongerThan31Days()
    {
        Directory.CreateDirectory(_logDirectory);
        var service = new LogViewerService(_logDirectory);
        var filter = new LogViewerFilter(DateOnly.Parse("2026-01-01"), DateOnly.Parse("2026-02-02"), null);

        await Assert.ThrowsAsync<ArgumentException>(() => service.GetEntriesAsync(filter));
    }

    public void Dispose()
    {
        if (Directory.Exists(_logDirectory))
            Directory.Delete(_logDirectory, recursive: true);
    }
}
