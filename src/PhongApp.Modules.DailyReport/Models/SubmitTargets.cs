namespace PhongApp.Modules.DailyReport.Models;

[Flags]
public enum SubmitTargets
{
    None = 0,
    Excel = 1,
    Sheet = 2,
    Both = Excel | Sheet,
}
