using System.Numerics;
using System.Text;

namespace RamanujanPiCSharp;

/// <summary>
/// A fixed-point decimal number of arbitrary precision: value = ScaledValue * 10^(-Scale).
/// Arithmetic is exact in the scaled integers; operations that must fit a requested
/// scale (<see cref="Divide"/>, <see cref="DivideRounded"/>) truncate or round there.
/// </summary>
public sealed class BigFloat
{
    /// <summary>Largest exponent kept in the shared 10^n cache (R3).</summary>
    private const int MaxCachedExponent = 256;

    private static readonly Dictionary<int, BigInteger> Pow10Cache = new();
    private static readonly object Pow10Lock = new();

    public BigFloat(BigInteger value, int scale = 0)
    {
        ScaledValue = value;
        Scale = scale;
    }

    public BigInteger ScaledValue { get; }

    public int Scale { get; }

    public bool IsZero => ScaledValue.IsZero;

    public int Sign => ScaledValue.Sign;

    /// <summary>
    /// Returns 10^n as a BigInteger. Small exponents are cached; large ones are computed
    /// on demand and not retained, so the cache stays bounded (R3). The lock is only held
    /// for the lookup and the insert, never while the power is computed.
    /// </summary>
    public static BigInteger Pow10(int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);

        if (n > MaxCachedExponent)
            return BigInteger.Pow(10, n);

        lock (Pow10Lock)
        {
            if (Pow10Cache.TryGetValue(n, out BigInteger cached))
                return cached;
        }

        // Compute outside the lock so a slow power does not block other threads.
        BigInteger value = BigInteger.Pow(10, n);

        lock (Pow10Lock)
        {
            if (Pow10Cache.Count <= MaxCachedExponent)
                Pow10Cache[n] = value;
        }

        return value;
    }

    /// <summary>Exact multiplication of the scaled integers.</summary>
    public static BigFloat operator *(BigFloat a, BigFloat b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return new BigFloat(a.ScaledValue * b.ScaledValue, a.Scale + b.Scale);
    }

    /// <summary>
    /// Divides two BigFloat numbers, producing a result with <paramref name="precision"/>
    /// decimals. Integer division truncates toward zero; digits below the requested scale
    /// are dropped, so the quotient is never rounded.
    /// </summary>
    public static BigFloat Divide(BigFloat dividend, BigFloat divisor, int precision)
    {
        ArgumentNullException.ThrowIfNull(dividend);
        ArgumentNullException.ThrowIfNull(divisor);
        ArgumentOutOfRangeException.ThrowIfNegative(precision);
        if (divisor.ScaledValue.IsZero)
            throw new DivideByZeroException("Divisor is zero.");

        // result = q_s * 10^(-precision)
        // q_s = dividend.scaledValue * 10^(precision + divisor.scale - dividend.scale) / divisor.scaledValue
        int exponent = checked(precision + divisor.Scale - dividend.Scale);
        BigInteger scaledDividend;

        if (exponent >= 0)
        {
            scaledDividend = dividend.ScaledValue * Pow10(exponent);
        }
        else
        {
            // The dividend carries more decimals than the requested scale: drop its
            // low-order digits (truncation toward zero), then divide.
            scaledDividend = dividend.ScaledValue / Pow10(-exponent);
        }

        return new BigFloat(scaledDividend / divisor.ScaledValue, precision);
    }

    /// <summary>
    /// Divides and rounds once, half away from zero, to <paramref name="precision"/>
    /// decimals. One extra guard digit carries the information needed to round.
    /// </summary>
    public static BigFloat DivideRounded(BigFloat dividend, BigFloat divisor, int precision)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(precision);

        BigFloat quotient = Divide(dividend, divisor, checked(precision + 1));
        BigInteger scaled = quotient.ScaledValue;

        // Half away from zero: shift the magnitude by half a unit and truncate.
        BigInteger rounded = scaled.Sign >= 0 ? (scaled + 5) / 10 : (scaled - 5) / 10;
        return new BigFloat(rounded, precision);
    }

    /// <summary>Adds two BigFloat numbers, aligning their scales exactly.</summary>
    public static BigFloat operator +(BigFloat a, BigFloat b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        if (a.Scale > b.Scale)
            return new BigFloat(a.ScaledValue + b.ScaledValue * Pow10(a.Scale - b.Scale), a.Scale);
        if (b.Scale > a.Scale)
            return new BigFloat(a.ScaledValue * Pow10(b.Scale - a.Scale) + b.ScaledValue, b.Scale);
        return new BigFloat(a.ScaledValue + b.ScaledValue, a.Scale);
    }

    /// <summary>Subtracts two BigFloat numbers, aligning their scales exactly.</summary>
    public static BigFloat operator -(BigFloat a, BigFloat b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        if (a.Scale > b.Scale)
            return new BigFloat(a.ScaledValue - b.ScaledValue * Pow10(a.Scale - b.Scale), a.Scale);
        if (b.Scale > a.Scale)
            return new BigFloat(a.ScaledValue * Pow10(b.Scale - a.Scale) - b.ScaledValue, b.Scale);
        return new BigFloat(a.ScaledValue - b.ScaledValue, a.Scale);
    }

    /// <summary>Negates the value.</summary>
    public static BigFloat operator -(BigFloat a)
    {
        ArgumentNullException.ThrowIfNull(a);
        return new BigFloat(-a.ScaledValue, a.Scale);
    }

    /// <summary>
    /// Formats the stored value exactly: every stored decimal is printed, including
    /// trailing zeros. <c>BigFloat(100, 2)</c> prints "1.00".
    /// </summary>
    public override string ToString()
    {
        if (Scale <= 0)
            return (ScaledValue * Pow10(-Scale)).ToString();

        BigInteger magnitude = BigInteger.Abs(ScaledValue);
        BigInteger divisor = Pow10(Scale);
        BigInteger integerPart = BigInteger.Divide(magnitude, divisor);
        BigInteger fractionalPart = BigInteger.Remainder(magnitude, divisor);

        var sb = new StringBuilder();
        if (Sign < 0)
            sb.Append('-');
        sb.Append(integerPart.ToString());
        sb.Append('.');
        sb.Append(fractionalPart.ToString().PadLeft(Scale, '0'));
        return sb.ToString();
    }

    /// <summary>
    /// Formats with exactly <paramref name="decimalPrecision"/> digits after the decimal
    /// point, padding with zeros or truncating (toward zero). Consistent with the no-argument
    /// overload for the same number of decimals.
    /// </summary>
    public string ToString(int decimalPrecision)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(decimalPrecision);

        if (decimalPrecision == 0)
        {
            if (Scale <= 0)
                return (ScaledValue * Pow10(-Scale)).ToString();

            BigInteger truncated = BigInteger.Divide(BigInteger.Abs(ScaledValue), Pow10(Scale));
            return Sign < 0 && !truncated.IsZero ? "-" + truncated : truncated.ToString();
        }

        if (Scale <= 0)
        {
            BigInteger integer = ScaledValue * Pow10(-Scale);
            return integer.ToString() + "." + new string('0', decimalPrecision);
        }

        BigInteger magnitude = BigInteger.Abs(ScaledValue);
        BigInteger divisor = Pow10(Scale);
        BigInteger integerPart = BigInteger.Divide(magnitude, divisor);
        BigInteger fractionalPart = BigInteger.Remainder(magnitude, divisor);
        string fraction = fractionalPart.ToString().PadLeft(Scale, '0');

        var sb = new StringBuilder();
        if (Sign < 0)
            sb.Append('-');
        sb.Append(integerPart.ToString());
        sb.Append('.');
        if (fraction.Length >= decimalPrecision)
            sb.Append(fraction, 0, decimalPrecision);
        else
        {
            sb.Append(fraction);
            sb.Append('0', decimalPrecision - fraction.Length);
        }

        return sb.ToString();
    }
}
