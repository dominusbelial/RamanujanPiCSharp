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
}
