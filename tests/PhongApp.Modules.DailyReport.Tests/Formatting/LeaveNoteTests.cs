using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.Tests.Formatting;

public sealed class LeaveNoteTests
{
    [Theory]
    [InlineData(LeaveKind.None, null, "")]
    [InlineData(LeaveKind.Am, null, "AM休")]
    [InlineData(LeaveKind.Pm, null, "PM休")]
    [InlineData(LeaveKind.Errand, null, "用事")]
    [InlineData(LeaveKind.Hours, null, "休み")]
    [InlineData(LeaveKind.Hours, "0", "休み")]
    [InlineData(LeaveKind.Hours, "2", "2時間休み")]
    [InlineData(LeaveKind.Hours, "1.5", "1.5時間休み")]
    public void Build_Kind_ReturnsNote(LeaveKind kind, string? hours, string expected) =>
        Assert.Equal(
            expected,
            LeaveNote.Build(kind, hours is null ? null : decimal.Parse(hours, System.Globalization.CultureInfo.InvariantCulture)));
}
