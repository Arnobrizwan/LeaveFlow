namespace LeaveFlow.Domain;

/// <summary>A business rule was broken. <see cref="Code"/> is stable and safe to show to API clients.</summary>
public sealed class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public static class ErrorCodes
{
    public const string InvalidRange = "invalid_range";
    public const string NoWorkingDays = "no_working_days";
    public const string CrossesYear = "crosses_year";
    public const string Overlap = "overlap";
    public const string InsufficientBalance = "insufficient_balance";
    public const string InvalidTransition = "invalid_transition";
    public const string NotAllowed = "not_allowed";
    public const string NoteRequired = "note_required";
    public const string AlreadyStarted = "already_started";
}
