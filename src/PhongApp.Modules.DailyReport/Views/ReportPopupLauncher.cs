using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using PhongApp.Core.Time;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Views;

/// <summary>WPF <see cref="IReportPopupLauncher"/>: one <see cref="ReportPopupWindow"/>, created on the UI thread.</summary>
public sealed class ReportPopupLauncher(IServiceProvider services, IClock clock) : IReportPopupLauncher
{
    private ReportPopupWindow? _window;

    // 🔵 Intent: Callers include the scheduler (thread-pool), so the work is marshalled to the UI dispatcher.
    public void ShowForToday()
    {
        var app = Application.Current;
        app?.Dispatcher.BeginInvoke(ShowOnUiThread);
    }

    // 🔵 Intent: Single instance: activate the open popup; otherwise a fresh ViewModel initialised for today.
    private void ShowOnUiThread()
    {
        if (_window is not null)
        {
            if (_window.WindowState == WindowState.Minimized)
            {
                _window.WindowState = WindowState.Normal;
            }

            _window.Activate();
            return;
        }

        var viewModel = services.GetRequiredService<ReportPopupViewModel>();
        viewModel.Initialize(DateOnly.FromDateTime(clock.Now));
        var window = new ReportPopupWindow(viewModel);
        window.Closed += (_, _) => _window = null;
        _window = window;
        window.Show();
    }
}
