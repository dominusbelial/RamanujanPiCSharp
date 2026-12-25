using System.Numerics;
using RamanujanPiCSharp;

namespace RamanujanPiCSharp.Tests;

public class BigFloatTests
{
    [Fact]
    public void DivideTruncatesTowardZero()
    {
        Assert.Equal("0.6666666666", BigFloat.Divide(new BigFloat(2), new BigFloat(3), 10).ToString(10));
        Assert.Equal("-0.6666666666", BigFloat.Divide(new BigFloat(-2), new BigFloat(3), 10).ToString(10));
        Assert.Equal("-0.3333333333", BigFloat.Divide(new BigFloat(-1), new BigFloat(3), 10).ToString(10));
        Assert.Equal("-0.3333333333", BigFloat.Divide(new BigFloat(1), new BigFloat(-3), 10).ToString(10));

        // Dividend carries more decimals than requested: low digits are dropped, then divided.
        Assert.Equal("0.0012345678",
            BigFloat.Divide(new BigFloat(BigInteger.Parse("123456789012345678"), 20), new BigFloat(1), 10).ToString(10));
    }

    [Fact]
    public void DivideRoundsHalfAwayFromZero()
    {
        Assert.Equal("0.6666666667", BigFloat.DivideRounded(new BigFloat(2), new BigFloat(3), 10).ToString(10));
        Assert.Equal("-0.6666666667", BigFloat.DivideRounded(new BigFloat(-2), new BigFloat(3), 10).ToString(10));

        // 0.125 exactly: round up in magnitude for both signs.
        Assert.Equal("0.13", BigFloat.DivideRounded(new BigFloat(1), new BigFloat(8), 2).ToString(2));
        Assert.Equal("-0.13", BigFloat.DivideRounded(new BigFloat(-1), new BigFloat(8), 2).ToString(2));

        // 0.05 exactly: half away from zero, not banker's rounding.
        Assert.Equal("0.1", BigFloat.DivideRounded(new BigFloat(1), new BigFloat(20), 1).ToString(1));
        Assert.Equal("-0.1", BigFloat.DivideRounded(new BigFloat(-1), new BigFloat(20), 1).ToString(1));
    }

    [Fact]
    public void ToStringOverloadsAgree()
    {
        Assert.Equal("1.00", new BigFloat(100, 2).ToString());
        Assert.Equal("1.00", new BigFloat(100, 2).ToString(2));
        Assert.Equal("1", new BigFloat(100, 2).ToString(0));
        Assert.Equal("1.0000", new BigFloat(100, 2).ToString(4));
        Assert.Equal("0.001", new BigFloat(1, 3).ToString());
        Assert.Equal("0.00000", new BigFloat(0).ToString(5));
        Assert.Equal("0", new BigFloat(0).ToString(0));
        Assert.Equal("0", new BigFloat(-5, 1).ToString(0));
        Assert.Equal("-0.5", new BigFloat(-5, 1).ToString(1));
    }

    [Fact]
    public void NegativePrecisionIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BigFloat(1, 2).ToString(-1));
    }

    [Fact]
    public void Pow10IsExactAndBounded()
    {
        Assert.Equal(BigInteger.One, BigFloat.Pow10(0));
        Assert.Equal(BigInteger.Parse("1000000000000"), BigFloat.Pow10(12));
        Assert.Equal(BigInteger.Pow(10, 5000), BigFloat.Pow10(5000));
        Assert.Throws<ArgumentOutOfRangeException>(() => BigFloat.Pow10(-1));
    }

    /// <summary>Long numbers go through the halving; every length around its borders must read as BigInteger writes it.</summary>
    [Fact]
    public void LongNumbersReadLikeBigInteger()
    {
        var random = new Random(2);
        foreach (int length in new[] { 1, 1023, 1024, 1025, 1026, 2047, 2048, 2049, 3072, 4095, 4096, 4097, 5000, 9999 })
        {
            var bounds = new[] { BigInteger.Pow(10, length) - 1, BigInteger.Pow(10, length - 1) };
            var bytes = new byte[(int)(length / 2.41)];
            random.NextBytes(bytes);
            foreach (var value in bounds.Append(new BigInteger(bytes, isUnsigned: true)))
            {
                string expected = value.ToString();
                Assert.Equal(expected, new BigFloat(value).ToString());
                Assert.Equal((-value).ToString(), new BigFloat(-value).ToString());
                Assert.Equal("0." + expected.PadLeft(length + 5, '0'), new BigFloat(value, length + 5).ToString());
            }
        }
    }
}
