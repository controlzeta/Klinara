using System;
using System.Linq;
using System.Threading.Tasks;
using Klinara.Web.Authorization;
using Klinara.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Klinara.Web.Services;

/// <summary>Coordina la gestión de citas iniciada desde el calendario sin duplicar reglas de agenda.</summary>
public sealed class CalendarAppointmentWorkflow
{
    private readonly ApplicationDbContext _context;
    private readonly IAppointmentService _appointmentService;
    private readonly IScheduleService _scheduleService;
    private readonly ITimeZoneService _timeZoneService;

    public CalendarAppointmentWorkflow(
        ApplicationDbContext context,
        IAppointmentService appointmentService,
        IScheduleService scheduleService,
        ITimeZoneService timeZoneService)
    {
        _context = context;
        _appointmentService = appointmentService;
        _scheduleService = scheduleService;
        _timeZoneService = timeZoneService;
    }

    public async Task<CalendarAvailabilityResult> FindTentativeSlotsAsync(
        CalendarEventInput input,
        Guid? actorClinicId,
        bool isPlatformAdmin)
    {
        if (!input.ClinicId.HasValue || input.ClinicId == Guid.Empty)
            return CalendarAvailabilityResult.Failure("Selecciona una clínica.");
        if (!input.DoctorId.HasValue || input.DoctorId == Guid.Empty)
            return CalendarAvailabilityResult.Failure("Selecciona un doctor.");
        if (!isPlatformAdmin && actorClinicId != input.ClinicId)
            return CalendarAvailabilityResult.Failure("No tienes acceso a esta clínica.");

        var durationMinutes = (int)Math.Round((input.EndAt - input.StartAt).TotalMinutes);
        if (durationMinutes < CalendarAppointmentTimeRules.MinimumDurationMinutes)
            return CalendarAvailabilityResult.Failure("La duración mínima de una cita es 15 minutos.");

        var clinic = await _context.Clinics.FindAsync(input.ClinicId.Value);
        if (clinic == null || !clinic.IsActive)
            return CalendarAvailabilityResult.Failure("La clínica no existe o está inactiva.");

        var doctor = await _context.Users.AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == input.DoctorId.Value && user.ClinicId == clinic.Id && user.IsActive);
        var doctorRoleId = await _context.Roles
            .Where(role => role.Name == KlinaraRoles.Doctor)
            .Select(role => (Guid?)role.Id)
            .FirstOrDefaultAsync();
        if (doctor == null || !doctorRoleId.HasValue || !await _context.UserRoles.AnyAsync(
                userRole => userRole.UserId == doctor.Id && userRole.RoleId == doctorRoleId.Value))
            return CalendarAvailabilityResult.Failure("El doctor seleccionado no pertenece a esta clínica.");

        var localDate = DateTime.SpecifyKind(input.StartAt.Date, DateTimeKind.Unspecified);
        var slots = await _scheduleService.GetAvailableTentativeSlotsAsync(
            clinic.Id, doctor.Id, localDate, durationMinutes, input.Id);
        var timeZoneId = _timeZoneService.GetClinicTimeZoneId(clinic);
        var tentativeSlots = slots.Select(slot => new CalendarTentativeSlot(
                _timeZoneService.ConvertFromUtc(slot.StartAt, timeZoneId),
                _timeZoneService.ConvertFromUtc(slot.EndAt, timeZoneId)))
            .ToArray();

        return new CalendarAvailabilityResult(tentativeSlots, null);
    }

    public async Task<AppointmentResult> SaveAsync(
        CalendarEventInput input,
        Guid actorUserId,
        Guid? actorClinicId,
        bool isPlatformAdmin)
    {
        if (!input.ClinicId.HasValue || input.ClinicId == Guid.Empty)
            return Failure("Selecciona una clínica.");

        var clinicId = input.ClinicId.Value;
        if (!isPlatformAdmin && actorClinicId != clinicId)
            return Failure("No tienes acceso a esta clínica.");

        if (!input.DoctorId.HasValue || input.DoctorId == Guid.Empty)
            return Failure("Selecciona un doctor.");
        if (!input.PatientId.HasValue || input.PatientId == Guid.Empty)
            return Failure("Selecciona un paciente.");
        if (input.StartAt >= input.EndAt)
            return Failure("La hora de inicio debe ser anterior a la hora de fin.");

        var clinic = await _context.Clinics.FindAsync(clinicId);
        if (clinic == null || !clinic.IsActive)
            return Failure("La clínica no existe o está inactiva.");

        var doctor = await _context.Users.AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == input.DoctorId.Value && user.ClinicId == clinicId);
        var doctorRoleId = await _context.Roles
            .Where(role => role.Name == KlinaraRoles.Doctor)
            .Select(role => (Guid?)role.Id)
            .FirstOrDefaultAsync();
        if (doctor == null || !doctorRoleId.HasValue || !await _context.UserRoles.AnyAsync(
                userRole => userRole.UserId == doctor.Id && userRole.RoleId == doctorRoleId.Value))
            return Failure("El doctor seleccionado no pertenece a esta clínica.");

        var patientExists = await _context.Patients.AsNoTracking()
            .AnyAsync(patient => patient.Id == input.PatientId.Value && patient.ClinicId == clinicId);
        if (!patientExists)
            return Failure("El paciente seleccionado no pertenece a esta clínica.");

        Appointment? existing = null;
        if (input.Id.HasValue)
        {
            existing = await _context.Appointments.FindAsync(input.Id.Value);
            if (existing == null)
                return Failure("La cita ya no existe.");
            if (existing.ClinicId != clinicId || (!isPlatformAdmin && existing.ClinicId != actorClinicId))
                return Failure("No tienes acceso a esta cita.");
        }

        var timeZoneId = _timeZoneService.GetClinicTimeZoneId(clinic);
        DateTime startUtc;
        DateTime endUtc;
        try
        {
            startUtc = _timeZoneService.ConvertLocalToUtc(
                DateTime.SpecifyKind(input.StartAt, DateTimeKind.Unspecified), timeZoneId);
            endUtc = _timeZoneService.ConvertLocalToUtc(
                DateTime.SpecifyKind(input.EndAt, DateTimeKind.Unspecified), timeZoneId);
        }
        catch (Exception)
        {
            return Failure("La fecha u hora no es válida para la zona horaria de la clínica.");
        }

        var appointment = new Appointment
        {
            Id = existing?.Id ?? Guid.NewGuid(),
            ClinicId = clinicId,
            DoctorId = doctor.Id,
            PatientId = input.PatientId.Value,
            CreatedByUserId = actorUserId,
            StartAt = startUtc,
            EndAt = endUtc,
            Type = input.Type,
            Room = input.Room,
            Notes = input.Notes,
            Status = existing?.Status ?? AppointmentStatus.Scheduled
        };

        return existing == null
            ? await _appointmentService.CreateAppointmentAsync(appointment, isPatientBooking: false)
            : await _appointmentService.UpdateAppointmentAsync(appointment, isPatientBooking: false);
    }

    public async Task<AppointmentResult> CancelAsync(
        Guid appointmentId,
        Guid actorUserId,
        Guid? actorClinicId,
        bool isPlatformAdmin,
        string reason = "Cancelación desde el calendario")
    {
        var appointment = await GetAuthorizedAppointmentAsync(appointmentId, actorClinicId, isPlatformAdmin);
        if (appointment == null)
            return Failure("La cita no existe o no tienes acceso.");

        return await _appointmentService.CancelAppointmentAsync(
            appointmentId, actorUserId, reason, isPatientCancellation: false);
    }

    public async Task<AppointmentResult> MarkNoShowAsync(
        Guid appointmentId,
        Guid actorUserId,
        Guid? actorClinicId,
        bool isPlatformAdmin)
    {
        var appointment = await GetAuthorizedAppointmentAsync(appointmentId, actorClinicId, isPlatformAdmin);
        if (appointment == null)
            return Failure("La cita no existe o no tienes acceso.");

        return await _appointmentService.MarkNoShowAsync(appointmentId, actorUserId);
    }

    private Task<Appointment?> GetAuthorizedAppointmentAsync(
        Guid appointmentId,
        Guid? actorClinicId,
        bool isPlatformAdmin)
    {
        var query = _context.Appointments.AsNoTracking().Where(appointment => appointment.Id == appointmentId);
        if (!isPlatformAdmin)
        {
            if (!actorClinicId.HasValue)
                return Task.FromResult<Appointment?>(null);
            query = query.Where(appointment => appointment.ClinicId == actorClinicId.Value);
        }
        return query.FirstOrDefaultAsync();
    }

    private static AppointmentResult Failure(string message) => new()
    {
        Success = false,
        Errors = { message }
    };
}
