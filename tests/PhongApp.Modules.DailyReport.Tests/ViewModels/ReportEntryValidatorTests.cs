using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Tests.ViewModels;

public sealed class ReportEntryValidatorTests
{
    [Theory]
    [InlineData("1,5", 1.5)]
    [InlineData("1.5", 1.5)]
    [InlineData(" 4 ", 4)]
    [InlineData("0.25", 0.25)]
    [InlineData("-1", -1)]
    public void HoursParser_ValidNumber_Parses(string text, double expected)
    {
        Assert.True(HoursParser.TryParse(text, out var hours));
        Assert.Equal((decimal)expected, hours);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("1.000,5")]
    [InlineData("1e2")]
    public void HoursParser_Invalid_ReturnsFalse(string? text) =>
        Assert.False(HoursParser.TryParse(text, out _));

    [Fact]
    public void Validate_ValidRows_BuildsNormalizedEntries()
    {
        var result = ReportEntryValidator.Validate([new(" ＃282511 ", "4"), new("#282512", "1,5")]);

        Assert.True(result.IsValid);
        Assert.Null(result.FormError);
        Assert.Equal(2, result.RowErrors.Count);
        Assert.Collection(
            result.Entries,
            e => Assert.Equal(("#282511", 4m), (e.Ticket, e.Hours)),
            e => Assert.Equal(("#282512", 1.5m), (e.Ticket, e.Hours)));
    }

    [Fact]
    public void Validate_HoursOutOfRange_ErrorOnEachRow()
    {
        var result = ReportEntryValidator.Validate([new("#1", "0"), new("#2", "-1"), new("#3", "25"), new("#4", "24")]);

        Assert.False(result.IsValid);
        Assert.NotNull(result.RowErrors[0].HoursError);
        Assert.NotNull(result.RowErrors[1].HoursError);
        Assert.NotNull(result.RowErrors[2].HoursError);
        Assert.Null(result.RowErrors[3].HoursError);
        Assert.Equal(["#4"], result.Entries.Select(e => e.Ticket));
    }

    [Fact]
    public void Validate_HoursNotNumber_Error()
    {
        var result = ReportEntryValidator.Validate([new("#1", "abc")]);

        Assert.Equal("Số giờ không hợp lệ", result.RowErrors[0].HoursError);
    }

    [Fact]
    public void Validate_TicketWithoutHours_RowSkippedWithoutError()
    {
        var result = ReportEntryValidator.Validate([new("#1", "4"), new("#2", " ")]);

        Assert.True(result.IsValid);
        Assert.Equal(new RowError(1, null, null), result.RowErrors[1]);
        Assert.Equal(["#1"], result.Entries.Select(e => e.Ticket));
    }

    [Fact]
    public void Validate_HoursWithoutTicket_Error()
    {
        var result = ReportEntryValidator.Validate([new("  ", "1")]);

        Assert.Equal("Hãy nhập mã ticket", result.RowErrors[0].TicketError);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_ActionKept()
    {
        var result = ReportEntryValidator.Validate([new("#1", "1", WorkAction.Research)]);

        Assert.Equal(WorkAction.Research, Assert.Single(result.Entries).Action);
    }

    [Theory]
    [InlineData("#282511", "＃282511")]
    [InlineData("282511", "#282511 mô tả")]
    [InlineData("#1, #2", "1,2")]
    public void Validate_DuplicateByExcelLabel_ErrorOnSecondRowOnly(string first, string second)
    {
        var result = ReportEntryValidator.Validate([new(first, "1"), new(second, "1")]);

        Assert.Null(result.RowErrors[0].TicketError);
        Assert.Equal("Mã ticket bị trùng", result.RowErrors[1].TicketError);
        Assert.Single(result.Entries);
    }

    [Fact]
    public void Validate_TotalOver24_FormError()
    {
        var result = ReportEntryValidator.Validate([new("#1", "13"), new("#2", "12")]);

        Assert.Equal("Tổng giờ vượt quá 24", result.FormError);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_NothingEntered_InvalidWithoutVisibleError()
    {
        var result = ReportEntryValidator.Validate([new("", ""), new(null!, null!)]);

        Assert.All(result.RowErrors, e => Assert.Equal((null, null), (e.TicketError, e.HoursError)));
        Assert.Null(result.FormError);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_FixedRowWithHours_FirstEntryVerbatim()
    {
        var result = ReportEntryValidator.Validate(new ReportInput([new("#1", "4")], " Refactor + free test ", "2"));

        Assert.True(result.IsValid);
        Assert.Collection(
            result.Entries,
            e => Assert.Equal(("Refactor + free test", 2m, true), (e.Ticket, e.Hours, e.IsFixed)),
            e => Assert.Equal(("#1", 4m, false), (e.Ticket, e.Hours, e.IsFixed)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    public void Validate_FixedRowWithoutHours_Omitted(string hours)
    {
        var result = ReportEntryValidator.Validate(new ReportInput([new("#1", "4")], "Refactor", hours));

        Assert.True(result.IsValid);
        Assert.Equal(["#1"], result.Entries.Select(e => e.Ticket));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("25")]
    public void Validate_FixedHoursInvalid_FixedError(string hours)
    {
        var result = ReportEntryValidator.Validate(new ReportInput([new("#1", "4")], "Refactor", hours));

        Assert.NotNull(result.FixedHoursError);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_FixedCountsInTotalAndDuplicates()
    {
        var total = ReportEntryValidator.Validate(new ReportInput([new("#1", "20")], "Refactor", "5"));
        var duplicate = ReportEntryValidator.Validate(new ReportInput([new("Refactor", "1")], "Refactor", "5"));

        Assert.Equal("Tổng giờ vượt quá 24", total.FormError);
        Assert.Equal("Mã ticket bị trùng", duplicate.RowErrors[0].TicketError);
    }

    [Theory]
    [InlineData(LeaveKind.Am, "", "AM休")]
    [InlineData(LeaveKind.Hours, "", "休み")]
    [InlineData(LeaveKind.Hours, "2", "2時間休み")]
    [InlineData(LeaveKind.Errand, "9", "用事")]
    public void Validate_LeaveOnly_ValidWithNote(LeaveKind leave, string hours, string note)
    {
        var result = ReportEntryValidator.Validate(new ReportInput([new("", "")], Leave: leave, LeaveHoursText: hours));

        Assert.True(result.IsValid);
        Assert.Empty(result.Entries);
        Assert.Equal(note, result.LeaveNote);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("25")]
    public void Validate_LeaveHoursInvalid_LeaveError(string hours)
    {
        var result = ReportEntryValidator.Validate(new ReportInput([new("#1", "4")], Leave: LeaveKind.Hours, LeaveHoursText: hours));

        Assert.NotNull(result.LeaveHoursError);
        Assert.False(result.IsValid);
    }
}
