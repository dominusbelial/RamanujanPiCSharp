using System.Numerics;

namespace RamanujanPiCSharp;

/// <summary>
/// How many Chudnovsky terms a run actually uses for a requested precision.
/// </summary>
/// <param name="Requested">Terms the caller asked for.</param>
/// <param name="Needed">Terms required for <c>precision</c> correct digits.</param>
public readonly record struct TermPlan(int Requested, int Needed)
{
    /// <summary>Terms the computation uses: always the number required.</summary>
    public int Used => Needed;

    /// <summary>True when the request was too small and had to be raised.</summary>
    public bool Raised => Requested < Needed;

    /// <summary>True when the request exceeded what the precision needs and was trimmed.</summary>
    public bool Trimmed => Requested > Needed;

    /// <summary>Digits the requested term count could have produced on its own.</summary>
    public double RequestedDigits => Requested * PiCalculator.DigitsPerTerm;
}

/// <summary>
/// Calculates π with the Chudnovsky series, using exact binary splitting and a single
/// rounded final division. Also provides an integer square root.
/// </summary>
public static class PiCalculator
{
    /// <summary>Hard upper bound for <c>-p</c> (R1).</summary>
    public const int MaxDigits = 10_000_000;

    /// <summary>Decimal digits per Chudnovsky term: log10(53360³ / 24).</summary>
    public const double DigitsPerTerm = 14.181647462725477;

    /// <summary>Extra decimals used for internal work so the last printed digit can be rounded.</summary>
    public const int GuardDigits = 30;

    /// <summary>Terms added beyond the strict estimate as a safety margin.</summary>
    private const int TermMargin = 3;

    // Parallelise a subtree only when it has at least this many terms...
    private const int ParallelTermThreshold = 1024;

    // ...and only down to this recursion depth, so the task count stays bounded.
    private const int MaxParallelDepth = 4;

    // First Newton precision for Sqrt; doubled until the target is reached (R8).
    private const int InitialSqrtPrecision = 32;

    private const long C = 426880;
    private const long SqrtArgument = 10005;
    private const long LStart = 13591409;
    private const long LIncrement = 545140134;
    private const long C3Over24 = 10939058860032000; // 640320³ / 24

    /// <summary>
    /// Number of terms needed to get <paramref name="precision"/> correct decimals
    /// (≈14.18 digits per term plus a small margin).
    /// </summary>
    public static int TermsNeeded(int precision)
    {
        if (precision < 1 || precision > MaxDigits)
            throw new ArgumentOutOfRangeException(nameof(precision), precision,
                $"precision must be between 1 and {MaxDigits}.");

        return checked((int)Math.Ceiling(precision / DigitsPerTerm) + TermMargin);
    }

    /// <summary>
    /// Couples the requested term count to the precision: too few terms are raised,
    /// pointless excess terms are trimmed. The used count never changes the digits printed.
    /// </summary>
    public static TermPlan PlanTerms(int requestedTerms, int precision)
    {
        if (requestedTerms < 1)
            throw new ArgumentOutOfRangeException(nameof(requestedTerms), requestedTerms,
                "terms must be >= 1.");

        return new TermPlan(requestedTerms, TermsNeeded(precision));
    }

    /// <summary>
    /// Calculates π with <paramref name="precision"/> decimals, correctly rounded
    /// (half away from zero). <paramref name="terms"/> is only a request: the count is
    /// corrected by <see cref="PlanTerms"/>.
    /// </summary>
    public static BigFloat CalculatePi(int terms, int precision)
    {
        TermPlan plan = PlanTerms(terms, precision);

        // Guard digits preserve enough information for one final rounding (R1: checked).
        int workingPrecision = checked(precision + GuardDigits);

        // Binary splitting: π = 426880·√10005 · Q / T, with P cancelling out.
        (_, BigInteger q, BigInteger t) = Split(0, plan.Used, 0);
        if (t.IsZero)
            throw new DivideByZeroException("The Chudnovsky denominator is zero.");

        BigInteger sqrtScaled = IntegerSqrtScaled(new BigInteger(SqrtArgument), 0, workingPrecision);
        BigInteger scaled = q * C * sqrtScaled / t;

        // One rounding, half away from zero, to the requested precision (B2).
        BigInteger guard = BigFloat.Pow10(GuardDigits);
        BigInteger magnitude = (BigInteger.Abs(scaled) + guard / 2) / guard;
        if (scaled.Sign < 0)
            magnitude = -magnitude;

        return new BigFloat(magnitude, precision);
    }

    /// <summary>
    /// Square root in pure BigInteger fixed point (B3): integer Newton, starting above the
    /// root, iterated until the value stops changing. No double/long seed and no fixed
    /// iteration count. The result is truncated (floor) at <paramref name="precision"/>.
    /// </summary>
    public static BigFloat Sqrt(BigFloat value, int precision)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfNegative(precision);
        if (value.Sign < 0)
            throw new ArgumentException("Cannot calculate the square root of a negative number.", nameof(value));

        if (value.IsZero)
            return new BigFloat(BigInteger.Zero, precision);

        // More decimals in the input than the result can depend on: floor(√y) = floor(√floor(y)).
        // What remains is 0 only when the root is below 10^-precision.
        if (2L * precision < value.Scale)
        {
            BigInteger y = value.ScaledValue / BigFloat.Pow10(value.Scale - 2 * precision);
            return new BigFloat(y.IsZero ? y : IntegerSqrtFromAbove(y, null), precision);
        }

        BigInteger scaled = IntegerSqrtScaled(value.ScaledValue, value.Scale, precision);
        return new BigFloat(scaled, precision);
    }

    /// <summary>
    /// floor(sqrt(scaledValue · 10^(-valueScale)) · 10^precision), computed with integer
    /// Newton iterations at doubling working precisions.
    /// </summary>
    private static BigInteger IntegerSqrtScaled(BigInteger scaledValue, int valueScale, int precision)
    {
        // value = scaledValue · 10^-valueScale. At p result decimals we need
        // y = scaledValue · 10^(2p - valueScale) and return floor(√y).
        int startPrecision = Math.Min(precision, InitialSqrtPrecision);
        startPrecision = Math.Max(startPrecision, (valueScale + 1) / 2); // keeps 2p ≥ valueScale

        BigInteger x = IntegerSqrtFromAbove(
            scaledValue * BigFloat.Pow10(checked(2 * startPrecision - valueScale)), null);

        int p = startPrecision;
        while (p < precision)
        {
            int next = (int)Math.Min((long)precision, 2L * p);
            BigInteger y = scaledValue * BigFloat.Pow10(checked(2 * next - valueScale));

            // x ≤ √(value)·10^p < x+1, so (x+1)·10^(next-p) is an upper bound at the
            // next precision: Newton stays monotone decreasing from above.
            BigInteger seed = (x + 1) * BigFloat.Pow10(next - p);
            x = IntegerSqrtFromAbove(y, seed);
            p = next;
        }

        return x;
    }

    /// <summary>
    /// Integer Newton iteration for floor(√y), starting from <paramref name="seed"/> which
    /// must be ≥ √y (or null to derive one from the bit length). Stops when the sequence
    /// stops decreasing.
    /// </summary>
    private static BigInteger IntegerSqrtFromAbove(BigInteger y, BigInteger? seed)
    {
        BigInteger x = seed ?? (BigInteger.One << (int)((y.GetBitLength() + 1) / 2));
        if (x.IsZero)
            x = BigInteger.One;

        while (true)
        {
            BigInteger next = (x + y / x) >> 1;
            if (next >= x)
                return x;
            x = next;
        }
    }

    /// <summary>
    /// Classic Chudnovsky binary splitting over terms [a, b): returns exact (P, Q, T) with
    /// Pab = Pam·Pmb, Qab = Qam·Qmb, Tab = Qmb·Tam + Pam·Tmb.
    /// The top levels run in parallel; integer arithmetic makes the result deterministic.
    /// </summary>
    private static (BigInteger P, BigInteger Q, BigInteger T) Split(int a, int b, int depth)
    {
        if (b - a == 1)
        {
            if (a == 0)
                return (BigInteger.One, BigInteger.One, new BigInteger(LStart));

            long k = a;
            BigInteger p = (6 * k - 5) * (2 * k - 1) * (6 * k - 1);
            BigInteger q = (BigInteger)k * k * k * C3Over24;
            BigInteger t = p * (LStart + LIncrement * k);
            if ((k & 1) != 0)
                t = -t;
            return (p, q, t);
        }

        int mid = a + (b - a) / 2;

        if (depth < MaxParallelDepth && b - a >= ParallelTermThreshold)
        {
            (BigInteger P, BigInteger Q, BigInteger T) left = default;
            (BigInteger P, BigInteger Q, BigInteger T) right = default;
            Parallel.Invoke(
                () => left = Split(a, mid, depth + 1),
                () => right = Split(mid, b, depth + 1));
            return Combine(left, right);
        }

        return Combine(Split(a, mid, depth + 1), Split(mid, b, depth + 1));
    }

    private static (BigInteger P, BigInteger Q, BigInteger T) Combine(
        (BigInteger P, BigInteger Q, BigInteger T) left,
        (BigInteger P, BigInteger Q, BigInteger T) right)
    {
        return (left.P * right.P, left.Q * right.Q, right.Q * left.T + left.P * right.T);
    }
}
