namespace PhongApp.Core.Ui;

/// <summary>Shows short messages to the user (implemented in the host).</summary>
public interface IUserNotifier
{
    void ShowInfo(string title, string message);

    void ShowError(string title, string message);
}
