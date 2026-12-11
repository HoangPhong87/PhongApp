namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Files left in the roaming folder by versions before 1.1.0, which signed in to Google.</summary>
public interface ILeftoverGoogleFiles
{
    /// <summary>Deletes the leftover files that exist; returns how many were deleted. Never throws for I/O problems.</summary>
    int Delete();
}
