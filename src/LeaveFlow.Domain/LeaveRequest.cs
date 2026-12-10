namespace LeaveFlow.Domain;

public sealed class LeaveRequest
{
    public int Id { get; set; }
    public int EmployeeId { get; init; }
    public LeaveType Type { get; init; }
    public DateOnly Start { get; init; }
    public DateOnly End { get; init; }
    public int WorkingDays { get; init; }
    public string? Reason { get; init; }
    public LeaveStatus Status { get; private set; } = LeaveStatus.Pending;
    public int? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? DecisionNote { get; private set; }

    /// <summary>Pending and approved requests hold days against the balance; rejected and cancelled ones do not.</summary>
    public bool HoldsDays => Status is LeaveStatus.Pending or LeaveStatus.Approved;

    public bool Overlaps(DateOnly start, DateOnly end) => Start <= end && start <= End;

    public void Approve(Employee approver, Employee owner, DateTimeOffset now, string? note = null)
    {
        EnsurePending("approve");
        EnsureManagerOf(approver, owner);
        Decide(LeaveStatus.Approved, approver.Id, now, note);
    }

    public void Reject(Employee approver, Employee owner, DateTimeOffset now, string note)
    {
        EnsurePending("reject");
        EnsureManagerOf(approver, owner);
        if (string.IsNullOrWhiteSpace(note))
            throw new DomainException(ErrorCodes.NoteRequired, "A rejection needs a note for the employee.");
        Decide(LeaveStatus.Rejected, approver.Id, now, note.Trim());
    }

    /// <summary>The owner can cancel a pending request, or an approved one that has not started yet.</summary>
    public void Cancel(Employee actor, DateOnly today, DateTimeOffset now)
    {
        if (actor.Id != EmployeeId)
            throw new DomainException(ErrorCodes.NotAllowed, "Only the employee who made the request can cancel it.");
        if (Status is not (LeaveStatus.Pending or LeaveStatus.Approved))
            throw new DomainException(ErrorCodes.InvalidTransition, $"A {Status.ToString().ToLowerInvariant()} request cannot be cancelled.");
        if (Status == LeaveStatus.Approved && Start <= today)
            throw new DomainException(ErrorCodes.AlreadyStarted, "Approved leave that has already started cannot be cancelled here.");
        Decide(LeaveStatus.Cancelled, actor.Id, now, null);
    }

    private void EnsurePending(string action)
    {
        if (Status != LeaveStatus.Pending)
            throw new DomainException(ErrorCodes.InvalidTransition, $"Cannot {action} a request that is {Status.ToString().ToLowerInvariant()}.");
    }

    private static void EnsureManagerOf(Employee approver, Employee owner)
    {
        if (approver.Id == owner.Id)
            throw new DomainException(ErrorCodes.NotAllowed, "You cannot decide your own leave request.");
        if (owner.ManagerId != approver.Id)
            throw new DomainException(ErrorCodes.NotAllowed, "Only the employee's manager can decide this request.");
    }

    private void Decide(LeaveStatus status, int by, DateTimeOffset at, string? note)
    {
        Status = status;
        DecidedBy = by;
        DecidedAt = at;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
