namespace PhongApp.Editions;

/// <summary>Edition chosen at build time (-p:Edition=Personal|Basic).</summary>
public static class EditionInfo
{
    // 🔵 Intent: Compile-time constant from Directory.Build.props (PERSONAL / BASIC); one edition per machine.
#if PERSONAL
    public static string Name { get; } = "Personal";
#else
    public static string Name { get; } = "Basic";
#endif

    public static string DisplayName { get; } = $"PhongApp {Name}";
}
