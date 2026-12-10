using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Klinara.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Klinara.Web.Services;

public interface IRecurrenceService
{
    /// <summary>
    /// Expande una regla de recurrencia (RRULE) en instancias concretas dentro de un rango de fechas.
    /// Implementación básica - para RRULE complejas se recomienda usar librería especializada.
    /// </summary>
    Task<List<DateTime>> ExpandRecurrenceAsync(
        AppointmentRecurrence recurrence,
        DateTime rangeStartUtc,
        DateTime rangeEndUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Genera las citas hijas para una recurrencia dentro de un período.
    /// </summary>
    Task<List<Appointment>> GenerateInstancesAsync(
        AppointmentRecurrence recurrence,
        DateTime rangeStartUtc,
        DateTime rangeEndUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Detecta conflictos entre una recurrencia y citas existentes.
    /// </summary>
    Task<List<Appointment>> FindConflictsAsync(
        AppointmentRecurrence recurrence,
        DateTime rangeStartUtc,
        DateTime rangeEndUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Valida que una regla RRULE sea sintácticamente válida (validación básica).
    /// </summary>
    (bool IsValid, string? Error) ValidateRRule(string rrule);
}

public class RecurrenceService : IRecurrenceService
{
    private readonly ApplicationDbContext _context;
    private readonly ITimeZoneService _timeZoneService;
    private readonly ILogger<RecurrenceService> _logger;

    public RecurrenceService(
        ApplicationDbContext context,
        ITimeZoneService timeZoneService,
        ILogger<RecurrenceService> logger)
    {
        _context = context;
        _timeZoneService = timeZoneService;
        _logger = logger;
    }

    public async Task<List<DateTime>> ExpandRecurrenceAsync(
        AppointmentRecurrence recurrence,
        DateTime rangeStartUtc,
        DateTime rangeEndUtc,
        CancellationToken ct = default)
    {
        var results = new List<DateTime>();

        try
        {
            // Obtener zona horaria de la clínica
            var clinic = await _context.Clinics.FindAsync(recurrence.ClinicId);
            var timeZoneId = _timeZoneService.GetClinicTimeZoneId(clinic!);

            // Convertir fechas a zona local para evaluar RRULE
            var localStart = _timeZoneService.ConvertFromUtc(rangeStartUtc, timeZoneId);
            var localEnd = _timeZoneService.ConvertFromUtc(rangeEndUtc, timeZoneId);

            // Parsear RRULE básico (solo FREQ=DAILY/WEEKLY/MONTHLY, INTERVAL, BYDAY, UNTIL, COUNT)
            var parsedRule = ParseRRule(recurrence.RecurrenceRule);

            // Convertir fechas de inicio/fin de la recurrencia a zona local
            var firstLocalStart = _timeZoneService.ConvertFromUtc(recurrence.StartAt, timeZoneId);
            var firstLocalEnd = _timeZoneService.ConvertFromUtc(recurrence.EndAt, timeZoneId);
            var duration = firstLocalEnd - firstLocalStart;

            // Generar ocurrencias según la regla parseada
            var occurrences = GenerateOccurrences(
                parsedRule,
                firstLocalStart,
                firstLocalEnd,
                localStart,
                localEnd,
                duration);

            foreach (var occStart in occurrences)
            {
                var occEnd = occStart + duration;

                // Verificar EXDATE (excepciones)
                var isException = recurrence.ExceptionDates.Any(ex =>
                    ex.Date == occStart.Date ||
                    (ex.Kind == DateTimeKind.Utc && _timeZoneService.ConvertFromUtc(ex, timeZoneId).Date == occStart.Date));

                if (!isException)
                {
                    // Convertir de vuelta a UTC
                    var utcStart = _timeZoneService.ConvertLocalToUtc(occStart, timeZoneId);
                    var utcEnd = _timeZoneService.ConvertLocalToUtc(occEnd, timeZoneId);
                    results.Add(utcStart);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error expandiendo recurrencia {RecurrenceId}", recurrence.Id);
            throw;
        }

        return results;
    }

    private ParsedRRule ParseRRule(string rruleString)
    {
        var result = new ParsedRRule();

        if (string.IsNullOrWhiteSpace(rruleString))
            return result;

        try
        {
            // Parseo básico: FREQ=WEEKLY;BYDAY=MO,WE;INTERVAL=1;UNTIL=20261231;COUNT=10
            var parts = rruleString.Split(';', StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                var kv = part.Split('=', 2);
                if (kv.Length != 2) continue;

                var key = kv[0].Trim().ToUpperInvariant();
                var value = kv[1].Trim();

                switch (key)
                {
                    case "FREQ":
                        result.Frequency = value.ToUpperInvariant() switch
                        {
                            "DAILY" => RecurrenceFrequency.Daily,
                            "WEEKLY" => RecurrenceFrequency.Weekly,
                            "MONTHLY" => RecurrenceFrequency.Monthly,
                            "YEARLY" => RecurrenceFrequency.Yearly,
                            _ => RecurrenceFrequency.Weekly
                        };
                        break;
                    case "INTERVAL":
                        if (int.TryParse(value, out var interval))
                            result.Interval = interval;
                        break;
                    case "BYDAY":
                        result.ByDay = value.Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(d => d.Trim().ToUpperInvariant())
                            .ToList();
                        break;
                    case "UNTIL":
                        if (DateTime.TryParseExact(value, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var until))
                            result.Until = DateTime.SpecifyKind(until, DateTimeKind.Utc);
                        break;
                    case "COUNT":
                        if (int.TryParse(value, out var count))
                            result.Count = count;
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            // Log but don't throw - return default parsed rule
        }

        return result;
    }

    private List<DateTime> GenerateOccurrences(
        ParsedRRule rule,
        DateTime firstStart,
        DateTime firstEnd,
        DateTime rangeStart,
        DateTime rangeEnd,
        TimeSpan duration)
    {
        var results = new List<DateTime>();
        var current = firstStart;
        var count = 0;
        var maxOccurrences = rule.Count ?? 1000; // Safety limit

        while (current <= rangeEnd && count < maxOccurrences)
        {
            if (current >= rangeStart)
            {
                // Check BYDAY for weekly frequency
                if (rule.Frequency == RecurrenceFrequency.Weekly && rule.ByDay.Any())
                {
                    var dayAbbr = current.ToString("ddd", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
                    if (!rule.ByDay.Contains(dayAbbr))
                    {
                        current = current.AddDays(1);
                        continue;
                    }
                }

                if (rule.Until.HasValue && current > rule.Until.Value)
                    break;

                results.Add(current);
                count++;

                // Advance to next occurrence based on frequency
                current = rule.Frequency switch
                {
                    RecurrenceFrequency.Daily => current.AddDays(rule.Interval),
                    RecurrenceFrequency.Weekly => current.AddDays(7 * rule.Interval),
                    RecurrenceFrequency.Monthly => current.AddMonths(rule.Interval),
                    RecurrenceFrequency.Yearly => current.AddYears(rule.Interval),
                    _ => current.AddDays(7 * rule.Interval)
                };
            }
        }

        return results;
    }

    public async Task<List<Appointment>> GenerateInstancesAsync(
        AppointmentRecurrence recurrence,
        DateTime rangeStartUtc,
        DateTime rangeEndUtc,
        CancellationToken ct = default)
    {
        var occurrenceStarts = await ExpandRecurrenceAsync(recurrence, rangeStartUtc, rangeEndUtc, ct);
        var appointments = new List<Appointment>();

        var duration = recurrence.EndAt - recurrence.StartAt;

        foreach (var startUtc in occurrenceStarts)
        {
            var endUtc = startUtc + duration;

            var exists = await _context.Appointments
                .AnyAsync(a => a.RecurrenceId == recurrence.Id && a.StartAt == startUtc, ct);

            if (!exists)
            {
                appointments.Add(new Appointment
                {
                    Id = Guid.NewGuid(),
                    ClinicId = recurrence.ClinicId,
                    DoctorId = recurrence.DoctorId,
                    PatientId = recurrence.PatientId,
                    StartAt = startUtc,
                    EndAt = endUtc,
                    Type = recurrence.Type,
                    Notes = recurrence.Notes,
                    CreatedByUserId = recurrence.CreatedByUserId,
                    Status = AppointmentStatus.Scheduled,
                    RecurrenceId = recurrence.Id,
                    RecurrenceRule = recurrence.RecurrenceRule
                });
            }
        }

        return appointments;
    }

    public async Task<List<Appointment>> FindConflictsAsync(
        AppointmentRecurrence recurrence,
        DateTime rangeStartUtc,
        DateTime rangeEndUtc,
        CancellationToken ct = default)
    {
        var occurrenceStarts = await ExpandRecurrenceAsync(recurrence, rangeStartUtc, rangeEndUtc, ct);
        var duration = recurrence.EndAt - recurrence.StartAt;
        var conflicts = new List<Appointment>();

        foreach (var startUtc in occurrenceStarts)
        {
            var endUtc = startUtc + duration;

            var overlapping = await _context.Appointments
                .Where(a => a.ClinicId == recurrence.ClinicId
                    && a.DoctorId == recurrence.DoctorId
                    && a.Id != recurrence.Id
                    && a.Status != AppointmentStatus.CancelledByPatient
                    && a.Status != AppointmentStatus.CancelledByStaff
                    && a.StartAt < endUtc
                    && a.EndAt > startUtc)
                .ToListAsync(ct);

            conflicts.AddRange(overlapping);
        }

        return conflicts.DistinctBy(a => a.Id).ToList();
    }

    public (bool IsValid, string? Error) ValidateRRule(string rrule)
    {
        if (string.IsNullOrWhiteSpace(rrule))
            return (false, "Regla RRULE vacía");

        try
        {
            ParseRRule(rrule);
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, $"RRULE inválida: {ex.Message}");
        }
    }

    private class ParsedRRule
    {
        public RecurrenceFrequency Frequency { get; set; } = RecurrenceFrequency.Weekly;
        public int Interval { get; set; } = 1;
        public List<string> ByDay { get; set; } = new();
        public DateTime? Until { get; set; }
        public int? Count { get; set; }
    }

    private enum RecurrenceFrequency
    {
        Daily,
        Weekly,
        Monthly,
        Yearly
    }
}
