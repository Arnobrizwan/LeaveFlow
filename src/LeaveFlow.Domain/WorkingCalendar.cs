namespace LeaveFlow.Domain;

/// <summary>Counts working days between two dates, skipping weekend days and listed holidays.</summary>
public sealed class WorkingCalendar(IEnumerable<DayOfWeek> weekend, IEnumerable<DateOnly>? holidays = null)
{
    private readonly HashSet<DayOfWeek> _weekend = [.. weekend];
    private readonly HashSet<DateOnly> _holidays = [.. holidays ?? []];

    /// <summary>Friday and Saturday weekend, as in most Bangladesh offices.</summary>
    public static WorkingCalendar Bangladesh(IEnumerable<DateOnly>? holidays = null) =>
        new([DayOfWeek.Friday, DayOfWeek.Saturday], holidays);

    public bool IsWorkingDay(DateOnly day) => !_weekend.Contains(day.DayOfWeek) && !_holidays.Contains(day);

    public int WorkingDaysBetween(DateOnly start, DateOnly end)
    {
        if (end < start) return 0;
        var count = 0;
        for (var d = start; d <= end; d = d.AddDays(1))
            if (IsWorkingDay(d)) count++;
        return count;
    }
}
