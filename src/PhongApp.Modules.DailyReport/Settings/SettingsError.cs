namespace PhongApp.Modules.DailyReport.Settings;

/// <summary>A settings validation error; <see cref="Field"/> is the property name, <see cref="Message"/> is Vietnamese.</summary>
public sealed record SettingsError(string Field, string Message);
