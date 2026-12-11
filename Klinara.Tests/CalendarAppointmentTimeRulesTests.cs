using Klinara.Web.Services;

namespace Klinara.Tests;

public sealed class CalendarAppointmentTimeRulesTests
{
    [Fact]
    public void AdjustEndAfterStartChange_UsesThirtyMinutesForDefaultDuration()
    {
        var previousStart = new DateTime(2027, 1, 8, 10, 0, 0);
        var previousEnd = previousStart.AddMinutes(30);
        var newStart = new DateTime(2027, 1, 9, 11, 15, 0);

        var newEnd = CalendarAppointmentTimeRules.AdjustEndAfterStartChange(
            newStart, previousStart, previousEnd, endWasCustomized: false);

        Assert.Equal(newStart.AddMinutes(30), newEnd);
    }

    [Fact]
    public void AdjustEndAfterStartChange_PreservesValidCustomDuration()
    {
        var previousStart = new DateTime(2027, 1, 8, 10, 0, 0);
        var previousEnd = previousStart.AddMinutes(60);
        var newStart = new DateTime(2027, 1, 9, 11, 15, 0);

        var newEnd = CalendarAppointmentTimeRules.AdjustEndAfterStartChange(
            newStart, previousStart, previousEnd, endWasCustomized: true);

        Assert.Equal(newStart.AddMinutes(60), newEnd);
    }

    [Fact]
    public void IsDurationValid_EnforcesFifteenMinuteMinimum()
    {
        var start = new DateTime(2027, 1, 8, 10, 0, 0);

        Assert.False(CalendarAppointmentTimeRules.IsDurationValid(start, start.AddMinutes(14)));
        Assert.True(CalendarAppointmentTimeRules.IsDurationValid(start, start.AddMinutes(15)));
        Assert.False(CalendarAppointmentTimeRules.IsDurationValid(start, start));
    }
}
