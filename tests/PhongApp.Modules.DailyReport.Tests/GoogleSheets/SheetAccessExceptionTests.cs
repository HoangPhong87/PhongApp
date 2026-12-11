using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class SheetAccessExceptionTests
{
    [Fact]
    public void Ctor_KindDetailInner_KeepsAll()
    {
        var inner = new InvalidOperationException("x");

        var ex = new SheetAccessException(SheetErrorKind.Forbidden, "403 from API", inner);

        Assert.Equal((SheetErrorKind.Forbidden, "403 from API"), (ex.Kind, ex.Message));
        Assert.Same(inner, ex.InnerException);
    }

    [Fact]
    public void Ctor_NoDetail_MessageIsKind() =>
        Assert.Equal("NotFound", new SheetAccessException(SheetErrorKind.NotFound, null).Message);

    [Fact]
    public void StandardCtors_KindUnknown()
    {
        var inner = new InvalidOperationException("x");

        Assert.Equal(SheetErrorKind.Unknown, new SheetAccessException().Kind);
        Assert.Equal("m", new SheetAccessException("m").Message);
        var withInner = new SheetAccessException("m", inner);
        Assert.Equal((SheetErrorKind.Unknown, "m"), (withInner.Kind, withInner.Message));
        Assert.Same(inner, withInner.InnerException);
    }
}
