namespace PhongApp.Core.Ui;

/// <summary>Folder and file pickers for ViewModels (implemented in the host).</summary>
public interface IFileDialogService
{
    /// <summary>Returns the chosen folder, or null when cancelled.</summary>
    string? PickFolder(string? initialDirectory);

    /// <summary>Returns the chosen file, or null when cancelled. <paramref name="filter"/> uses the WPF filter syntax.</summary>
    string? PickFile(string filter, string? initialPath);
}
