using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Submit;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Tests.ViewModels;

public sealed class ReportPopupViewModelTests
{
    private static readonly DateOnly _dec03 = new(2026, 12, 3);

    private readonly IDailyReportSettingsAccessor _settings = Substitute.For<IDailyReportSettingsAccessor>();
    private readonly IDailyReportSubmitter _submitter = Substitute.For<IDailyReportSubmitter>();
    private readonly InMemoryReportDraftStore _drafts = new();
    private readonly IRecentTicketsStore _recent = Substitute.For<IRecentTicketsStore>();
    private readonly ReportPopupViewModel _vm;

    public ReportPopupViewModelTests()
    {
        _settings.Load().Returns(new DailyReportSettings());
        _recent.Load().Returns([]);
        _vm = new ReportPopupViewModel(
            new ReportFormatter(), _settings, _submitter, _drafts, _recent, Substitute.For<IClipboard>(), Substitute.For<IUserNotifier>(),
            NullLogger<ReportPopupViewModel>.Instance);
    }

    [Fact]
    public void Initialize_NoDraft_OneEmptyRowAndCannotSubmit()
    {
        _vm.Initialize(_dec03);

        Assert.Equal(_dec03, _vm.ReportDate);
        Assert.Equal("Báo cáo ngày 2026-12-03 (Thu)", _vm.Title);
        var row = Assert.Single(_vm.Rows);
        Assert.Equal(("", ""), (row.Ticket, row.HoursText));
        Assert.False(_vm.SubmitCommand.CanExecute(null));
        Assert.Equal("0:00", _vm.TotalText);
    }

    [Fact]
    public void Initialize_BlankRow_ShowsNoInlineErrors()
    {
        _vm.Initialize(_dec03);

        Assert.Null(_vm.Rows[0].TicketError);
        Assert.Null(_vm.Rows[0].HoursError);
        Assert.Null(_vm.FormError);
    }

    [Fact]
    public void Typing_UpdatesPreviewTotalAndCanSubmit()
    {
        _vm.Initialize(_dec03);
        var changed = new List<string?>();
        _vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _vm.Rows[0].Ticket = "#282511";
        _vm.Rows[0].HoursText = "4";

        Assert.Contains(nameof(ReportPopupViewModel.PreviewSheetText), changed);
        Assert.Contains("＃282511 を対応します。", _vm.PreviewSheetText, StringComparison.Ordinal);
        Assert.True(_vm.SubmitCommand.CanExecute(null));

        _vm.AddRowCommand.Execute(null);
        Assert.True(_vm.SubmitCommand.CanExecute(null));
        _vm.Rows[1].Ticket = "#282512";
        _vm.Rows[1].HoursText = "4";

        Assert.Contains("#282512 → 4:00", _vm.PreviewExcelSummary, StringComparison.Ordinal);
        Assert.Equal("8:00", _vm.TotalText);
        Assert.True(_vm.SubmitCommand.CanExecute(null));
    }

    [Fact]
    public void InvalidHours_ShowsInlineErrorAndBlocksSubmit()
    {
        _vm.Initialize(_dec03);

        _vm.Rows[0].Ticket = "#1";
        _vm.Rows[0].HoursText = "25";

        Assert.NotNull(_vm.Rows[0].HoursError);
        Assert.Null(_vm.Rows[0].TicketError);
        Assert.False(_vm.SubmitCommand.CanExecute(null));
    }

    [Fact]
    public void DuplicateTicket_ErrorOnSecondRow()
    {
        _vm.Initialize(_dec03);
        _vm.Rows[0].Ticket = "#282511";
        _vm.Rows[0].HoursText = "1";
        _vm.AddRowCommand.Execute(null);

        _vm.Rows[1].Ticket = "＃282511";
        _vm.Rows[1].HoursText = "1";

        Assert.Null(_vm.Rows[0].TicketError);
        Assert.Equal("Mã ticket bị trùng", _vm.Rows[1].TicketError);
    }

    [Fact]
    public void TotalOver24_FormError()
    {
        _vm.Initialize(_dec03);
        SetRow(0, "#1", "13");
        _vm.AddRowCommand.Execute(null);
        SetRow(1, "#2", "12");

        Assert.Equal("Tổng giờ vượt quá 24", _vm.FormError);
        Assert.False(_vm.SubmitCommand.CanExecute(null));
    }

    [Fact]
    public void RemoveLastRow_CannotSubmitThenAddRowAddsEmptyRow()
    {
        _vm.Initialize(_dec03);

        _vm.RemoveRowCommand.Execute(_vm.Rows[0]);

        Assert.Empty(_vm.Rows);
        Assert.Null(_vm.FormError);
        Assert.False(_vm.SubmitCommand.CanExecute(null));

        _vm.AddRowCommand.Execute(null);
        Assert.Single(_vm.Rows);
        Assert.Null(_vm.FormError);
    }

    [Fact]
    public void RemovedRow_NoLongerTriggersRecompute()
    {
        _vm.Initialize(_dec03);
        var removed = _vm.Rows[0];
        _vm.AddRowCommand.Execute(null);
        SetRow(1, "#2", "2");
        _vm.RemoveRowCommand.Execute(removed);

        removed.Ticket = "#999";
        removed.HoursText = "30";

        Assert.Equal("2:00", _vm.TotalText);
        Assert.True(_vm.SubmitCommand.CanExecute(null));
    }

    [Fact]
    public void Cancel_SavesDraftAndRaisesCloseRequested()
    {
        _vm.Initialize(_dec03);
        SetRow(0, "#282511", "4");
        var closed = 0;
        _vm.CloseRequested += (_, _) => closed++;

        _vm.CancelCommand.Execute(null);

        Assert.Equal(1, closed);
        var draft = _drafts.Find(_dec03);
        Assert.NotNull(draft);
        Assert.Equal([new EntryInput("#282511", "4")], draft.Rows);
    }

    [Fact]
    public void SaveDraft_KeepsRowsWithoutClosing()
    {
        _vm.Initialize(_dec03);
        SetRow(0, "#282511", "4");
        var closed = 0;
        _vm.CloseRequested += (_, _) => closed++;

        _vm.SaveDraft();

        Assert.Equal(0, closed);
        Assert.Equal([new EntryInput("#282511", "4")], _drafts.Find(_dec03)!.Rows);
    }

    [Fact]
    public void Initialize_SameDateAfterCancel_RestoresRows()
    {
        _vm.Initialize(_dec03);
        SetRow(0, "#282511", "4");
        _vm.AddRowCommand.Execute(null);
        SetRow(1, "#282512", "abc");
        _vm.CancelCommand.Execute(null);

        _vm.Initialize(_dec03);

        Assert.Equal(["#282511", "#282512"], _vm.Rows.Select(r => r.Ticket));
        Assert.Equal("abc", _vm.Rows[1].HoursText);
        Assert.NotNull(_vm.Rows[1].HoursError);
        Assert.Equal("4:00", _vm.TotalText);
    }

    [Fact]
    public void Initialize_DifferentDate_FreshRow()
    {
        _vm.Initialize(_dec03);
        SetRow(0, "#282511", "4");
        _vm.CancelCommand.Execute(null);

        _vm.Initialize(new DateOnly(2026, 12, 4));

        var row = Assert.Single(_vm.Rows);
        Assert.Equal("", row.Ticket);
        Assert.Equal("Báo cáo ngày 2026-12-04 (Fri)", _vm.Title);
    }

    [Fact]
    public void InvalidTemplate_PreviewShowsErrorInsteadOfThrowing()
    {
        _settings.Load().Returns(new DailyReportSettings { Template = "no token" });
        _vm.Initialize(_dec03);

        SetRow(0, "#1", "1");

        Assert.StartsWith("Không tạo được xem trước", _vm.PreviewSheetText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Submit_CallsSubmitterWithEntries()
    {
        _vm.Initialize(_dec03);
        SetRow(0, "＃282511", "4");
        _submitter.SubmitAsync(Arg.Any<DailyReportData>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitResult(SubmitOutcome.Success, TargetStatus.Written, TargetStatus.Written, [], ""));

        await _vm.SubmitCommand.ExecuteAsync(null);

        await _submitter.Received(1).SubmitAsync(
            Arg.Is<DailyReportData>(d => d.Date == _dec03 && d.Entries.Single().Ticket == "#282511" && d.Entries.Single().Hours == 4m),
            Arg.Any<CancellationToken>());
        Assert.False(_vm.IsSubmitting);
    }

    [Fact]
    public void IsSubmitting_DisablesSubmit()
    {
        _vm.Initialize(_dec03);
        SetRow(0, "#1", "1");

        _vm.IsSubmitting = true;

        Assert.False(_vm.SubmitCommand.CanExecute(null));
    }

    [Fact]
    public void DraftStore_ClearAndOtherDate()
    {
        var store = new InMemoryReportDraftStore();
        store.Save(new ReportDraft(_dec03, [new EntryInput("#1", "1")]));

        Assert.Null(store.Find(new DateOnly(2026, 12, 4)));
        Assert.NotNull(store.Find(_dec03));

        store.Clear();
        Assert.Null(store.Find(_dec03));
    }

    [Fact]
    public void Initialize_NoDraft_PrefillsRecentTicketsWithoutHours()
    {
        _recent.Load().Returns([new RecentTicket("#1", WorkAction.Task), new RecentTicket("#2", WorkAction.Research)]);

        _vm.Initialize(_dec03);

        Assert.Equal(
            [("#1", "", WorkAction.Task), ("#2", "", WorkAction.Research)],
            _vm.Rows.Select(r => (r.Ticket, r.HoursText, r.Action)));
        Assert.All(_vm.Rows, r => Assert.Null(r.HoursError));
        Assert.False(_vm.SubmitCommand.CanExecute(null));

        _vm.Rows[1].HoursText = "3";

        Assert.Equal("＃2 を調査します。", PreviewWorkLines());
        Assert.True(_vm.SubmitCommand.CanExecute(null));
    }

    [Fact]
    public void Initialize_DraftWinsOverRecent()
    {
        _recent.Load().Returns([new RecentTicket("#1", WorkAction.Task)]);
        _drafts.Save(new ReportDraft(_dec03, [new EntryInput("#9", "2", WorkAction.Research)], "1", LeaveKind.Hours, "2"));

        _vm.Initialize(_dec03);

        var row = Assert.Single(_vm.Rows);
        Assert.Equal(("#9", "2", WorkAction.Research), (row.Ticket, row.HoursText, row.Action));
        Assert.Equal(LeaveKind.Hours, _vm.Leave);
        Assert.Equal("2", _vm.LeaveHoursText);
        Assert.Equal("1", _vm.FixedHoursText);
    }

    [Fact]
    public void ResearchToggle_PreviewUsesResearchVerb()
    {
        _vm.Initialize(_dec03);
        SetRow(0, "1", "2");

        _vm.Rows[0].IsResearch = true;

        Assert.Equal(WorkAction.Research, _vm.Rows[0].Action);
        Assert.False(_vm.Rows[0].IsTask);
        Assert.Equal("＃1 を調査します。", PreviewWorkLines());
    }

    [Fact]
    public void FixedRow_FromSettings_FirstLineAndTotal()
    {
        _settings.Load().Returns(new DailyReportSettings { FixedTaskLabel = " Fixed work " });
        _vm.Initialize(_dec03);
        Assert.True(_vm.HasFixedRow);
        Assert.Equal("Fixed work", _vm.FixedLabel);
        SetRow(0, "1", "4");

        _vm.FixedHoursText = "2";

        Assert.Equal("Fixed work を対応します。\n＃1 を対応します。", PreviewWorkLines());
        Assert.Equal("6:00", _vm.TotalText);
    }

    [Fact]
    public void FixedRow_NoLabel_Hidden()
    {
        _vm.Initialize(_dec03);

        Assert.False(_vm.HasFixedRow);
    }

    [Fact]
    public void FixedHoursInvalid_ErrorAndCannotSubmit()
    {
        _settings.Load().Returns(new DailyReportSettings { FixedTaskLabel = "Fixed" });
        _vm.Initialize(_dec03);
        SetRow(0, "1", "4");

        _vm.FixedHoursText = "abc";

        Assert.Equal("Số giờ không hợp lệ", _vm.FixedHoursError);
        Assert.False(_vm.SubmitCommand.CanExecute(null));
    }

    [Fact]
    public async Task LeaveOnly_CanSubmitWithNoteAndNoSheetPreview()
    {
        _vm.Initialize(_dec03);
        _submitter.SubmitAsync(Arg.Any<DailyReportData>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitResult(SubmitOutcome.Success, TargetStatus.Written, TargetStatus.Skipped, [], ""));

        _vm.IsLeaveHours = true;

        Assert.Equal(LeaveKind.Hours, _vm.Leave);
        Assert.StartsWith("(Không ghi Google Sheet", _vm.PreviewSheetText, StringComparison.Ordinal);
        Assert.Equal("Note: 休み (ngày 03)", _vm.PreviewExcelSummary);
        Assert.True(_vm.SubmitCommand.CanExecute(null));

        await _vm.SubmitCommand.ExecuteAsync(null);

        await _submitter.Received(1).SubmitAsync(
            Arg.Is<DailyReportData>(d => d.Entries.Count == 0 && d.LeaveNote == "休み"), Arg.Any<CancellationToken>());
        _recent.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Fact]
    public void LeaveHours_InvalidThenOtherLeave_ClearsHours()
    {
        _vm.Initialize(_dec03);
        _vm.IsLeaveHours = true;
        _vm.LeaveHoursText = "abc";
        Assert.NotNull(_vm.LeaveHoursError);

        _vm.IsLeaveAm = true;

        Assert.Equal("", _vm.LeaveHoursText);
        Assert.Null(_vm.LeaveHoursError);
        Assert.Equal("Note: AM休 (ngày 03)", _vm.PreviewExcelSummary);
    }

    [Theory]
    [InlineData(TargetStatus.Written, true)]
    [InlineData(TargetStatus.Failed, false)]
    public async Task Submit_ExcelWritten_RemembersTicketsWithoutFixedRow(TargetStatus excel, bool remembered)
    {
        _settings.Load().Returns(new DailyReportSettings { FixedTaskLabel = "Fixed" });
        _vm.Initialize(_dec03);
        _vm.FixedHoursText = "1";
        SetRow(0, "#1", "2");
        _vm.Rows[0].IsResearch = true;
        _submitter.SubmitAsync(Arg.Any<DailyReportData>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitResult(SubmitOutcome.PartiallyWritten, excel, TargetStatus.Failed, [], ""));

        await _vm.SubmitCommand.ExecuteAsync(null);

        if (remembered)
        {
            _recent.Received(1).Save(Arg.Is<IReadOnlyList<RecentTicket>>(t => t.SequenceEqual(new[] { new RecentTicket("#1", WorkAction.Research) })));
        }
        else
        {
            _recent.DidNotReceiveWithAnyArgs().Save(default!);
        }
    }

    [Fact]
    public void Cancel_DraftKeepsFixedHoursAndLeave()
    {
        _settings.Load().Returns(new DailyReportSettings { FixedTaskLabel = "Fixed" });
        _vm.Initialize(_dec03);
        _vm.FixedHoursText = "2";
        _vm.IsLeaveAm = true;

        _vm.CancelCommand.Execute(null);

        var draft = _drafts.Find(_dec03)!;
        Assert.Equal(("2", LeaveKind.Am), (draft.FixedHoursText, draft.Leave));
    }

    private string PreviewWorkLines() =>
        string.Join('\n', _vm.PreviewSheetText.Split('\n').Where(l => l.StartsWith("　　　　", StringComparison.Ordinal)).Select(l => l.Trim('　')));

    private void SetRow(int index, string ticket, string hours)
    {
        _vm.Rows[index].Ticket = ticket;
        _vm.Rows[index].HoursText = hours;
    }
}
