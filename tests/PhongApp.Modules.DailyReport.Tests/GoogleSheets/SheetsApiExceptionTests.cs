using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class SheetsApiExceptionTests
{
    [Fact]
    public void Ctor_KindDetailInner_KeepsAll()
    {
        var inner = new InvalidOperationException("x");

        var ex = new SheetsApiException(SheetsApiErrorKind.Forbidden, "403 from API", inner);

        Assert.Equal((SheetsApiErrorKind.Forbidden, "403 from API"), (ex.Kind, ex.Message));
        Assert.Same(inner, ex.InnerException);
    }

    [Fact]
    public void Ctor_NoDetail_MessageIsKind() =>
        Assert.Equal("NotFound", new SheetsApiException(SheetsApiErrorKind.NotFound, null).Message);

    [Fact]
    public void StandardCtors_KindUnknown()
    {
        var inner = new InvalidOperationException("x");

        Assert.Equal(SheetsApiErrorKind.Unknown, new SheetsApiException().Kind);
        Assert.Equal("m", new SheetsApiException("m").Message);
        var withInner = new SheetsApiException("m", inner);
        Assert.Equal((SheetsApiErrorKind.Unknown, "m"), (withInner.Kind, withInner.Message));
        Assert.Same(inner, withInner.InnerException);
    }
}
