namespace LeaveFlow.Domain;

public sealed class Employee
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public int? ManagerId { get; init; }

    /// <summary>Yearly allowance in working days, per leave type.</summary>
    public int AnnualDays { get; init; } = 14;
    public int SickDays { get; init; } = 10;
    public int CasualDays { get; init; } = 10;

    public int AllowanceFor(LeaveType type) => type switch
    {
        LeaveType.Annual => AnnualDays,
        LeaveType.Sick => SickDays,
        LeaveType.Casual => CasualDays,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}
