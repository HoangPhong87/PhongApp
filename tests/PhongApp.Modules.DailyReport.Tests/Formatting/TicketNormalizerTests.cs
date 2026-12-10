using PhongApp.Modules.DailyReport.Formatting;

namespace PhongApp.Modules.DailyReport.Tests.Formatting;

public sealed class TicketNormalizerTests
{
    [Theory]
    [InlineData(" ＃282511 ", "#282511")]
    [InlineData("#282511", "#282511")]
    [InlineData("　＃282511　", "#282511")]
    [InlineData("security", "security")]
    public void ToOutput_TrimsAndUsesHalfWidthHash(string raw, string expected) =>
        Assert.Equal(expected, TicketNormalizer.ToOutput(raw));

    [Theory]
    [InlineData("＃282511", "#282511")]
    [InlineData("security", "SECURITY")]
    [InlineData("＃２８２５１１", "#282511")]
    [InlineData(" #282511　", "#282511")]
    [InlineData("282511", "#282511")]
    [InlineData("Refactor + free test", "Refactor +free test")]
    [InlineData("#1, #2", "#1,#2")]
    public void ToMatchKey_EquivalentForms_AreEqual(string a, string b) =>
        Assert.Equal(TicketNormalizer.ToMatchKey(a), TicketNormalizer.ToMatchKey(b));

    [Fact]
    public void ToMatchKey_DifferentTickets_AreDifferent() =>
        Assert.NotEqual(TicketNormalizer.ToMatchKey("#282511"), TicketNormalizer.ToMatchKey("#282512"));

    [Fact]
    public void Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => TicketNormalizer.ToOutput(null!));
        Assert.Throws<ArgumentNullException>(() => TicketNormalizer.ToMatchKey(null!));
    }

    [Theory]
    [InlineData("0.25", "0:15")]
    [InlineData("1.33", "1:20")]
    [InlineData("4", "4:00")]
    [InlineData("1.5", "1:30")]
    [InlineData("0", "0:00")]
    [InlineData("12.999", "13:00")]
    [InlineData("0.00833", "0:00")]
    [InlineData("0.0084", "0:01")]
    public void HoursText_ToHmm_RoundsToMinute(string hours, string expected) =>
        Assert.Equal(expected, HoursText.ToHmm(decimal.Parse(hours, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void HoursText_Negative_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => HoursText.ToHmm(-1m));
}
