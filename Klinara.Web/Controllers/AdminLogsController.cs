using System.Text;
using Klinara.Web.Authorization;
using Klinara.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klinara.Web.Controllers;

[ApiController]
[Route("api/admin/logs")]
[Authorize(Policy = KlinaraPolicies.PlatformAdminOnly)]
public sealed class AdminLogsController : ControllerBase
{
    private readonly ILogViewerService _logViewerService;

    public AdminLogsController(ILogViewerService logViewerService)
    {
        _logViewerService = logViewerService;
    }

    [HttpGet("download")]
    public async Task<IActionResult> Download(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] LogEntryLevel? level,
        CancellationToken cancellationToken)
    {
        var filter = new LogViewerFilter(fromDate, toDate, level);
        try
        {
            var content = await _logViewerService.ExportAsync(filter, cancellationToken);
            var from = fromDate ?? DateOnly.FromDateTime(DateTime.Today).AddDays(-30);
            var to = toDate ?? DateOnly.FromDateTime(DateTime.Today);
            var levelName = level?.ToString().ToLowerInvariant() ?? "todos";
            var fileName = $"klinara-logs-{from:yyyy-MM-dd}-{to:yyyy-MM-dd}-{levelName}.log";
            return File(Encoding.UTF8.GetBytes(content), "text/plain; charset=utf-8", fileName);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
    }
}
