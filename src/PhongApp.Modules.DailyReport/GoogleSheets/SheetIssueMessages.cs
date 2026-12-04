using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Vietnamese Google Sheet issues (PRD §5.3 error table).</summary>
internal static class SheetIssueMessages
{
    // 🔵 Intent: §5.3 — the four "Google unavailable" codes drive the "Chỉ ghi Excel" button, so each API error
    //    kind maps to exactly one code. 🟡 NotSignedIn and Unknown texts are not in the table.
    public static PrecheckIssue FromApiError(SheetsApiErrorKind kind) => kind switch
    {
        SheetsApiErrorKind.NotSignedIn => Issue(PrecheckIssueCode.GoogleNotSignedIn, "Chưa đăng nhập Google. Hãy đăng nhập trong Cài đặt."),
        SheetsApiErrorKind.AuthExpired => Issue(PrecheckIssueCode.GoogleAuthExpired, "Phiên đăng nhập Google đã hết hạn. Hãy đăng nhập lại."),
        SheetsApiErrorKind.Forbidden => Issue(PrecheckIssueCode.GoogleForbidden, "Tài khoản không có quyền ghi vào Sheet này (hoặc công ty chặn app)."),
        SheetsApiErrorKind.NotFound => Issue(PrecheckIssueCode.SpreadsheetNotFound, "Không tìm thấy spreadsheet. Kiểm tra lại link."),
        SheetsApiErrorKind.Network => Issue(PrecheckIssueCode.GoogleNetworkError, "Không kết nối được Google. Kiểm tra mạng rồi Thử lại."),
        _ => Issue(PrecheckIssueCode.SheetUnexpectedError, "Lỗi không mong đợi khi làm việc với Google Sheet. Xem log để biết chi tiết."),
    };

    public static PrecheckIssue NotConfigured(string detail) => Issue(PrecheckIssueCode.SheetNotConfigured, detail);

    public static PrecheckIssue InvalidUrl() =>
        Issue(PrecheckIssueCode.InvalidSpreadsheetUrl, "Link Google Sheet không hợp lệ. Hãy dán link dạng https://docs.google.com/spreadsheets/d/…");

    public static PrecheckIssue TabNotFound(string tab) => Issue(PrecheckIssueCode.TabNotFound, $"Không có tab '{tab}' trong Sheet.");

    public static PrecheckIssue DateColumnNotFound(string dateText, string tab, int headerRow) =>
        Issue(PrecheckIssueCode.DateColumnNotFound, $"Không tìm thấy cột ngày '{dateText}' ở dòng {headerRow} của tab '{tab}'.");

    public static PrecheckIssue DuplicateDateColumn(string dateText, string tab) =>
        Issue(PrecheckIssueCode.DuplicateDateColumn, $"Có nhiều cột ngày '{dateText}' trong tab '{tab}'; không biết ghi vào cột nào.");

    public static PrecheckIssue NameRowNotFound(string name, string column, string tab) =>
        Issue(PrecheckIssueCode.NameRowNotFound, $"Không tìm thấy dòng tên '{name}' ở cột {column} của tab '{tab}'.");

    public static PrecheckIssue DuplicateNameRow(string name, string tab) =>
        Issue(PrecheckIssueCode.DuplicateNameRow, $"Có nhiều dòng tên '{name}' trong tab '{tab}'; không biết ghi vào dòng nào.");

    public static PrecheckIssue CellNotEmpty(string rangeA1) =>
        new(IssueTarget.Sheet, PrecheckIssueCode.SheetCellNotEmpty, $"Ô {rangeA1} đã có nội dung, không ghi.", rangeA1);

    private static PrecheckIssue Issue(PrecheckIssueCode code, string message) => new(IssueTarget.Sheet, code, message);
}
