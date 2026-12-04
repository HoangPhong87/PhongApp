using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Submit;

namespace PhongApp.Modules.DailyReport.Tests.Submit;

public sealed class ExcelOnlyPolicyTests
{
    [Theory]
    [InlineData(new[] { PrecheckIssueCode.GoogleNotSignedIn }, true)]
    [InlineData(new[] { PrecheckIssueCode.GoogleNetworkError, PrecheckIssueCode.GoogleForbidden }, true)]
    [InlineData(new[] { PrecheckIssueCode.GoogleAuthExpired }, true)]
    [InlineData(new[] { PrecheckIssueCode.GoogleAuthExpired, PrecheckIssueCode.TabNotFound }, false)]
    [InlineData(new[] { PrecheckIssueCode.SpreadsheetNotFound }, false)]
    [InlineData(new PrecheckIssueCode[0], false)]
    public void IsEligible_SheetIssues(PrecheckIssueCode[] codes, bool expected) =>
        Assert.Equal(expected, ExcelOnlyPolicy.IsEligible(Result(SubmitOutcome.PrecheckFailed, [.. codes.Select(c => Issue(IssueTarget.Sheet, c))])));

    [Fact]
    public void IsEligible_ExcelIssueToo_False() =>
        Assert.False(ExcelOnlyPolicy.IsEligible(Result(
            SubmitOutcome.PrecheckFailed,
            [Issue(IssueTarget.Sheet, PrecheckIssueCode.GoogleNotSignedIn), Issue(IssueTarget.Excel, PrecheckIssueCode.ExcelCellNotEmpty)])));

    [Fact]
    public void IsEligible_GoogleCodeMarkedExcel_False() =>
        Assert.False(ExcelOnlyPolicy.IsEligible(Result(SubmitOutcome.PrecheckFailed, [Issue(IssueTarget.Excel, PrecheckIssueCode.GoogleNotSignedIn)])));

    [Theory]
    [InlineData(SubmitOutcome.Success)]
    [InlineData(SubmitOutcome.WriteFailed)]
    [InlineData(SubmitOutcome.PartiallyWritten)]
    public void IsEligible_NotPrecheckFailed_False(SubmitOutcome outcome) =>
        Assert.False(ExcelOnlyPolicy.IsEligible(Result(outcome, [Issue(IssueTarget.Sheet, PrecheckIssueCode.GoogleNetworkError)])));

    [Fact]
    public void IsEligible_Null_Throws() => Assert.Throws<ArgumentNullException>(() => ExcelOnlyPolicy.IsEligible(null!));

    private static SubmitResult Result(SubmitOutcome outcome, IReadOnlyList<PrecheckIssue> issues) =>
        new(outcome, TargetStatus.NotAttempted, TargetStatus.NotAttempted, issues, "");

    private static PrecheckIssue Issue(IssueTarget target, PrecheckIssueCode code) => new(target, code, "m");
}
