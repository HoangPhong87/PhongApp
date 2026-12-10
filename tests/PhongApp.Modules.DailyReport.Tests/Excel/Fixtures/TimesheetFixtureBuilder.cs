using ClosedXML.Excel;

namespace PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

/// <summary>
/// Builds an anonymized monthly timesheet with the layout of the real template (research.md, decision Q3):
/// year/month in A3/B3, dates in row 7, task rows 9–17, total row 18 ("Tổng thời gian"), Note row 19, days in C..AG.
/// </summary>
public sealed class TimesheetFixtureBuilder
{
    public const string DefaultWorksheetName = "Báo cáo công việc";
    public const string TotalLabel = "Tổng thời gian";
    public const int TotalRow = 18;
    public const int NoteRow = 19;
    public const string FirstDayColumn = "C";
    public const string LastDayColumn = "AG";

    private readonly Dictionary<string, decimal> _hours = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _texts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, string> _tickets = new()
    {
        [10] = "#289126",
        [11] = "#282511",
        [12] = "Security",
        [13] = "セキュリティ脆弱性の調査・確認します。",
        [14] = "282511のフィードバック",
    };

    private string _worksheetName = DefaultWorksheetName;
    private string _totalLabelColumn = "B";
    private bool _withTotalRow = true;
    private bool _withNoteRow = true;
    private int _year = 2026;
    private int _month = 11;

    public TimesheetFixtureBuilder WithHours(string cellAddress, decimal hours)
    {
        _hours[cellAddress] = hours;
        return this;
    }

    public TimesheetFixtureBuilder WithText(string cellAddress, string text)
    {
        _texts[cellAddress] = text;
        return this;
    }

    public TimesheetFixtureBuilder WithoutNoteRow()
    {
        _withNoteRow = false;
        return this;
    }

    public TimesheetFixtureBuilder WithTicket(int row, string text)
    {
        _tickets[row] = text;
        return this;
    }

    public TimesheetFixtureBuilder WithTotalLabelInColumn(string column)
    {
        _totalLabelColumn = column;
        return this;
    }

    public TimesheetFixtureBuilder WithoutTotalRow()
    {
        _withTotalRow = false;
        return this;
    }

    public TimesheetFixtureBuilder WithWorksheetName(string name)
    {
        _worksheetName = name;
        return this;
    }

    public TimesheetFixtureBuilder WithMonth(int year, int month)
    {
        _year = year;
        _month = month;
        return this;
    }

    public XLWorkbook Build()
    {
        var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet(_worksheetName);

        ws.Cell("A3").Value = _year;
        ws.Cell("B3").Value = _month;
        ws.Cell("AA3").FormulaA1 = $"SUM({FirstDayColumn}{TotalRow}:{LastDayColumn}{TotalRow})";

        ws.Cell("C7").FormulaA1 = "DATE(A3,B3,1)";
        for (var col = 4; col <= 33; col++)
        {
            ws.Cell(7, col).FormulaA1 = $"{XLHelper.GetColumnLetterFromNumber(col - 1)}7+1";
        }

        ws.Cell("A8").Value = "Dự án";
        ws.Cell("B8").Value = "Task";
        for (var row = 9; row <= 17; row++)
        {
            ws.Cell(row, 1).Value = "ProjectX";
        }

        foreach (var (row, text) in _tickets)
        {
            ws.Cell(row, 2).Value = text;
        }

        var grid = ws.Range($"{FirstDayColumn}9:{LastDayColumn}17");
        grid.Style.NumberFormat.Format = "h:mm";
        grid.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        grid.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        grid.CreateDataValidation().Decimal.Between(0, 1);

        if (_withTotalRow)
        {
            ws.Cell($"{_totalLabelColumn}{TotalRow}").Value = TotalLabel;
            for (var col = 3; col <= 33; col++)
            {
                var letter = XLHelper.GetColumnLetterFromNumber(col);
                ws.Cell(TotalRow, col).FormulaA1 = $"SUM({letter}10:{letter}17)";
            }
        }

        if (_withNoteRow)
        {
            ws.Cell(NoteRow, 2).Value = "Note";
        }

        foreach (var (address, hours) in _hours)
        {
            ws.Cell(address).Value = (double)hours / 24.0;
        }

        foreach (var (address, text) in _texts)
        {
            ws.Cell(address).Value = text;
        }

        return workbook;
    }

    public string SaveTo(string path)
    {
        using var workbook = Build();
        workbook.SaveAs(path);
        return path;
    }
}
