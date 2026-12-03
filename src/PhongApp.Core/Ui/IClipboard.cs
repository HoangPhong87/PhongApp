namespace PhongApp.Core.Ui;

/// <summary>Clipboard access for ViewModels (implemented in the host).</summary>
public interface IClipboard
{
    void SetText(string text);
}
