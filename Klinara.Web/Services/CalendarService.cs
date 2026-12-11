using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Klinara.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Klinara.Web.Services;

public class CalendarService : ICalendarService
{
    private readonly ApplicationDbContext _context;
    private readonly ITimeZoneService _timeZoneService;
    private readonly ILogger<CalendarService> _logger;

    public CalendarService(
        ApplicationDbContext context,
        ITimeZoneService timeZoneService,
        ILogger<CalendarService> logger)
    {
        _context = context;
        _timeZoneService = timeZoneService;
        _logger = logger;
    }

    public async Task<MonthViewDto> GetMonthViewAsync(
        Guid? clinicId,
        Guid? doctorId,
        DateTime monthStartUtc,
        List<Guid>? doctorIds = null,
        List<Guid>? clinicIds = null,
        List<AppointmentType>? appointmentTypes = null,
        CancellationToken ct = default)
    {
        var monthEndUtc = monthStartUtc.AddMonths(1).AddTicks(-1);
        var monthStartLocal = monthStartUtc; // Para calcular días del mes

        // Determinar zona horaria para cálculos de "hoy" y límites de mes
        string timeZoneId = "America/Mexico_City";
        if (clinicId.HasValue)
        {
            var clinic = await _context.Clinics.FindAsync(clinicId.Value);
            if (clinic != null)
                timeZoneId = _timeZoneService.GetClinicTimeZoneId(clinic);
        }

        var monthStartLocalTz = _timeZoneService.ConvertFromUtc(monthStartUtc, timeZoneId);
        var daysInMonth = DateTime.DaysInMonth(monthStartLocalTz.Year, monthStartLocalTz.Month);
        var firstDayOfWeek = (int)new DateTime(monthStartLocalTz.Year, monthStartLocalTz.Month, 1).DayOfWeek;

        var query = BuildBaseQuery(clinicId, doctorId, doctorIds, clinicIds, appointmentTypes);
        query = query.Where(a => a.StartAt >= monthStartUtc && a.StartAt <= monthEndUtc
            && a.Status != AppointmentStatus.CancelledByPatient
            && a.Status != AppointmentStatus.CancelledByStaff);

        var appointments = await query
            .Include(a => a.Doctor)
            .Include(a => a.Clinic)
            .Include(a => a.Patient)
            .OrderBy(a => a.StartAt)
            .ToListAsync(ct);

        // Agrupar por día (en zona horaria de la clínica)
        var eventsByDay = new Dictionary<DateTime, List<AppointmentDto>>();
        foreach (var appt in appointments)
        {
            var localStart = _timeZoneService.ConvertFromUtc(appt.StartAt, timeZoneId);
            var dayKey = localStart.Date;
            if (!eventsByDay.ContainsKey(dayKey))
                eventsByDay[dayKey] = new List<AppointmentDto>();
            eventsByDay[dayKey].Add(MapToDto(appt));
        }

        // Construir celdas del mes
        var days = new List<DayCellDto>();
        var todayUtc = DateTime.UtcNow;
        var todayLocal = _timeZoneService.ConvertFromUtc(todayUtc, timeZoneId).Date;

        // Días del mes anterior (relleno)
        for (int i = 0; i < firstDayOfWeek; i++)
        {
            var prevDay = new DateTime(monthStartLocalTz.Year, monthStartLocalTz.Month, 1).AddDays(i - firstDayOfWeek);
            var prevDayUtc = _timeZoneService.ConvertLocalToUtc(prevDay, timeZoneId);
            days.Add(new DayCellDto
            {
                DateUtc = prevDayUtc,
                DayNumber = prevDay.Day,
                IsCurrentMonth = false,
                IsToday = false,
                Events = new List<AppointmentDto>()
            });
        }

        // Días del mes actual
        for (int day = 1; day <= daysInMonth; day++)
        {
            var dayDate = new DateTime(monthStartLocalTz.Year, monthStartLocalTz.Month, day);
            var dayUtc = _timeZoneService.ConvertLocalToUtc(dayDate, timeZoneId);
            var isToday = dayDate.Date == todayLocal;

            eventsByDay.TryGetValue(dayDate, out var dayEvents);
            var visibleEvents = dayEvents?.Take(3).ToList() ?? new List<AppointmentDto>();
            var hiddenCount = Math.Max(0, (dayEvents?.Count ?? 0) - 3);

            days.Add(new DayCellDto
            {
                DateUtc = dayUtc,
                DayNumber = day,
                IsCurrentMonth = true,
                IsToday = isToday,
                Events = visibleEvents,
                HiddenCount = hiddenCount
            });
        }

        // Días del mes siguiente (relleno para completar 6 semanas = 42 celdas)
        var totalCells = days.Count;
        var remainingCells = 42 - totalCells;
        var nextMonthStart = monthStartLocalTz.AddMonths(1);
        for (int i = 1; i <= remainingCells; i++)
        {
            var nextDay = nextMonthStart.AddDays(i - 1);
            var nextDayUtc = _timeZoneService.ConvertLocalToUtc(nextDay, timeZoneId);
            days.Add(new DayCellDto
            {
                DateUtc = nextDayUtc,
                DayNumber = nextDay.Day,
                IsCurrentMonth = false,
                IsToday = false,
                Events = new List<AppointmentDto>()
            });
        }

        // Contadores por doctor para filtros
        var doctorCounts = appointments
            .GroupBy(a => a.DoctorId)
            .ToDictionary(g => g.Key, g => g.Count());

        return new MonthViewDto
        {
            MonthStartUtc = monthStartUtc,
            MonthEndUtc = monthEndUtc,
            Days = days,
            DoctorEventCounts = doctorCounts
        };
    }

    public async Task<WeekViewDto> GetWeekViewAsync(
        Guid? clinicId,
        Guid? doctorId,
        DateTime weekStartUtc,
        List<Guid>? doctorIds = null,
        List<Guid>? clinicIds = null,
        List<AppointmentType>? appointmentTypes = null,
        CancellationToken ct = default)
    {
        var weekEndUtc = weekStartUtc.AddDays(7).AddTicks(-1);

        string timeZoneId = "America/Mexico_City";
        if (clinicId.HasValue)
        {
            var clinic = await _context.Clinics.FindAsync(clinicId.Value);
            if (clinic != null)
                timeZoneId = _timeZoneService.GetClinicTimeZoneId(clinic);
        }

        var query = BuildBaseQuery(clinicId, doctorId, doctorIds, clinicIds, appointmentTypes);
        query = query.Where(a => a.StartAt >= weekStartUtc && a.StartAt <= weekEndUtc
            && a.Status != AppointmentStatus.CancelledByPatient
            && a.Status != AppointmentStatus.CancelledByStaff);

        var appointments = await query
            .Include(a => a.Doctor)
            .Include(a => a.Clinic)
            .Include(a => a.Patient)
            .OrderBy(a => a.StartAt)
            .ToListAsync(ct);

        var weekStartLocal = _timeZoneService.ConvertFromUtc(weekStartUtc, timeZoneId);
        var days = new List<DayColumnDto>();

        for (int i = 0; i < 7; i++)
        {
            var dayDate = weekStartLocal.AddDays(i);
            var dayStartUtc = _timeZoneService.ConvertLocalToUtc(dayDate, timeZoneId);
            var dayEndUtc = dayStartUtc.AddDays(1).AddTicks(-1);

            var dayEvents = appointments
                .Where(a => a.StartAt >= dayStartUtc && a.StartAt <= dayEndUtc)
                .Select(MapToDto)
                .ToList();

            days.Add(new DayColumnDto
            {
                DateUtc = dayStartUtc,
                DayOfWeek = dayDate.ToString("ddd", new System.Globalization.CultureInfo("es-MX")),
                DayNumber = dayDate.Day,
                IsToday = dayDate.Date == _timeZoneService.ConvertFromUtc(DateTime.UtcNow, timeZoneId).Date,
                Events = dayEvents
            });
        }

        // Generar time slots para la grilla (basado en horario del doctor si hay uno, sino 8-20)
        var timeSlots = GenerateTimeSlots(timeZoneId, weekStartUtc);

        return new WeekViewDto
        {
            WeekStartUtc = weekStartUtc,
            WeekEndUtc = weekEndUtc,
            Days = days,
            TimeSlots = timeSlots
        };
    }

    public async Task<DayViewDto> GetDayViewAsync(
        Guid? clinicId,
        Guid? doctorId,
        DateTime dayUtc,
        List<Guid>? doctorIds = null,
        List<Guid>? clinicIds = null,
        List<AppointmentType>? appointmentTypes = null,
        CancellationToken ct = default)
    {
        var dayEndUtc = dayUtc.AddDays(1).AddTicks(-1);

        string timeZoneId = "America/Mexico_City";
        if (clinicId.HasValue)
        {
            var clinic = await _context.Clinics.FindAsync(clinicId.Value);
            if (clinic != null)
                timeZoneId = _timeZoneService.GetClinicTimeZoneId(clinic);
        }

        var query = BuildBaseQuery(clinicId, doctorId, doctorIds, clinicIds, appointmentTypes);
        query = query.Where(a => a.StartAt >= dayUtc && a.StartAt <= dayEndUtc
            && a.Status != AppointmentStatus.CancelledByPatient
            && a.Status != AppointmentStatus.CancelledByStaff);

        var appointments = await query
            .Include(a => a.Doctor)
            .Include(a => a.Clinic)
            .Include(a => a.Patient)
            .OrderBy(a => a.StartAt)
            .ToListAsync(ct);

        var timeSlots = GenerateTimeSlots(timeZoneId, dayUtc);

        return new DayViewDto
        {
            DayUtc = dayUtc,
            Appointments = appointments.Select(MapToDto).ToList(),
            TimeSlots = timeSlots
        };
    }

    public async Task<YearViewDto> GetYearViewAsync(
        Guid? clinicId,
        Guid? doctorId,
        int year,
        List<Guid>? doctorIds = null,
        List<Guid>? clinicIds = null,
        List<AppointmentType>? appointmentTypes = null,
        CancellationToken ct = default)
    {
        var yearStartUtc = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var yearEndUtc = new DateTime(year, 12, 31, 23, 59, 59, DateTimeKind.Utc);

        var query = BuildBaseQuery(clinicId, doctorId, doctorIds, clinicIds, appointmentTypes);
        query = query.Where(a => a.StartAt >= yearStartUtc && a.StartAt <= yearEndUtc
            && a.Status != AppointmentStatus.CancelledByPatient
            && a.Status != AppointmentStatus.CancelledByStaff);

        var appointments = await query
            .Select(a => new { a.StartAt, a.DoctorId })
            .ToListAsync(ct);

        var months = new List<MonthSummaryDto>();
        string timeZoneId = "America/Mexico_City";
        if (clinicId.HasValue)
        {
            var clinic = await _context.Clinics.FindAsync(clinicId.Value);
            if (clinic != null)
                timeZoneId = _timeZoneService.GetClinicTimeZoneId(clinic);
        }

        for (int m = 1; m <= 12; m++)
        {
            var monthStart = new DateTime(year, m, 1);
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);
            var monthStartUtc = _timeZoneService.ConvertLocalToUtc(monthStart, timeZoneId);
            var monthEndUtc = _timeZoneService.ConvertLocalToUtc(monthEnd.AddDays(1).AddTicks(-1), timeZoneId);

            var monthEvents = appointments
                .Where(a => a.StartAt >= monthStartUtc && a.StartAt <= monthEndUtc)
                .ToList();

            var eventsByDay = monthEvents
                .GroupBy(a => _timeZoneService.ConvertFromUtc(a.StartAt, timeZoneId).Day)
                .ToDictionary(g => g.Key, g => g.Count());

            months.Add(new MonthSummaryDto
            {
                Month = m,
                MonthName = monthStart.ToString("MMMM", new System.Globalization.CultureInfo("es-MX")),
                TotalEvents = monthEvents.Count,
                EventsByDay = eventsByDay
            });
        }

        return new YearViewDto
        {
            Year = year,
            Months = months
        };
    }

    public async Task<List<AppointmentDto>> GetAppointmentsAsync(
        Guid? clinicId,
        DateTime startUtc,
        DateTime endUtc,
        List<Guid>? doctorIds = null,
        List<Guid>? clinicIds = null,
        List<AppointmentType>? appointmentTypes = null,
        CancellationToken ct = default)
    {
        var query = BuildBaseQuery(clinicId, null, doctorIds, clinicIds, appointmentTypes);
        query = query.Where(a => a.StartAt >= startUtc && a.StartAt <= endUtc
            && a.Status != AppointmentStatus.CancelledByPatient
            && a.Status != AppointmentStatus.CancelledByStaff);

        var appointments = await query
            .Include(a => a.Doctor)
            .Include(a => a.Clinic)
            .Include(a => a.Patient)
            .OrderBy(a => a.StartAt)
            .ToListAsync(ct);

        return appointments.Select(MapToDto).ToList();
    }

    // Helpers privados
    private IQueryable<Appointment> BuildBaseQuery(
        Guid? clinicId,
        Guid? doctorId,
        List<Guid>? doctorIds,
        List<Guid>? clinicIds,
        List<AppointmentType>? appointmentTypes)
    {
        var query = _context.Appointments.AsQueryable();

        if (clinicId.HasValue)
            query = query.Where(a => a.ClinicId == clinicId.Value);
        if (clinicIds?.Any() == true)
            query = query.Where(a => clinicIds.Contains(a.ClinicId));
        if (doctorId.HasValue)
            query = query.Where(a => a.DoctorId == doctorId.Value);
        if (doctorIds?.Any() == true)
            query = query.Where(a => doctorIds.Contains(a.DoctorId));
        if (appointmentTypes?.Any() == true)
            query = query.Where(a => appointmentTypes.Contains(a.Type));

        return query;
    }

    private AppointmentDto MapToDto(Appointment a)
    {
        return new AppointmentDto
        {
            Id = a.Id,
            ClinicId = a.ClinicId,
            ClinicName = a.Clinic?.Name ?? "",
            DoctorId = a.DoctorId,
            DoctorName = a.Doctor?.UserName ?? "",
            DoctorColor = GetDoctorColor(a.DoctorId),
            PatientId = a.PatientId,
            PatientName = a.Patient?.FullName ?? "",
            StartAt = a.StartAt,
            EndAt = a.EndAt,
            Type = a.Type,
            TypeLabel = a.Type.ToString(),
            TypeColor = GetTypeColor(a.Type),
            Status = a.Status,
            Room = a.Room ?? "",
            Notes = a.Notes ?? "",
            RecurrenceId = a.RecurrenceId,
            IsRecurring = a.RecurrenceId.HasValue
        };
    }

    private List<ViewTimeSlotDto> GenerateTimeSlots(string timeZoneId, DateTime referenceUtc)
    {
        var slots = new List<ViewTimeSlotDto>();
        var referenceLocal = _timeZoneService.ConvertFromUtc(referenceUtc, timeZoneId);
        var dayStart = new DateTime(referenceLocal.Year, referenceLocal.Month, referenceLocal.Day, 6, 0, 0);
        var dayEnd = dayStart.AddHours(18); // 6:00 - 24:00

        var current = dayStart;
        while (current < dayEnd)
        {
            var slotStartUtc = _timeZoneService.ConvertLocalToUtc(current, timeZoneId);
            var slotEndUtc = _timeZoneService.ConvertLocalToUtc(current.AddMinutes(30), timeZoneId);

            slots.Add(new ViewTimeSlotDto
            {
                StartAt = slotStartUtc,
                EndAt = slotEndUtc,
                IsAvailable = true // Se filtra en el frontend con datos reales
            });

            current = current.AddMinutes(30);
        }

        return slots;
    }

    private string GetDoctorColor(Guid doctorId)
    {
        // Colores consistentes por doctor (hash simple)
        var colors = new[] { "#0052ff", "#087a5b", "#8a5b00", "#b4233b", "#0667d0", "#59c99d", "#f0c263", "#ff8fa3" };
        return colors[Math.Abs(doctorId.GetHashCode()) % colors.Length];
    }

    private string GetTypeColor(AppointmentType type) => type switch
    {
        AppointmentType.FirstVisit => "#0052ff",
        AppointmentType.FollowUp => "#087a5b",
        AppointmentType.Procedure => "#b4233b",
        AppointmentType.Telemedicine => "#80adff",
        AppointmentType.Emergency => "#f0b429",
        _ => "#0052ff"
    };
}