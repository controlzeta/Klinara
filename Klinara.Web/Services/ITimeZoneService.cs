using System;
using Klinara.Web.Data;
using Microsoft.AspNetCore.Identity;

namespace Klinara.Web.Services;

public interface ITimeZoneService
{
    /// <summary>
    /// Convierte DateTime UTC a la zona horaria de la clínica.
    /// </summary>
    DateTime ConvertFromUtc(DateTime utcDateTime, string clinicTimeZoneId);

    /// <summary>
    /// Convierte DateTime local de la clínica a UTC.
    /// </summary>
    DateTime ConvertToUtc(DateTime localDateTime, string clinicTimeZoneId);

    /// <summary>
    /// Convierte DateTime local de la clínica a UTC (asumiendo que el DateTime es "Unspecified" = hora local clínica).
    /// </summary>
    DateTime ConvertLocalToUtc(DateTime localDateTime, string clinicTimeZoneId);

    /// <summary>
    /// Obtiene la zona horaria IANA de la clínica (con fallback a America/Mexico_City).
    /// </summary>
    string GetClinicTimeZoneId(Clinic clinic);

    /// <summary>
    /// Obtiene la zona horaria IANA del usuario (con fallback a la clínica).
    /// </summary>
    string GetUserTimeZoneId(ApplicationUser user, Clinic clinic);

    /// <summary>
    /// Obtiene el offset UTC actual para una zona horaria.
    /// </summary>
    TimeSpan GetUtcOffset(string timeZoneId, DateTime atUtc);
}

public interface ITimeZoneProvider
{
    string ClinicTimeZoneId { get; }
    string UserTimeZoneId { get; }
}