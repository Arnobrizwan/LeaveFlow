using LeaveFlow.Domain;

namespace LeaveFlow.Tests;

public class WorkingCalendarTests
{
    private readonly WorkingCalendar _cal = WorkingCalendar.Bangladesh([new DateOnly(2027, 2, 21)]);

    [Fact]
    public void Skips_friday_and_saturday()
    {
        // Sun 7 Feb 2027 to Sat 13 Feb 2027: five working days
        Assert.Equal(5, _cal.WorkingDaysBetween(new(2027, 2, 7), new(2027, 2, 13)));
    }

    [Fact]
    public void Skips_listed_holidays()
    {
        // Sun 21 Feb 2027 is a holiday, so Sun-Thu counts four days
        Assert.Equal(4, _cal.WorkingDaysBetween(new(2027, 2, 21), new(2027, 2, 25)));
    }

    [Fact]
    public void Reversed_range_counts_zero() =>
        Assert.Equal(0, _cal.WorkingDaysBetween(new(2027, 2, 10), new(2027, 2, 9)));
}

public class LeavePolicyTests
{
    private static readonly WorkingCalendar Cal = WorkingCalendar.Bangladesh();
    private readonly LeavePolicy _policy = new(Cal);
    private readonly Employee _manager = new() { Id = 1, Name = "Manager" };
    private readonly Employee _staff = new() { Id = 2, Name = "Staff", ManagerId = 1, CasualDays = 3 };

    [Fact]
    public void Creates_pending_request_with_working_day_count()
    {
        var r = _policy.Create(_staff, LeaveType.Annual, new(2027, 3, 7), new(2027, 3, 11), "  Family trip ", []);
        Assert.Equal(LeaveStatus.Pending, r.Status);
        Assert.Equal(5, r.WorkingDays);
        Assert.Equal("Family trip", r.Reason);
    }

    [Fact]
    public void Rejects_end_before_start() => AssertCode(ErrorCodes.InvalidRange,
        () => _policy.Create(_staff, LeaveType.Annual, new(2027, 3, 11), new(2027, 3, 7), null, []));

    [Fact]
    public void Rejects_weekend_only_request() => AssertCode(ErrorCodes.NoWorkingDays,
        () => _policy.Create(_staff, LeaveType.Annual, new(2027, 3, 12), new(2027, 3, 13), null, []));

    [Fact]
    public void Rejects_request_crossing_new_year() => AssertCode(ErrorCodes.CrossesYear,
        () => _policy.Create(_staff, LeaveType.Annual, new(2027, 12, 29), new(2028, 1, 3), null, []));

    [Fact]
    public void Rejects_overlap_with_pending_request()
    {
        var first = _policy.Create(_staff, LeaveType.Annual, new(2027, 3, 7), new(2027, 3, 9), null, []);
        first.Id = 10;
        var ex = AssertCode(ErrorCodes.Overlap,
            () => _policy.Create(_staff, LeaveType.Sick, new(2027, 3, 9), new(2027, 3, 10), null, [first]));
        Assert.Contains("#10", ex.Message);
    }

    [Fact]
    public void Allows_dates_of_a_cancelled_request_again()
    {
        var first = _policy.Create(_staff, LeaveType.Annual, new(2027, 3, 7), new(2027, 3, 9), null, []);
        first.Cancel(_staff, new(2027, 3, 1), DateTimeOffset.UnixEpoch);
        var again = _policy.Create(_staff, LeaveType.Annual, new(2027, 3, 7), new(2027, 3, 9), null, [first]);
        Assert.Equal(3, again.WorkingDays);
    }

    [Fact]
    public void Pending_days_count_against_the_balance()
    {
        var first = _policy.Create(_staff, LeaveType.Casual, new(2027, 3, 7), new(2027, 3, 8), null, []);
        var ex = AssertCode(ErrorCodes.InsufficientBalance,
            () => _policy.Create(_staff, LeaveType.Casual, new(2027, 3, 14), new(2027, 3, 15), null, [first]));
        Assert.Contains("only 1", ex.Message);
    }

    [Fact]
    public void Balance_splits_used_and_pending()
    {
        var approved = _policy.Create(_staff, LeaveType.Annual, new(2027, 3, 7), new(2027, 3, 8), null, []);
        approved.Approve(_manager, _staff, DateTimeOffset.UnixEpoch);
        var pending = _policy.Create(_staff, LeaveType.Annual, new(2027, 4, 4), new(2027, 4, 4), null, [approved]);

        var b = LeavePolicy.BalanceFor(_staff, LeaveType.Annual, 2027, [approved, pending]);
        Assert.Equal((14, 2, 1, 11), (b.Allowance, b.Used, b.Pending, b.Remaining));
    }

    internal static DomainException AssertCode(string code, Action act)
    {
        var ex = Assert.Throws<DomainException>(act);
        Assert.Equal(code, ex.Code);
        return ex;
    }
}

public class LeaveRequestTransitionTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.FromHours(6));
    private readonly Employee _manager = new() { Id = 1, Name = "Manager" };
    private readonly Employee _staff = new() { Id = 2, Name = "Staff", ManagerId = 1 };
    private readonly Employee _peer = new() { Id = 3, Name = "Peer", ManagerId = 1 };

    private LeaveRequest NewRequest() =>
        new LeavePolicy(WorkingCalendar.Bangladesh()).Create(_staff, LeaveType.Annual, new(2027, 3, 7), new(2027, 3, 9), null, []);

    [Fact]
    public void Manager_can_approve()
    {
        var r = NewRequest();
        r.Approve(_manager, _staff, Now, "Enjoy");
        Assert.Equal((LeaveStatus.Approved, 1, "Enjoy"), (r.Status, r.DecidedBy!.Value, r.DecisionNote));
    }

    [Fact]
    public void Peer_cannot_approve() =>
        LeavePolicyTests.AssertCode(ErrorCodes.NotAllowed, () => NewRequest().Approve(_peer, _staff, Now));

    [Fact]
    public void Nobody_approves_their_own_request() =>
        LeavePolicyTests.AssertCode(ErrorCodes.NotAllowed, () => NewRequest().Approve(_staff, _staff, Now));

    [Fact]
    public void Rejection_needs_a_note() =>
        LeavePolicyTests.AssertCode(ErrorCodes.NoteRequired, () => NewRequest().Reject(_manager, _staff, Now, "  "));

    [Fact]
    public void Cannot_approve_twice()
    {
        var r = NewRequest();
        r.Approve(_manager, _staff, Now);
        LeavePolicyTests.AssertCode(ErrorCodes.InvalidTransition, () => r.Approve(_manager, _staff, Now));
    }

    [Fact]
    public void Owner_can_cancel_approved_leave_before_it_starts()
    {
        var r = NewRequest();
        r.Approve(_manager, _staff, Now);
        r.Cancel(_staff, new(2027, 3, 6), Now);
        Assert.Equal(LeaveStatus.Cancelled, r.Status);
    }

    [Fact]
    public void Approved_leave_that_started_cannot_be_cancelled()
    {
        var r = NewRequest();
        r.Approve(_manager, _staff, Now);
        LeavePolicyTests.AssertCode(ErrorCodes.AlreadyStarted, () => r.Cancel(_staff, new(2027, 3, 7), Now));
    }

    [Fact]
    public void Only_owner_can_cancel() =>
        LeavePolicyTests.AssertCode(ErrorCodes.NotAllowed, () => NewRequest().Cancel(_manager, new(2027, 3, 1), Now));

    [Fact]
    public void Rejected_request_cannot_be_cancelled()
    {
        var r = NewRequest();
        r.Reject(_manager, _staff, Now, "Busy week");
        LeavePolicyTests.AssertCode(ErrorCodes.InvalidTransition, () => r.Cancel(_staff, new(2027, 3, 1), Now));
    }
}
