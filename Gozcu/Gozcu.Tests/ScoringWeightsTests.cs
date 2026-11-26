using Gozcu.Detection;
using Xunit;

namespace Gozcu.Tests;

public class ScoringWeightsTests
{
    [Fact]
    public void Kart_Agirliklari_Dogru()
    {
        Assert.Equal(2, ScoringWeights.RunsFromUserFolder);
        Assert.Equal(5, ScoringWeights.NameSpoofing); // TODO GOZ-30: kart 4 diyor, netleşince güncellenecek
        Assert.Equal(2, ScoringWeights.UnsignedAutoStart);
        Assert.Equal(4, ScoringWeights.HiddenMicOrCamera);
        Assert.Equal(-3, ScoringWeights.TrustedPublisherValidSig);
    }
}