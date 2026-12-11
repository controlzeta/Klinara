using Klinara.Web.Data;
using Klinara.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Klinara.Tests;

public sealed class CalendarFilterTests
{
    [Fact]
    public void ApplyFilters_CopiesValuesAndClearResetsAllGroups()
    {
        var state = new CalendarStateService();
        var doctorId = Guid.NewGuid();
        var clinicId = Guid.NewGuid();
        var filters = new StateCalendarFilterDto
        {
            DoctorIds = [doctorId],
            ClinicIds = [clinicId],
            AppointmentTypes = [AppointmentType.FirstVisit]
        };

        state.ApplyFilters(filters);
        filters.DoctorIds.Clear();
        filters.ClinicIds.Clear();
        filters.AppointmentTypes.Clear();

        Assert.Equal([doctorId], state.ActiveFilters.DoctorIds);
        Assert.Equal([clinicId], state.ActiveFilters.ClinicIds);
        Assert.Equal([AppointmentType.FirstVisit], state.ActiveFilters.AppointmentTypes);

        state.ClearFilters();

        Assert.Empty(state.ActiveFilters.DoctorIds);
        Assert.Empty(state.ActiveFilters.ClinicIds);
        Assert.Empty(state.ActiveFilters.AppointmentTypes);
    }

    [Fact]
    public async Task GetAppointmentsAsync_CombinesClinicDoctorAndAppointmentTypeFilters()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new ApplicationDbContext(options);
        var clinicA = CreateClinic("clinic-a");
        var clinicB = CreateClinic("clinic-b");
        var doctor1 = CreateDoctor(clinicA.Id, "doctor-1");
        var doctor2 = CreateDoctor(clinicA.Id, "doctor-2");
        var doctorOtherClinic = CreateDoctor(clinicB.Id, "doctor-b");
        var patientA = CreatePatient(clinicA.Id, "patient-a");
        var patientB = CreatePatient(clinicB.Id, "patient-b");
        var start = new DateTime(2030, 2, 4, 10, 0, 0, DateTimeKind.Utc);
        var expected1 = CreateAppointment(clinicA.Id, doctor1.Id, patientA.Id, start, AppointmentType.FirstVisit);
        var expected2 = CreateAppointment(clinicA.Id, doctor2.Id, patientA.Id, start.AddHours(1), AppointmentType.FirstVisit);
        var wrongType = CreateAppointment(clinicA.Id, doctor1.Id, patientA.Id, start.AddHours(2), AppointmentType.FollowUp);
        var wrongClinic = CreateAppointment(clinicB.Id, doctorOtherClinic.Id, patientB.Id, start.AddHours(3), AppointmentType.FirstVisit);
        context.AddRange(clinicA, clinicB, doctor1, doctor2, doctorOtherClinic, patientA, patientB,
            expected1, expected2, wrongType, wrongClinic);
        await context.SaveChangesAsync();

        var service = new CalendarService(context, Mock.Of<ITimeZoneService>(), NullLogger<CalendarService>.Instance);
        var appointments = await service.GetAppointmentsAsync(
            clinicId: null,
            startUtc: start.AddMinutes(-1),
            endUtc: start.AddHours(4),
            doctorIds: [doctor1.Id, doctor2.Id],
            clinicIds: [clinicA.Id],
            appointmentTypes: [AppointmentType.FirstVisit]);

        Assert.Equal(2, appointments.Count);
        Assert.Contains(appointments, appointment => appointment.Id == expected1.Id);
        Assert.Contains(appointments, appointment => appointment.Id == expected2.Id);
    }

    private static Clinic CreateClinic(string subdomain) => new()
    {
        Id = Guid.NewGuid(),
        Name = subdomain,
        Subdomain = subdomain,
        ContactEmail = $"{subdomain}@test.invalid",
        IsActive = true
    };

    private static ApplicationUser CreateDoctor(Guid clinicId, string userName) => new()
    {
        Id = Guid.NewGuid(),
        ClinicId = clinicId,
        UserName = userName,
        NormalizedUserName = userName.ToUpperInvariant(),
        Email = $"{userName}@test.invalid",
        NormalizedEmail = $"{userName}@test.invalid".ToUpperInvariant(),
        IsActive = true
    };

    private static Patient CreatePatient(Guid clinicId, string fullName) => new()
    {
        Id = Guid.NewGuid(),
        ClinicId = clinicId,
        FullName = fullName,
        CreatedByUserId = Guid.NewGuid()
    };

    private static Appointment CreateAppointment(Guid clinicId, Guid doctorId, Guid patientId, DateTime start, AppointmentType type) => new()
    {
        Id = Guid.NewGuid(),
        ClinicId = clinicId,
        DoctorId = doctorId,
        PatientId = patientId,
        CreatedByUserId = Guid.NewGuid(),
        StartAt = start,
        EndAt = start.AddMinutes(30),
        Type = type,
        Status = AppointmentStatus.Scheduled
    };
}
