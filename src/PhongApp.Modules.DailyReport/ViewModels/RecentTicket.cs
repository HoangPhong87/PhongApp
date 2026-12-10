using System.Text.Json.Serialization;
using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>A ticket of the last report, offered again (without hours) when the next popup opens.</summary>
public sealed record RecentTicket(
    string Ticket,
    [property: JsonConverter(typeof(JsonStringEnumConverter<WorkAction>))] WorkAction Action);
