using LeaveFlow.Domain;

namespace LeaveFlow.Api.Endpoints;

public sealed record CreateLeaveRequest(LeaveType Type, DateOnly Start, DateOnly End, string? Reason);
public sealed record DecisionRequest(string? Note);

public sealed record LeaveRequestDto(int Id, int EmployeeId, string EmployeeName, LeaveType Type, DateOnly Start, DateOnly End,
    int WorkingDays, string? Reason, LeaveStatus Status, int? DecidedBy, DateTimeOffset? DecidedAt, string? DecisionNote);

public sealed record EmployeeDto(int Id, string Name, int? ManagerId);
