using System.Numerics;
using RamanujanPiCSharp;

namespace RamanujanPiCSharp.Tests;

public class SqrtTests
{
    [Fact]
    public void SqrtTwoMatchesIndependentValue()
    {
        BigFloat root = PiCalculator.Sqrt(new BigFloat(2), 50);

        Assert.Equal(BigInteger.Parse(Golden.Sqrt2At50), root.ScaledValue);
        Assert.Equal(50, root.Scale);
    }

    [Fact]
    public void Sqrt10005MatchesIndependentValues()
    {
        Assert.Equal(BigInteger.Parse(Golden.Sqrt10005At50),
            PiCalculator.Sqrt(new BigFloat(10005), 50).ScaledValue);

        Assert.Equal(
            BigInteger.Parse("10002499687578100594479218787635777800159502436869631465713551156965096785386430429231118794849997329775519388936"),
            PiCalculator.Sqrt(new BigFloat(10005), 110).ScaledValue);
    }

    [Fact]
    public void SqrtOfFractionMatchesIndependentValue()
    {
        Assert.Equal(BigInteger.Parse("44721359549995793928183473374625524708812367192230"),
            PiCalculator.Sqrt(new BigFloat(2, 1), 50).ScaledValue);
    }

    [Fact]
    public void TinyAndHugeInputsAreExact()
    {
        // sqrt(1e-30) = 1e-15
        Assert.Equal(BigInteger.Pow(10, 25), PiCalculator.Sqrt(new BigFloat(BigInteger.One, 30), 40).ScaledValue);

        // sqrt(1e-21) @ 30 decimals: the old double seed truncated to zero and threw.
        Assert.Equal(BigInteger.Parse("31622776601683793319"),
            PiCalculator.Sqrt(new BigFloat(BigInteger.One, 21), 30).ScaledValue);

        // sqrt(1e40) = 1e20
        Assert.Equal(BigInteger.Pow(10, 70),
            PiCalculator.Sqrt(new BigFloat(BigInteger.Pow(10, 40)), 50).ScaledValue);

        // sqrt(1e100) = 1e50
        Assert.Equal(BigInteger.Pow(10, 100),
            PiCalculator.Sqrt(new BigFloat(BigInteger.Pow(10, 100)), 50).ScaledValue);
    }

    [Fact]
    public void NegativeInputIsRejected()
    {
        Assert.Throws<ArgumentException>(() => PiCalculator.Sqrt(new BigFloat(-2), 10));
    }

    [Fact]
    public void InputBelowRepresentablePrecisionIsZero()
    {
        Assert.True(PiCalculator.Sqrt(new BigFloat(BigInteger.One, 30), 10).IsZero);
    }

    /// <summary>An input may carry more decimals than the result needs: the root of 4.00 is 2, not 0.</summary>
    [Theory]
    [InlineData("400", 2, 0, "2")]
    [InlineData("200000000000000000000", 20, 9, "1414213562")]
    [InlineData("99", 2, 0, "0")]
    [InlineData("1", 3, 1, "0")]
    [InlineData("1", 2, 0, "0")]
    [InlineData("1000", 5, 1, "1")]
    public void InputsWithManyDecimalsKeepTheirRoot(string scaled, int scale, int precision, string expected)
    {
        Assert.Equal(BigInteger.Parse(expected),
            PiCalculator.Sqrt(new BigFloat(BigInteger.Parse(scaled), scale), precision).ScaledValue);
    }

    [Fact]
    public void RandomRootsAreTheFloor()
    {
        var random = new Random(1);
        for (int i = 0; i < 5000; i++)
        {
            var bytes = new byte[random.Next(1, 30)];
            random.NextBytes(bytes);
            var value = new BigInteger(bytes, isUnsigned: true);
            int scale = random.Next(0, 50), precision = random.Next(0, 30);
            BigInteger root = PiCalculator.Sqrt(new BigFloat(value, scale), precision).ScaledValue;

            // root² ≤ value · 10^(2·precision - scale) < (root + 1)²
            BigInteger left = value * BigInteger.Pow(10, 2 * precision), unit = BigInteger.Pow(10, scale);
            Assert.True(root * root * unit <= left && left < (root + 1) * (root + 1) * unit, $"{value} {scale} {precision}");
        }
    }
}
