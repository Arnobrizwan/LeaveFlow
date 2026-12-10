namespace LeaveFlow.Domain;

public sealed record LeaveBalance(LeaveType Type, int Allowance, int Used, int Pending)
{
    public int Remaining => Allowance - Used - Pending;
}

/// <summary>Checks a new request against the calendar, the employee's existing requests and their balance.</summary>
public sealed class LeavePolicy(WorkingCalendar calendar)
{
    public LeaveRequest Create(Employee employee, LeaveType type, DateOnly start, DateOnly end, string? reason,
        IReadOnlyCollection<LeaveRequest> existing)
    {
        if (end < start)
            throw new DomainException(ErrorCodes.InvalidRange, "The end date is before the start date.");
        if (start.Year != end.Year)
            throw new DomainException(ErrorCodes.CrossesYear, "Split leave that crosses into a new year into two requests.");

        var days = calendar.WorkingDaysBetween(start, end);
        if (days == 0)
            throw new DomainException(ErrorCodes.NoWorkingDays, "The selected dates contain no working days.");

        var clash = existing.FirstOrDefault(r => r.EmployeeId == employee.Id && r.HoldsDays && r.Overlaps(start, end));
        if (clash is not null)
            throw new DomainException(ErrorCodes.Overlap, $"These dates overlap request #{clash.Id} ({clash.Start:yyyy-MM-dd} to {clash.End:yyyy-MM-dd}).");

        var balance = BalanceFor(employee, type, start.Year, existing);
        if (days > balance.Remaining)
            throw new DomainException(ErrorCodes.InsufficientBalance, $"This needs {days} day(s) but only {balance.Remaining} {type.ToString().ToLowerInvariant()} day(s) are left.");

        return new LeaveRequest
        {
            EmployeeId = employee.Id,
            Type = type,
            Start = start,
            End = end,
            WorkingDays = days,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
        };
    }

    public static LeaveBalance BalanceFor(Employee employee, LeaveType type, int year, IEnumerable<LeaveRequest> existing)
    {
        var mine = existing.Where(r => r.EmployeeId == employee.Id && r.Type == type && r.Start.Year == year).ToList();
        return new LeaveBalance(
            type,
            employee.AllowanceFor(type),
            mine.Where(r => r.Status == LeaveStatus.Approved).Sum(r => r.WorkingDays),
            mine.Where(r => r.Status == LeaveStatus.Pending).Sum(r => r.WorkingDays));
    }
}
