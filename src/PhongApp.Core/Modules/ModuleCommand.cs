namespace PhongApp.Core.Modules;

/// <summary>A tray menu item contributed by a module (e.g. "Nhập báo cáo ngay").</summary>
public sealed record ModuleCommand(string Title, Action Execute);
