using Klinara.Web.Data;

namespace Klinara.Web.Services;

public sealed class CalendarEventInput
{
    public Guid? Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public AppointmentType Type { get; set; } = AppointmentType.FirstVisit;
    public Guid? DoctorId { get; set; }
    public Guid? ClinicId { get; set; }
    public Guid? PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public DateTime StartAt { get; set; } = DateTime.Now;
    public DateTime EndAt { get; set; } = DateTime.Now.AddMinutes(30);
    public string Color { get; set; } = "#0052ff";
    public string Notes { get; set; } = string.Empty;
}