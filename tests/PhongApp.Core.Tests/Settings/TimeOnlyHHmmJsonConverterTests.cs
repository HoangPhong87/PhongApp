using System.Text.Json;
using PhongApp.Core.Settings;

namespace PhongApp.Core.Tests.Settings;

public class TimeOnlyHHmmJsonConverterTests
{
    [Fact]
    public void Serialize_WritesHHmm()
    {
        Assert.Equal("\"17:30\"", JsonSerializer.Serialize(new TimeOnly(17, 30), AppJson.Options));
    }

    [Fact]
    public void Deserialize_ValidValue_ParsesLeadingZeros()
    {
        Assert.Equal(new TimeOnly(8, 5), JsonSerializer.Deserialize<TimeOnly>("\"08:05\"", AppJson.Options));
    }

    [Theory]
    [InlineData("\"25:00\"")]
    [InlineData("\"8:5\"")]
    [InlineData("\"17:30:00\"")]
    [InlineData("1730")]
    public void Deserialize_InvalidValue_ThrowsJsonException(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<TimeOnly>(json, AppJson.Options));
    }
}
