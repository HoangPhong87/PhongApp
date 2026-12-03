using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;
using PhongApp.Core.Ui;

namespace PhongApp.Services;

/// <summary>Win32 common dialogs behind <see cref="IFileDialogService"/>.</summary>
public sealed class WpfFileDialogService : IFileDialogService
{
    // 🟡 Intent: OpenFolderDialog (.NET 8+); a missing initial folder falls back to the dialog default.
    public string? PickFolder(string? initialDirectory)
    {
        var dialog = new OpenFolderDialog { Title = "Chọn thư mục" };
        if (Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return Show(dialog) ? dialog.FolderName : null;
    }

    // 🟡 Intent: Opens in the folder of the current value and pre-selects its file name; null = cancelled.
    public string? PickFile(string filter, string? initialPath)
    {
        var dialog = new OpenFileDialog { Filter = filter, CheckFileExists = true, Title = "Chọn file" };
        if (!string.IsNullOrWhiteSpace(initialPath))
        {
            var directory = Path.GetDirectoryName(initialPath);
            if (Directory.Exists(directory))
            {
                dialog.InitialDirectory = directory;
            }

            dialog.FileName = Path.GetFileName(initialPath);
        }

        return Show(dialog) ? dialog.FileName : null;
    }

    private static bool Show(CommonDialog dialog)
    {
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        return (owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner)) == true;
    }
}
