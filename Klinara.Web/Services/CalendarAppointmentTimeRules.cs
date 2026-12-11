namespace Klinara.Web.Services;

public static class CalendarAppointmentTimeRules
{
    public const int DefaultDurationMinutes = 30;
    public const int MinimumDurationMinutes = 15;

    public static DateTime AdjustEndAfterStartChange(
        DateTime newStart,
        DateTime previousStart,
        DateTime previousEnd,
        bool endWasCustomized)
    {
        var duration = endWasCustomized
            ? previousEnd - previousStart
            : TimeSpan.FromMinutes(DefaultDurationMinutes);

        if (duration < TimeSpan.FromMinutes(MinimumDurationMinutes))
            duration = TimeSpan.FromMinutes(DefaultDurationMinutes);

        return newStart.Add(duration);
    }

    public static bool IsDurationValid(DateTime start, DateTime end) =>
        end > start && end - start >= TimeSpan.FromMinutes(MinimumDurationMinutes);
}
