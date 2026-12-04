using System.ComponentModel;
using System.Windows;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Views;

public partial class ReportPopupWindow : Window
{
    private readonly ReportPopupViewModel _viewModel;
    private bool _closeRequestedByViewModel;

    public ReportPopupWindow(ReportPopupViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseRequested += OnCloseRequested;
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
        base.OnClosed(e);
    }

    private void OnCloseRequested(object? sender, EventArgs e)
    {
        _closeRequestedByViewModel = true;
        Close();
    }
}
