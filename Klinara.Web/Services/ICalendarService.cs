using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Klinara.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Klinara.Web.Services;

public interface ICalendarService
{
    /// <summary>
    /// Obtiene datos optimizados para vista Mes.
    /// </summary>
    Task<MonthViewDto> GetMonthViewAsync(
        Guid? clinicId,
        Guid? doctorId,
        DateTime monthStartUtc,
        List<Guid>? doctorIds = null,
        List<Guid>? clinicIds = null,
        List<AppointmentType>? appointmentTypes = null,
        CancellationToken ct = default);

    /// <summary>
    /// Obtiene datos optimizados para vista Semana.
    /// </summary>
    Task<WeekViewDto> GetWeekViewAsync(
        Guid? clinicId,
        Guid? doctorId,
        DateTime weekStartUtc,
        List<Guid>? doctorIds = null,
        List<Guid>? clinicIds = null,
        List<AppointmentType>? appointmentTypes = null,
        CancellationToken ct = default);

    /// <summary>
    /// Obtiene datos optimizados para vista Día.
    /// </summary>
    Task<DayViewDto> GetDayViewAsync(
        Guid? clinicId,
        Guid? doctorId,
        DateTime dayUtc,
        List<Guid>? doctorIds = null,
        List<Guid>? clinicIds = null,
        List<AppointmentType>? appointmentTypes = null,
        CancellationToken ct = default);

    /// <summary>
    /// Obtiene datos optimizados para vista Año (resumen por mes).
    /// </summary>
    Task<YearViewDto> GetYearViewAsync(
        Guid? clinicId,
        Guid? doctorId,
        int year,
        List<Guid>? doctorIds = null,
        List<Guid>? clinicIds = null,
        List<AppointmentType>? appointmentTypes = null,
        CancellationToken ct = default);

    /// <summary>
    /// Obtiene citas para un rango de fechas (para uso general).
    /// </summary>
    Task<List<AppointmentDto>> GetAppointmentsAsync(
        Guid? clinicId,
        DateTime startUtc,
        DateTime endUtc,
        List<Guid>? doctorIds = null,
        List<Guid>? clinicIds = null,
        List<AppointmentType>? appointmentTypes = null,
        CancellationToken ct = default);
}

// DTOs para vistas
public class MonthViewDto
{
    public DateTime MonthStartUtc { get; set; }
    public DateTime MonthEndUtc { get; set; }
    public List<DayCellDto> Days { get; set; } = new();
    public Dictionary<Guid, int> DoctorEventCounts { get; set; } = new();
}

public class WeekViewDto
{
    public DateTime WeekStartUtc { get; set; }
    public DateTime WeekEndUtc { get; set; }
    public List<DayColumnDto> Days { get; set; } = new();
    public List<ViewTimeSlotDto> TimeSlots { get; set; } = new(); // Para grilla de horas
}

public class DayViewDto
{
    public DateTime DayUtc { get; set; }
    public List<AppointmentDto> Appointments { get; set; } = new();
    public List<ViewTimeSlotDto> TimeSlots { get; set; } = new();
}

public class YearViewDto
{
    public int Year { get; set; }
    public List<MonthSummaryDto> Months { get; set; } = new();
}

public class DayCellDto
{
    public DateTime DateUtc { get; set; }
    public int DayNumber { get; set; }
    public bool IsCurrentMonth { get; set; }
    public bool IsToday { get; set; }
    public List<AppointmentDto> Events { get; set; } = new();
    public int HiddenCount { get; set; } // Eventos que no caben (para "+N más")
}

public class DayColumnDto
{
    public DateTime DateUtc { get; set; }
    public string DayOfWeek { get; set; } = "";
    public int DayNumber { get; set; }
    public bool IsToday { get; set; }
    public List<AppointmentDto> Events { get; set; } = new();
}

public class MonthSummaryDto
{
    public int Month { get; set; }
    public string MonthName { get; set; } = "";
    public int TotalEvents { get; set; }
    public Dictionary<int, int> EventsByDay { get; set; } = new(); // day -> count
}

public class AppointmentDto
{
    public Guid Id { get; set; }
    public Guid ClinicId { get; set; }
    public string ClinicName { get; set; } = "";
    public Guid DoctorId { get; set; }
    public string DoctorName { get; set; } = "";
    public string DoctorColor { get; set; } = "#0052ff";
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = "";
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public AppointmentType Type { get; set; }
    public string TypeLabel { get; set; } = "";
    public string TypeColor { get; set; } = "";
    public AppointmentStatus Status { get; set; }
    public string Room { get; set; } = "";
    public string Notes { get; set; } = "";
    public Guid? RecurrenceId { get; set; }
    public bool IsRecurring { get; set; }
}

public class ViewTimeSlotDto
{
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public bool IsAvailable { get; set; }
}