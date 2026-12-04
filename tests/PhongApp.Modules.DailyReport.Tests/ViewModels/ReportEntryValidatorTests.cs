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
        var result = ReportEntryValidator.Validate([new("#1", "abc"), new("#2", "")]);

        Assert.Equal("Số giờ không hợp lệ", result.RowErrors[0].HoursError);
        Assert.Equal("Hãy nhập số giờ", result.RowErrors[1].HoursError);
    }

    [Fact]
    public void Validate_EmptyTicket_Error()
    {
        var result = ReportEntryValidator.Validate([new("  ", "1")]);

        Assert.Equal("Hãy nhập mã ticket", result.RowErrors[0].TicketError);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_DuplicateByMatchKey_ErrorOnSecondRowOnly()
    {
        var result = ReportEntryValidator.Validate([new("#282511", "1"), new("＃282511", "1")]);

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
    public void Validate_NoRows_FormError()
    {
        var result = ReportEntryValidator.Validate([]);

        Assert.Equal("Cần ít nhất 1 dòng", result.FormError);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_NullTicketOrHours_TreatedAsEmpty()
    {
        var result = ReportEntryValidator.Validate([new(null!, null!)]);

        Assert.NotNull(result.RowErrors[0].TicketError);
        Assert.NotNull(result.RowErrors[0].HoursError);
    }
}
