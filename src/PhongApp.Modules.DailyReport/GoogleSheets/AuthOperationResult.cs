namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Outcome of a sign-in or import; <see cref="Message"/> is user-facing (Vietnamese) on failure.</summary>
public sealed record AuthOperationResult(bool Success, AuthErrorCode Error, string? Message)
{
    public static AuthOperationResult Ok { get; } = new(true, AuthErrorCode.None, null);

    public static AuthOperationResult Fail(AuthErrorCode error, string message) => new(false, error, message);
}
