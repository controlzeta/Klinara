using System;
using System.Collections.Concurrent;
using Klinara.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NodaTime.TimeZones;

namespace Klinara.Web.Services;

public class TimeZoneService : ITimeZoneService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<TimeZoneService> _logger;
    private readonly IDateTimeZoneProvider _tzProvider;
    private readonly ConcurrentDictionary<string, DateTimeZone> _zoneCache = new();

    // Zona horaria por defecto para clínicas sin configuración
    private const string DefaultTimeZoneId = "America/Mexico_City";

    public TimeZoneService(
        ApplicationDbContext context,
        ILogger<TimeZoneService> logger)
    {
        _context = context;
        _logger = logger;
        _tzProvider = DateTimeZoneProviders.Tzdb; // IANA tz database
    }

    public DateTime ConvertFromUtc(DateTime utcDateTime, string clinicTimeZoneId)
    {
        var zone = GetOrCreateZone(clinicTimeZoneId);
        var instant = Instant.FromDateTimeUtc(DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc));
        var zoned = instant.InZone(zone);
        return zoned.ToDateTimeUnspecified();
    }

    public DateTime ConvertToUtc(DateTime localDateTime, string clinicTimeZoneId)
    {
        var zone = GetOrCreateZone(clinicTimeZoneId);
        var local = LocalDateTime.FromDateTime(localDateTime);
        var zoned = zone.AtStrictly(local);
        return zoned.ToDateTimeUtc();
    }

    public DateTime ConvertLocalToUtc(DateTime localDateTime, string clinicTimeZoneId)
    {
        // Igual que ConvertToUtc pero más explícito: el DateTime de entrada ya es hora local de la clínica
        return ConvertToUtc(localDateTime, clinicTimeZoneId);
    }

    public string GetClinicTimeZoneId(Clinic clinic)
    {
        if (!string.IsNullOrWhiteSpace(clinic.TimeZoneId))
        {
            // Validar que existe en IANA
            if (IsValidTimeZone(clinic.TimeZoneId))
                return clinic.TimeZoneId;
            _logger.LogWarning("Clínica {ClinicId} tiene TimeZoneId inválido: {TimeZoneId}, usando fallback", clinic.Id, clinic.TimeZoneId);
        }
        return DefaultTimeZoneId;
    }

    public string GetUserTimeZoneId(ApplicationUser user, Clinic clinic)
    {
        if (!string.IsNullOrWhiteSpace(user.TimeZoneId) && IsValidTimeZone(user.TimeZoneId))
            return user.TimeZoneId;
        return GetClinicTimeZoneId(clinic);
    }

    public TimeSpan GetUtcOffset(string timeZoneId, DateTime atUtc)
    {
        var zone = GetOrCreateZone(timeZoneId);
        var instant = Instant.FromDateTimeUtc(DateTime.SpecifyKind(atUtc, DateTimeKind.Utc));
        return zone.GetUtcOffset(instant).ToTimeSpan();
    }

    private DateTimeZone GetOrCreateZone(string timeZoneId)
    {
        return _zoneCache.GetOrAdd(timeZoneId, id =>
        {
            try
            {
                return _tzProvider[id];
            }
            catch (DateTimeZoneNotFoundException)
            {
                _logger.LogWarning("Zona horaria IANA no encontrada: {TimeZoneId}, usando fallback", id);
                return _tzProvider[DefaultTimeZoneId];
            }
        });
    }

    private bool IsValidTimeZone(string timeZoneId)
    {
        try
        {
            _tzProvider.GetZoneOrNull(timeZoneId);
            return true;
        }
        catch
        {
            return false;
        }
    }
}