using System.Windows;

namespace PhongApp.Modules.DailyReport.Views;

/// <summary>
/// View-only helper that mirrors a nullable ViewModel property as a modal dialog owned by <paramref name="owner"/>:
/// a value shows the dialog (a new value just swaps its DataContext), null closes it.
/// </summary>
internal sealed class OwnedDialogPresenter(Window owner, Func<Window> createDialog, Action closedByUser)
{
    private Window? _dialog;

    // 🟡 Intent: ShowDialog is posted so the command that set the property can finish before the nested loop starts.
    public void Present(object? dataContext)
    {
        if (dataContext is null)
        {
            Close();
            return;
        }

        if (_dialog is not null)
        {
            _dialog.DataContext = dataContext;
            return;
        }

        var dialog = createDialog();
        dialog.Owner = owner;
        dialog.DataContext = dataContext;
        dialog.Closed += OnClosed;
        _dialog = dialog;
        owner.Dispatcher.BeginInvoke(() =>
        {
            if (ReferenceEquals(_dialog, dialog))
            {
                dialog.ShowDialog();
            }
        });
    }

    private void Close()
    {
        var dialog = _dialog;
        _dialog = null;
        if (dialog is null)
        {
            return;
        }

        dialog.Closed -= OnClosed;
        if (dialog.IsVisible)
        {
            dialog.Close();
        }
    }

    // 🟡 Intent: Closing with the title-bar X counts as the dialog's own close / "Để sau" action.
    private void OnClosed(object? sender, EventArgs e)
    {
        _dialog = null;
        closedByUser();
    }
}
