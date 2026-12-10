using PhongApp.Modules.DailyReport.Formatting;

namespace PhongApp.Modules.DailyReport.Tests.Formatting;

public sealed class WorkItemClassifierTests
{
    private const string TicketFormat = "＃{value}";
    private const string BugFormat = "バーグ＃{value}";

    [Theory]
    [InlineData("111222", WorkKind.Ticket, "111222")]
    [InlineData("#111222", WorkKind.Ticket, "111222")]
    [InlineData("＃111222", WorkKind.Ticket, "111222")]
    [InlineData("# 111222", WorkKind.Ticket, "111222")]
    [InlineData("#111222 支払終了取消申請の対応", WorkKind.Ticket, "111222")]
    [InlineData("bug 333444", WorkKind.Bug, "333444")]
    [InlineData("Bug#333444", WorkKind.Bug, "333444")]
    [InlineData("バグ: 333444", WorkKind.Bug, "333444")]
    [InlineData("バーグ-333444", WorkKind.Bug, "333444")]
    [InlineData("bug login sai", WorkKind.Text, "bug login sai")]
    [InlineData("bug 333444 sua lai", WorkKind.Text, "bug 333444 sua lai")]
    [InlineData("8 gio hop", WorkKind.Text, "8 gio hop")]
    [InlineData("支払終了取消申請", WorkKind.Text, "支払終了取消申請")]
    [InlineData(" 本社の研修に参加します。 ", WorkKind.Sentence, "本社の研修に参加します。")]
    [InlineData("#282511のフィードバック を対応します。", WorkKind.Sentence, "#282511のフィードバック を対応します。")]
    public void Classify_Label_ReturnsKindAndValue(string label, WorkKind kind, string value) =>
        Assert.Equal((kind, value), WorkItemClassifier.Classify(label));

    [Fact]
    public void Classify_SentenceNotAllowed_FallsBackToTicket() =>
        Assert.Equal((WorkKind.Ticket, "282511"), WorkItemClassifier.Classify("#282511のフィードバック を対応します。", allowSentence: false));

    [Theory]
    [InlineData("#277899, 277900, 277891", new[] { "#277899", "277900", "277891" })]
    [InlineData("#1，#2、bug 3", new[] { "#1", "#2", "bug 3" })]
    [InlineData("会議、レビュー", new[] { "会議、レビュー" })]
    [InlineData("会議、#1の確認をします。", new[] { "会議、#1の確認をします。" })]
    [InlineData("  ", new string[0])]
    public void SplitParts_Label_SplitsOnlyWhenTicketOrBugFound(string label, string[] expected) =>
        Assert.Equal(expected, WorkItemClassifier.SplitParts(label));

    [Theory]
    [InlineData("111222", "＃111222")]
    [InlineData("#111222 sua man hinh", "＃111222")]
    [InlineData("bug 333444", "バーグ＃333444")]
    [InlineData("支払終了取消申請", "支払終了取消申請")]
    [InlineData("#277899, 277900, bug 1", "＃277899, ＃277900, バーグ＃1")]
    public void ToSheetLabel_Label_UsesFormatOfEachKind(string label, string expected) =>
        Assert.Equal(expected, WorkItemClassifier.ToSheetLabel(label, TicketFormat, BugFormat, ", "));

    [Theory]
    [InlineData("111222", "#111222")]
    [InlineData("＃111222", "#111222")]
    [InlineData("#111222 sua man hinh", "#111222")]
    [InlineData("#282511のフィードバック を対応します。", "#282511")]
    [InlineData("#277899, 277900, 277891", "#277899, #277900, #277891")]
    [InlineData("bug 278200", "bug 278200")]
    [InlineData("AIのミーティング", "AIのミーティング")]
    [InlineData("本社のグローアップ研修に参加します。", "本社のグローアップ研修に参加します。")]
    public void ToExcelLabel_Label_ReturnsCanonicalTaskName(string label, string expected) =>
        Assert.Equal(expected, WorkItemClassifier.ToExcelLabel(label));

    [Fact]
    public void Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => WorkItemClassifier.Classify(null!));
        Assert.Throws<ArgumentNullException>(() => WorkItemClassifier.ToExcelLabel(null!));
    }
}
