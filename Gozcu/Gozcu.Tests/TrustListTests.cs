using Gozcu.Detection;
using Xunit;

namespace Gozcu.Tests;

public class TrustListTests
{
[Theory]
[InlineData("Microsoft Corporation", true)]
[InlineData("microsoft windows", true)]
[InlineData("Unknown Publisher", false)]
[InlineData(null, false)]
public void IsKnownPublisher_ReturnsExpectedResult(string? publisher, bool expected)
{
    bool actual = KnownTrustedPublishers.IsKnownPublisher(publisher);
    Assert.Equal(expected, actual);
}
}
