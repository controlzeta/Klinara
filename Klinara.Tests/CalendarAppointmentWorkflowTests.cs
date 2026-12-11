using System;
using System.Threading.Tasks;
using Klinara.Web.Authorization;
using Klinara.Web.Data;
using Klinara.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace Klinara.Tests;

public class CalendarAppointmentWorkflowTests
{
    [Fact]
    public async Task SaveAsync_NewAppointmentMapsClinicLocalTimesAndPersistsThroughAppointmentService()
    {
        await using var context = CreateContext();
        var clinic = CreateClinic();
        var doctor = CreateDoctor(clinic.Id);
        var patient = CreatePatient(clinic.Id);
        var doctorRole = new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = KlinaraRoles.Doctor, NormalizedName = KlinaraRoles.Doctor.ToUpperInvariant() };
        context.AddRange(clinic, doctor, patient, doctorRole);
        context.UserRoles.Add(new IdentityUserRole<Guid> { UserId = doctor.Id, RoleId = doctorRole.Id });
        await context.SaveChangesAsync();

        var appointmentService = new Mock<IAppointmentService>();
        Appointment? captured = null;
        appointmentService
            .Setup(x => x.CreateAppointmentAsync(It.IsAny<Appointment>(), false))
            .Callback<Appointment, bool>((appointment, _) => captured = appointment)
            .ReturnsAsync(new AppointmentResult { Success = true });
        var timeZones = CreateTimeZoneService();
        var workflow = new CalendarAppointmentWorkflow(context, appointmentService.Object, Mock.Of<IScheduleService>(), timeZones.Object);
        var localStart = new DateTime(2030, 5, 6, 10, 0, 0, DateTimeKind.Unspecified);
        var input = new CalendarEventInput
        {
            ClinicId = clinic.Id,
            DoctorId = doctor.Id,
            PatientId = patient.Id,
            StartAt = localStart,
            EndAt = localStart.AddMinutes(45),
            Type = AppointmentType.FollowUp,
            Room = "Consultorio 2",
            Notes = "Revisión"
        };

        var result = await workflow.SaveAsync(input, Guid.NewGuid(), clinic.Id, isPlatformAdmin: false);

        Assert.True(result.Success);
        Assert.NotNull(captured);
        Assert.Equal(clinic.Id, captured.ClinicId);
        Assert.Equal(doctor.Id, captured.DoctorId);
        Assert.Equal(patient.Id, captured.PatientId);
        Assert.Equal(DateTime.SpecifyKind(localStart.AddHours(6), DateTimeKind.Utc), captured.StartAt);
        Assert.Equal(AppointmentType.FollowUp, captured.Type);
        Assert.Equal("Consultorio 2", captured.Room);
        Assert.Equal("Revisión", captured.Notes);
    }

    [Fact]
    public async Task SaveAsync_ClinicUserCannotCreateAppointmentInAnotherClinic()
    {
        await using var context = CreateContext();
        var workflow = new CalendarAppointmentWorkflow(
            context,
            Mock.Of<IAppointmentService>(),
            Mock.Of<IScheduleService>(),
            CreateTimeZoneService().Object);
        var input = new CalendarEventInput
        {
            ClinicId = Guid.NewGuid(),
            DoctorId = Guid.NewGuid(),
            PatientId = Guid.NewGuid(),
            StartAt = DateTime.UtcNow.AddDays(2),
            EndAt = DateTime.UtcNow.AddDays(2).AddMinutes(30)
        };

        var result = await workflow.SaveAsync(input, Guid.NewGuid(), Guid.NewGuid(), isPlatformAdmin: false);

        Assert.False(result.Success);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public async Task CancelAsync_ClinicUserCannotCancelAppointmentFromAnotherClinic()
    {
        await using var context = CreateContext();
        var clinic = CreateClinic();
        var appointment = CreateAppointment(clinic.Id);
        context.AddRange(clinic, appointment);
        await context.SaveChangesAsync();
        var appointmentService = new Mock<IAppointmentService>();
        var workflow = new CalendarAppointmentWorkflow(context, appointmentService.Object, Mock.Of<IScheduleService>(), CreateTimeZoneService().Object);

        var result = await workflow.CancelAsync(appointment.Id, Guid.NewGuid(), Guid.NewGuid(), isPlatformAdmin: false);

        Assert.False(result.Success);
        appointmentService.Verify(x => x.CancelAppointmentAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), false), Times.Never);
    }

    [Fact]
    public async Task MarkNoShowAsync_ClinicUserCannotMarkAppointmentFromAnotherClinic()
    {
        await using var context = CreateContext();
        var clinic = CreateClinic();
        var appointment = CreateAppointment(clinic.Id);
        context.AddRange(clinic, appointment);
        await context.SaveChangesAsync();
        var appointmentService = new Mock<IAppointmentService>();
        var workflow = new CalendarAppointmentWorkflow(context, appointmentService.Object, Mock.Of<IScheduleService>(), CreateTimeZoneService().Object);

        var result = await workflow.MarkNoShowAsync(appointment.Id, Guid.NewGuid(), Guid.NewGuid(), isPlatformAdmin: false);

        Assert.False(result.Success);
        appointmentService.Verify(x => x.MarkNoShowAsync(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static Clinic CreateClinic() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Clínica de prueba",
        Subdomain = Guid.NewGuid().ToString("N")[..8],
        ContactEmail = "clinic@test.invalid",
        IsActive = true
    };

    private static ApplicationUser CreateDoctor(Guid clinicId) => new()
    {
        Id = Guid.NewGuid(),
        UserName = "doctor@test.invalid",
        Email = "doctor@test.invalid",
        ClinicId = clinicId,
        IsActive = true
    };

    private static Patient CreatePatient(Guid clinicId) => new()
    {
        Id = Guid.NewGuid(),
        ClinicId = clinicId,
        FullName = "Paciente de prueba",
        Email = "patient@test.invalid",
        CreatedByUserId = Guid.NewGuid()
    };

    private static Appointment CreateAppointment(Guid clinicId) => new()
    {
        Id = Guid.NewGuid(),
        ClinicId = clinicId,
        DoctorId = Guid.NewGuid(),
        PatientId = Guid.NewGuid(),
        CreatedByUserId = Guid.NewGuid(),
        StartAt = DateTime.UtcNow.AddDays(2),
        EndAt = DateTime.UtcNow.AddDays(2).AddMinutes(30),
        Status = AppointmentStatus.Scheduled
    };

    private static Mock<ITimeZoneService> CreateTimeZoneService()
    {
        var service = new Mock<ITimeZoneService>();
        service.Setup(x => x.GetClinicTimeZoneId(It.IsAny<Clinic>())).Returns("America/Mexico_City");
        service.Setup(x => x.ConvertLocalToUtc(It.IsAny<DateTime>(), "America/Mexico_City"))
            .Returns((DateTime local, string _) => DateTime.SpecifyKind(local.AddHours(6), DateTimeKind.Utc));
        return service;
    }
}

public class AppointmentRoomUpdateTests
{
    [Fact]
    public async Task UpdateAppointmentAsync_PersistsRoom()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(nameof(UpdateAppointmentAsync_PersistsRoom))
            .Options;
        await using var context = new ApplicationDbContext(options);
        var appointment = new Appointment
        {
            Id = Guid.NewGuid(),
            ClinicId = Guid.NewGuid(),
            DoctorId = Guid.NewGuid(),
            PatientId = Guid.NewGuid(),
            CreatedByUserId = Guid.NewGuid(),
            StartAt = DateTime.UtcNow.AddDays(2),
            EndAt = DateTime.UtcNow.AddDays(2).AddMinutes(30),
            Room = "Consultorio 1"
        };
        context.Appointments.Add(appointment);
        await context.SaveChangesAsync();

        var service = new AppointmentService(
            context,
            Mock.Of<IScheduleService>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AppointmentService>.Instance);
        var update = new Appointment
        {
            Id = appointment.Id,
            ClinicId = appointment.ClinicId,
            DoctorId = appointment.DoctorId,
            PatientId = appointment.PatientId,
            CreatedByUserId = Guid.NewGuid(),
            StartAt = appointment.StartAt,
            EndAt = appointment.EndAt,
            Room = "Consultorio 2",
            Notes = "Nota actualizada"
        };

        var result = await service.UpdateAppointmentAsync(update);
        var updated = await context.Appointments.FindAsync(appointment.Id);

        Assert.True(result.Success);
        Assert.Equal("Consultorio 2", updated!.Room);
        Assert.Equal("Nota actualizada", updated.Notes);
    }
}
