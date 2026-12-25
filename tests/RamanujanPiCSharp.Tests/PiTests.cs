using RamanujanPiCSharp;

namespace RamanujanPiCSharp.Tests;

public class PiTests
{
    [Theory]
    [InlineData(50, Golden.Pi50)]
    [InlineData(1000, Golden.Pi1000)]
    [InlineData(10000, Golden.Pi10000)]
    public void OutputMatchesGoldenDigits(int precision, string expected)
    {
        BigFloat pi = PiCalculator.CalculatePi(PiCalculator.TermsNeeded(precision), precision);
        Assert.Equal(expected, pi.ToString(precision));
    }

    [Fact]
    public void OneDecimalIsCorrectlyRounded()
    {
        Assert.Equal("3.1", PiCalculator.CalculatePi(1, 1).ToString(1));
    }

    [Fact]
    public void LastDigitIsRoundedHalfAwayFromZero()
    {
        string at50 = PiCalculator.CalculatePi(1, 50).ToString(50);
        string at51 = PiCalculator.CalculatePi(1, 51).ToString(51);

        // π's 51st decimal is 5, so truncation keeps ...37510 while rounding gives ...37511.
        Assert.Equal("3.14159265358979323846264338327950288419716939937510", at51[..52]);
        Assert.Equal("3.14159265358979323846264338327950288419716939937511", at50);
        Assert.Equal("3.141592653589793238462643383279502884197169399375106", at51);
    }

    [Fact]
    public void TooFewTermsAreRaised()
    {
        TermPlan plan = PiCalculator.PlanTerms(5, 100);

        Assert.Equal(5, plan.Requested);
        Assert.Equal(11, plan.Needed);
        Assert.Equal(11, plan.Used);
        Assert.True(plan.Raised);
        Assert.False(plan.Trimmed);

        // The five terms requested would only give ~70 correct digits; the run is still exact.
        Assert.Equal(Golden.Pi100, PiCalculator.CalculatePi(5, 100).ToString(100));
    }

    [Fact]
    public void ExcessTermsAreTrimmedWithoutChangingOutput()
    {
        TermPlan plan = PiCalculator.PlanTerms(5000, 50);

        Assert.Equal(7, plan.Used);
        Assert.True(plan.Trimmed);
        Assert.False(plan.Raised);
        Assert.Equal(Golden.Pi50, PiCalculator.CalculatePi(5000, 50).ToString(50));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(1000)]
    [InlineData(10000)]
    public void TermsNeededFollowsDigitsPerTerm(int precision)
    {
        int needed = PiCalculator.TermsNeeded(precision);

        Assert.Equal((int)Math.Ceiling(precision / PiCalculator.DigitsPerTerm) + 3, needed);
        Assert.True(needed * PiCalculator.DigitsPerTerm >= precision);
    }

    [Fact]
    public void InvalidTermsAndPrecisionAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PiCalculator.PlanTerms(0, 50));
        Assert.Throws<ArgumentOutOfRangeException>(() => PiCalculator.TermsNeeded(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PiCalculator.TermsNeeded(PiCalculator.MaxDigits + 1));
    }

    /// <summary>Long enough for the parallel splitting (from about 14,480 decimals). The hash comes from Machin's
    /// formula in Python integers, rounded half up.</summary>
    [Fact]
    public void ParallelSplittingMatchesIndependentDigits()
    {
        string pi = PiCalculator.CalculatePi(1, 20000).ToString(20000);
        Assert.Equal("977f8d4251b4f633100b4d2dbc214b874c45353b0e3debe41046753777fd6efc",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(pi))));
    }
}
