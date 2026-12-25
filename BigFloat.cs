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
            return (Sign < 0 ? "-" : "") + Digits(BigInteger.Abs(ScaledValue) * Pow10(-Scale), 1);

        string digits = Digits(BigInteger.Abs(ScaledValue), Scale + 1);
        return string.Concat(Sign < 0 ? "-" : "", digits.AsSpan(0, digits.Length - Scale), ".", digits.AsSpan(digits.Length - Scale));
    }

    /// <summary>
    /// Formats with exactly <paramref name="decimalPrecision"/> digits after the decimal
    /// point, padding with zeros or truncating (toward zero). Consistent with the no-argument
    /// overload for the same number of decimals.
    /// </summary>
    public string ToString(int decimalPrecision)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(decimalPrecision);

        int scale = Math.Max(Scale, 0);
        string digits = Digits(BigInteger.Abs(ScaledValue) * Pow10(scale - Scale), scale + 1);
        ReadOnlySpan<char> integer = digits.AsSpan(0, digits.Length - scale);
        ReadOnlySpan<char> fraction = digits.AsSpan(digits.Length - scale);

        if (decimalPrecision == 0)
            return Sign < 0 && !integer.SequenceEqual("0") ? string.Concat("-", integer) : integer.ToString();

        var sb = new StringBuilder(integer.Length + decimalPrecision + 2);
        if (Sign < 0)
            sb.Append('-');
        sb.Append(integer).Append('.').Append(fraction[..Math.Min(fraction.Length, decimalPrecision)]);
        return sb.Append('0', Math.Max(0, decimalPrecision - fraction.Length)).ToString();
    }

    // BigInteger.ToString() is fast up to about this many digits; its time grows with the square of the length.
    private const int DigitBlock = 1024;

    /// <summary>
    /// The decimal digits of a non-negative number, padded with zeros to at least <paramref name="minDigits"/>.
    /// Long numbers are split in half by a power of ten until the pieces are short: a million digits take
    /// under a second instead of about twenty.
    /// </summary>
    internal static string Digits(BigInteger value, int minDigits)
    {
        // An upper bound for the number of digits: log10(2) = 0.30102999566...
        int width = Math.Max(minDigits, checked((int)(value.GetBitLength() * 0.3010299957) + 1));
        if (width <= DigitBlock)
            return value.ToString().PadLeft(minDigits, '0');

        // powers[i] = 10^(DigitBlock * 2^i); the last one splits the whole number.
        var powers = new List<BigInteger> { Pow10(DigitBlock) };
        while ((long)DigitBlock << powers.Count < width)
            powers.Add(powers[^1] * powers[^1]);

        var buffer = new char[width];
        Write(value, buffer, powers.Count - 1);

        int start = 0;
        while (start < width - minDigits && buffer[start] == '0')
            start++;
        return new string(buffer, start, width - start);

        void Write(BigInteger part, Span<char> target, int level)
        {
            while (level >= 0 && DigitBlock << level >= target.Length)
                level--;   // the piece at the front may be short
            if (level < 0)
            {
                string text = part.ToString();
                target[..(target.Length - text.Length)].Fill('0');
                text.CopyTo(target[(target.Length - text.Length)..]);
                return;
            }

            BigInteger high = BigInteger.DivRem(part, powers[level], out BigInteger low);
            int split = target.Length - (DigitBlock << level);
            Write(high, target[..split], level - 1);
            Write(low, target[split..], level - 1);
        }
    }
}
