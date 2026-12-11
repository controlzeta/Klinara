using Klinara.Web.Data;
using Klinara.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Klinara.Tests;

public sealed class TentativeAvailabilityTests
{
    [Fact]
    public async Task GetAvailableTentativeSlotsAsync_OnlyReturnsScheduleSlotsWithoutLunchOrOverlaps()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new ApplicationDbContext(options);
        var clinic = new Clinic
        {
            Name = "Clínica test",
            Subdomain = Guid.NewGuid().ToString("N"),
            ContactEmail = "test@clinic.invalid",
            IsActive = true,
            TimeZoneId = "America/Mexico_City"
        };
        var doctor = new ApplicationUser
        {
            UserName = "doctor@test.invalid",
            Email = "doctor@test.invalid",
            ClinicId = clinic.Id,
            IsActive = true
        };
        var patient = new Patient
        {
            ClinicId = clinic.Id,
            FullName = "Paciente test",
            Email = "patient@test.invalid",
            CreatedByUserId = doctor.Id
        };

        var zone = TimeZoneInfo.FindSystemTimeZoneById(clinic.TimeZoneId);
        var todayLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date;
        var daysToMonday = ((int)DayOfWeek.Monday - (int)todayLocal.DayOfWeek + 7) % 7;
        if (daysToMonday == 0) daysToMonday = 7;
        var clinicDate = DateTime.SpecifyKind(todayLocal.AddDays(daysToMonday + 7), DateTimeKind.Unspecified);

        context.AddRange(clinic, doctor, patient);
        context.DoctorSchedules.Add(new DoctorSchedule
        {
            ClinicId = clinic.Id,
            DoctorId = doctor.Id,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(12, 0),
            LunchStart = new TimeOnly(10, 0),
            LunchEnd = new TimeOnly(10, 30),
            SlotDurationMinutes = 30,
            IsActive = true,
            EffectiveFrom = clinicDate.Date.AddDays(-30)
        });
        var occupiedStartLocal = clinicDate.Date.AddHours(9).AddMinutes(45);
        var occupiedEndLocal = clinicDate.Date.AddHours(10).AddMinutes(15);
        context.Appointments.Add(new Appointment
        {
            ClinicId = clinic.Id,
            DoctorId = doctor.Id,
            PatientId = patient.Id,
            CreatedByUserId = doctor.Id,
            StartAt = TimeZoneInfo.ConvertTimeToUtc(occupiedStartLocal, zone),
            EndAt = TimeZoneInfo.ConvertTimeToUtc(occupiedEndLocal, zone),
            Status = AppointmentStatus.Scheduled
        });
        await context.SaveChangesAsync();

        var service = new ScheduleService(context, NullLogger<ScheduleService>.Instance);
        var slots = await service.GetAvailableTentativeSlotsAsync(clinic.Id, doctor.Id, clinicDate, durationMinutes: 30);
        var localStartTimes = slots
            .Select(slot => TimeZoneInfo.ConvertTimeFromUtc(slot.StartAt, zone).TimeOfDay)
            .ToArray();

        Assert.Equal(
            new[] { new TimeSpan(9, 0, 0), new TimeSpan(10, 30, 0), new TimeSpan(11, 0, 0), new TimeSpan(11, 30, 0) },
            localStartTimes);
        Assert.All(slots, slot => Assert.Equal(TimeSpan.FromMinutes(30), slot.EndAt - slot.StartAt));
    }
}
