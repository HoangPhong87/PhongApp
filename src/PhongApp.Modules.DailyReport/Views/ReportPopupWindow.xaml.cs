using System.ComponentModel;
using System.Windows;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Views;

public partial class ReportPopupWindow : Window
{
    private readonly ReportPopupViewModel _viewModel;
    private bool _closeRequestedByViewModel;
    private SubmitResultDialog? _resultDialog;

    public ReportPopupWindow(ReportPopupViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseRequested += OnCloseRequested;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    // 🟡 Intent: Closing with X keeps the typed rows like "Để sau"; the ViewModel already saved them when it asked to close.
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_closeRequestedByViewModel)
        {
            _viewModel.SaveDraft();
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.CloseRequested -= OnCloseRequested;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        base.OnClosed(e);
    }

    private void OnCloseRequested(object? sender, EventArgs e)
    {
        _closeRequestedByViewModel = true;
        Close();
    }

    // 🟡 Intent: View-only mirror of ReportPopupViewModel.Result: non-null shows the modal result dialog (a new
    //    result just swaps its DataContext), null closes it. ShowDialog is posted so the submit command can finish.
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ReportPopupViewModel.Result))
        {
            return;
        }

        var result = _viewModel.Result;
        if (result is null)
        {
            CloseResultDialog();
            return;
        }

        if (_resultDialog is not null)
        {
            _resultDialog.DataContext = result;
            return;
        }

        var dialog = new SubmitResultDialog { Owner = this, DataContext = result };
        dialog.Closed += OnResultDialogClosed;
        _resultDialog = dialog;
        Dispatcher.BeginInvoke(() =>
        {
            if (ReferenceEquals(_resultDialog, dialog))
            {
                dialog.ShowDialog();
            }
        });
    }

    private void CloseResultDialog()
    {
        var dialog = _resultDialog;
        _resultDialog = null;
        if (dialog is null)
        {
            return;
        }

        dialog.Closed -= OnResultDialogClosed;
        if (dialog.IsVisible)
        {
            dialog.Close();
        }
    }

    // 🟡 Intent: The dialog closed by its title-bar X counts as "Đóng", so the ViewModel drops the result too.
    private void OnResultDialogClosed(object? sender, EventArgs e)
    {
        _resultDialog = null;
        _viewModel.Result?.CloseCommand.Execute(null);
    }
}
