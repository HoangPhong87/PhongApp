using System.Globalization;
using System.IO;
using PhongApp.Core.Settings;
using Serilog;
using Serilog.Events;

namespace PhongApp.Hosting;

/// <summary>Serilog configuration: daily rolling file in %LocalAppData%\PhongApp\logs.</summary>
public static class LoggingSetup
{
    // 🔵 Intent: File sink "phongapp-.log", rolling daily, keep 14 files. Created before the host so startup
    //    failures are logged too. Never log tokens, secrets or report text at Information level.
    public static Serilog.ILogger CreateLogger(IAppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(paths.LogsDir, "phongapp-.log"),
                formatProvider: CultureInfo.InvariantCulture,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();
    }
}
