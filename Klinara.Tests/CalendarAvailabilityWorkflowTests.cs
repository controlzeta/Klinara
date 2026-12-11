using Klinara.Web.Authorization;
using Klinara.Web.Data;
using Klinara.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Klinara.Tests;

public sealed class CalendarAvailabilityWorkflowTests
{
    [Fact]
    public async Task FindTentativeSlotsAsync_ReturnsClinicLocalTimesAndRequestedDuration()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new ApplicationDbContext(options);
        var clinic = new Clinic
        {
            Name = "Clínica test",
            Subdomain = Guid.NewGuid().ToString("N"),
            ContactEmail = "clinic@test.invalid",
            TimeZoneId = "America/Mexico_City",
            IsActive = true
        };
        var doctor = new ApplicationUser
        {
            UserName = "doctor@test.invalid",
            Email = "doctor@test.invalid",
            ClinicId = clinic.Id,
            IsActive = true
        };
        var doctorRole = new IdentityRole<Guid>
        {
            Id = Guid.NewGuid(),
            Name = KlinaraRoles.Doctor,
            NormalizedName = KlinaraRoles.Doctor.ToUpperInvariant()
        };
        context.AddRange(clinic, doctor, doctorRole);
        context.UserRoles.Add(new IdentityUserRole<Guid> { UserId = doctor.Id, RoleId = doctorRole.Id });
        await context.SaveChangesAsync();

        var localStart = new DateTime(2030, 5, 6, 10, 0, 0, DateTimeKind.Unspecified);
        var utcStart = DateTime.SpecifyKind(localStart.AddHours(6), DateTimeKind.Utc);
        var scheduleService = new Mock<IScheduleService>();
        scheduleService
            .Setup(service => service.GetAvailableTentativeSlotsAsync(clinic.Id, doctor.Id, localStart.Date, 45, null))
            .ReturnsAsync(new List<TimeSlot>
            {
                new() { ClinicId = clinic.Id, DoctorId = doctor.Id, StartAt = utcStart, EndAt = utcStart.AddMinutes(45) }
            });
        var timeZoneService = new TimeZoneService(context, NullLogger<TimeZoneService>.Instance);
        var workflow = new CalendarAppointmentWorkflow(
            context, Mock.Of<IAppointmentService>(), scheduleService.Object, timeZoneService);
        var input = new CalendarEventInput
        {
            ClinicId = clinic.Id,
            DoctorId = doctor.Id,
            StartAt = localStart,
            EndAt = localStart.AddMinutes(45)
        };

        var result = await workflow.FindTentativeSlotsAsync(input, actorClinicId: null, isPlatformAdmin: true);

        Assert.Null(result.Error);
        var slot = Assert.Single(result.Slots);
        Assert.Equal(localStart, slot.StartAt);
        Assert.Equal(localStart.AddMinutes(45), slot.EndAt);
        scheduleService.VerifyAll();
    }
}
