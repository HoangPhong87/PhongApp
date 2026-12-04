using System.Windows;

namespace PhongApp.Modules.DailyReport.Views;

/// <summary>Google sign-in prompt; its DataContext is a <c>GoogleSignInViewModel</c> set by the popup window.</summary>
public partial class GoogleSignInDialog : Window
{
    public GoogleSignInDialog() => InitializeComponent();
}
