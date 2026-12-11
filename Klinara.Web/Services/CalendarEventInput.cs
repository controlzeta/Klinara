using System.ComponentModel.DataAnnotations;
using Klinara.Web.Data;

namespace Klinara.Web.Services;

public sealed record CalendarTentativeSlot(DateTime StartAt, DateTime EndAt);

public sealed record CalendarAvailabilityResult(IReadOnlyList<CalendarTentativeSlot> Slots, string? Error)
{
    public static CalendarAvailabilityResult Failure(string error) => new(Array.Empty<CalendarTentativeSlot>(), error);
}

public sealed class CalendarEventInput
{
    public Guid? Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public AppointmentType Type { get; set; } = AppointmentType.FollowUp;
    [Required(ErrorMessage = "Selecciona un doctor.")]
    public Guid? DoctorId { get; set; }
    [Required(ErrorMessage = "Selecciona una clínica.")]
    public Guid? ClinicId { get; set; }
    [Required(ErrorMessage = "Selecciona un paciente.")]
    public Guid? PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public DateTime StartAt { get; set; } = DateTime.Now;
    public DateTime EndAt { get; set; } = DateTime.Now.AddMinutes(30);
    public string Color { get; set; } = "#0052ff";
    public string Notes { get; set; } = string.Empty;
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;
}