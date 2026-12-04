using System.ComponentModel;
using System.Windows;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Views;

public partial class ReportPopupWindow : Window
{
    private readonly ReportPopupViewModel _viewModel;
    private readonly OwnedDialogPresenter _resultDialog;
    private readonly OwnedDialogPresenter _signInDialog;
    private bool _closeRequestedByViewModel;

    public ReportPopupWindow(ReportPopupViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        _resultDialog = new OwnedDialogPresenter(
            this, () => new SubmitResultDialog(), () => _viewModel.Result?.CloseCommand.Execute(null));
        _signInDialog = new OwnedDialogPresenter(
            this, () => new GoogleSignInDialog(), () => _viewModel.SignIn?.LaterCommand.Execute(null));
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

    // 🟡 Intent: View-only mirror of the ViewModel's dialog properties (result dialog, Google sign-in prompt).
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ReportPopupViewModel.Result):
                _resultDialog.Present(_viewModel.Result);
                break;
            case nameof(ReportPopupViewModel.SignIn):
                _signInDialog.Present(_viewModel.SignIn);
                break;
        }
    }
}
