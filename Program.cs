using System;
using System.Numerics;
using System.Text;

/// <summary>
/// Represents a high-precision floating-point number using scaled integer arithmetic.
/// value = scaledValue * 10^(-scale)
/// </summary>
class BigFloat
{
    private readonly BigInteger scaledValue;
    private readonly int scale;

    public BigFloat(BigInteger value, int scale = 0)
    {
        this.scaledValue = value;
        this.scale = scale;
    }

    public BigInteger ScaledValue => scaledValue;
    public int Scale => scale;

    private static readonly Dictionary<int, BigInteger> pow10Cache = new();
    private static readonly object pow10Lock = new object();

    /// <summary>
    /// Returns 10^n as a BigInteger (cached)
    /// </summary>
    public static BigInteger Pow10(int n)
    {
        if (n < 0)
            throw new ArgumentException("Pow10 does not support negative exponents");
        lock (pow10Lock)
        {
            if (pow10Cache.TryGetValue(n, out BigInteger cached))
                return cached;
            BigInteger val;
            if (n == 0)
            {
                val = BigInteger.One;
            }
            else if (pow10Cache.TryGetValue(n - 1, out BigInteger prev))
            {
                val = prev * 10;
            }
            else
            {
                val = BigInteger.Pow(10, n);
            }
            pow10Cache[n] = val;
            return val;
        }
    }

    /// <summary>
    /// Multiplies two BigFloat numbers
    /// </summary>
    public static BigFloat operator *(BigFloat a, BigFloat b)
    {
        return new BigFloat(a.scaledValue * b.scaledValue, a.scale + b.scale);
    }

    /// <summary>
    /// Divides two BigFloat numbers with specified precision
    /// Result has scale = precision
    /// </summary>
    public static BigFloat Divide(BigFloat dividend, BigFloat divisor, int precision)
    {
        if (divisor.ScaledValue == BigInteger.Zero)
            throw new DivideByZeroException("Divisor is zero");
        // We want: result = dividend / divisor with scale = precision
        // dividend = d_s * 10^(-d_sc)
        // divisor = dv_s * 10^(-dv_sc)
        // result = (d_s / dv_s) * 10^(-d_sc + dv_sc)
        // 
        // We want result to have scale = precision, so:
        // result = q_s * 10^(-precision)
        // q_s = (d_s / dv_s) * 10^(dv_sc - d_sc + precision)
        // q_s = (d_s * 10^(dv_sc - d_sc + precision)) / dv_s
        
        int exponent = precision + divisor.scale - dividend.scale;
        BigInteger scaledDividend;
        
        if (exponent >= 0)
        {
            scaledDividend = dividend.ScaledValue * Pow10(exponent);
        }
        else
        {
            // exponent is negative, so we divide the scaledValue by 10^(-exponent).
            // This is exact integer (truncating) division — the result is the
            // quotient of scaledDividend / divisor with the requested scale.
            scaledDividend = dividend.ScaledValue / Pow10(-exponent);
        }
        
        BigInteger quotient = scaledDividend / divisor.scaledValue;
        return new BigFloat(quotient, precision);
    }

    /// <summary>
    /// Adds two BigFloat numbers
    /// </summary>
    public static BigFloat operator +(BigFloat a, BigFloat b)
    {
        // Align scales by converting both to the higher scale
        if (a.scale > b.scale)
        {
            BigInteger scaledB = b.scaledValue * Pow10(a.scale - b.scale);
            return new BigFloat(a.scaledValue + scaledB, a.scale);
        }
        else if (b.scale > a.scale)
        {
            BigInteger scaledA = a.scaledValue * Pow10(b.scale - a.scale);
            return new BigFloat(scaledA + b.scaledValue, b.scale);
        }
        else
        {
            return new BigFloat(a.scaledValue + b.scaledValue, a.scale);
        }
    }

    /// <summary>
    /// Subtracts two BigFloat numbers
    /// </summary>
    public static BigFloat operator -(BigFloat a, BigFloat b)
    {
        if (a.scale > b.scale)
        {
            BigInteger scaledB = b.scaledValue * Pow10(a.scale - b.scale);
            return new BigFloat(a.scaledValue - scaledB, a.scale);
        }
        else if (b.scale > a.scale)
        {
            BigInteger scaledA = a.scaledValue * Pow10(b.scale - a.scale);
            return new BigFloat(scaledA - b.scaledValue, b.scale);
        }
        else
        {
            return new BigFloat(a.scaledValue - b.scaledValue, a.scale);
        }
    }

    /// <summary>
    /// Unary minus
    /// </summary>
    public static BigFloat operator -(BigFloat a)
    {
        return new BigFloat(-a.scaledValue, a.scale);
    }

    /// <summary>
    /// Converts the BigFloat to a string
    /// </summary>
    public override string ToString()
    {
        if (scaledValue == BigInteger.Zero)
            return "0";

        bool isNegative = scaledValue < BigInteger.Zero;
        BigInteger absValue = isNegative ? -scaledValue : scaledValue;

        StringBuilder sb = new StringBuilder();
        if (isNegative)
            sb.Append("-");

        if (scale <= 0)
        {
            // value = absValue * 10^|scale|
            BigInteger value = absValue * Pow10(-scale);
            sb.Append(value.ToString());
        }
        else
        {
            // value = absValue / 10^scale
            BigInteger divisor = Pow10(scale);
            BigInteger integerPart = absValue / divisor;
            BigInteger fractionalPart = absValue % divisor;

            sb.Append(integerPart.ToString());

            if (fractionalPart > 0)
            {
                sb.Append(".");
                string fracStr = fractionalPart.ToString();
                // Pad with leading zeros to scale digits
                if (fracStr.Length < scale)
                {
                    fracStr = fracStr.PadLeft(scale, '0');
                }
                sb.Append(fracStr);
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Converts the BigFloat to a string with specified decimal precision
    /// </summary>
    public string ToString(int decimalPrecision)
    {
        if (scaledValue == BigInteger.Zero)
            return "0." + new string('0', Math.Max(0, decimalPrecision));

        bool isNegative = scaledValue < BigInteger.Zero;
        BigInteger absValue = isNegative ? -scaledValue : scaledValue;

        StringBuilder sb = new StringBuilder();
        if (isNegative)
            sb.Append("-");

        if (scale <= 0)
        {
            // value = absValue * 10^|scale|, format with decimalPrecision digits after decimal
            BigInteger value = absValue * Pow10(-scale);
            sb.Append(value.ToString());
            sb.Append(".");
            sb.Append(new string('0', decimalPrecision));
        }
        else
        {
            // value = absValue / 10^scale
            BigInteger divisor = Pow10(scale);
            BigInteger integerPart = absValue / divisor;
            BigInteger fractionalPart = absValue % divisor;

            sb.Append(integerPart.ToString());
            sb.Append(".");

            string fracStr = fractionalPart.ToString();
            // Pad with leading zeros to scale digits
            if (fracStr.Length < scale)
            {
                fracStr = fracStr.PadLeft(scale, '0');
            }
            
            // Truncate or extend to requested precision
            if (fracStr.Length >= decimalPrecision)
            {
                sb.Append(fracStr.Substring(0, decimalPrecision));
            }
            else
            {
                sb.Append(fracStr);
                sb.Append(new string('0', decimalPrecision - fracStr.Length));
            }
        }

        return sb.ToString();
    }
}

/// <summary>
/// Calculates Pi using the Chudnovsky algorithm
/// </summary>
class PiCalculator
{
    /// <summary>
    /// Calculates square root using Newton's method
    /// </summary>
    public static BigFloat Sqrt(BigFloat value, int precision)
    {
        if (value.ScaledValue < 0)
            throw new ArgumentException("Cannot calculate square root of negative number");

        if (value.ScaledValue == 0)
            return new BigFloat(0, value.Scale / 2);

        BigInteger absValue = value.ScaledValue;
        
        // Generate a high-quality seed without precision loss
        // Method: Extract high-order decimal digits and use them for seed calculation
        // This avoids casting large BigIntegers to double, which loses precision
        
        BigInteger seedValue;
        int adjustedScale;
        
        // Check if we can safely convert to double (fits within ~15-17 significant digits)
        int totalDigits = absValue.ToString().Length;
        
        if (totalDigits <= 17)
        {
            // Safe to cast directly
            seedValue = absValue;
            adjustedScale = value.Scale;
        }
        else
        {
            // Extract approximately 17 significant decimal digits for double precision
            int highDigits = 17;
            int divisorPower = totalDigits - highDigits;
            seedValue = absValue / BigFloat.Pow10(divisorPower);
            adjustedScale = value.Scale - divisorPower;
        }
        
        // Calculate initial seed: sqrt(seedValue) * 10^(-adjustedScale/2)
        // Use the bit-length based adjustment for better accuracy
        double seedDouble = Math.Sqrt((double)seedValue) * Math.Pow(10, -adjustedScale / 2.0);
        
        // Scale seed to integer with 10 decimal places precision
        long seedLong = (long)(seedDouble * 1e10);
        BigFloat x = new BigFloat(new BigInteger(seedLong), 10);

        BigFloat two = new BigFloat(2, 0);

        // O(log precision) iterations — each one doubles correct digits.
        int iterations = (int)Math.Ceiling(Math.Log2(precision + 1)) + 4;
        for (int i = 0; i < iterations; i++)
        {
            BigFloat ratio = BigFloat.Divide(value, x, precision);
            x = BigFloat.Divide(x + ratio, two, precision);
        }

        return x;
    }

    /// <summary>
    /// Calculates Pi using the Chudnovsky algorithm
    /// </summary>
    /// <param name="terms">Number of terms to compute</param>
    /// <param name="precision">Number of decimal digits of precision</param>
    public static BigFloat CalculatePi(int terms, int precision)
    {
        // Constants from the Chudnovsky algorithm
        const long C_INT = 426880;
        const long SQRT_ARG = 10005;
        const long L_START = 13591409;
        const long X_START = 1;
        const long M_START = 1;
        const long K_START = 6;
        const long L_INCREMENT = 545140134;
        const long X_MULTIPLIER = 262537412640768000;
        const long K_INCREMENT = 12;

        // Use extra precision for intermediate calculations
        int workingPrecision = precision + 100;

        // Calculate sqrt(10005) with workingPrecision digits
        BigFloat sqrtArg = new BigFloat(SQRT_ARG, 0);
        BigFloat sqrtValue = Sqrt(sqrtArg, workingPrecision);

        // C = 426880 * sqrt(10005)
        BigFloat C_CONST = new BigFloat(C_INT, 0) * sqrtValue;

        // Initialize loop variables as BigInteger for integer arithmetic
        BigInteger M = M_START;
        BigInteger K = K_START;
        BigInteger L = L_START;
        BigInteger X = X_START;

        // S starts as the first term (L / X) with M = 1
        // For k=0: M=1, L=13591409, X=1, so term = 13591409/1 = 13591409
        BigFloat S = new BigFloat(L, 0);

        for (int k = 1; k < terms; k++)
        {
            // M = (M * (K^3 - 16*K)) / k^3  (integer division)
            BigInteger kInt = (BigInteger)k;
            BigInteger kCubed = kInt * kInt * kInt;

            // Compute K^3 - 16*K
            BigInteger K_cubed = K * K * K;
            BigInteger sixteen_K = 16 * K;
            BigInteger K_term = K_cubed - sixteen_K;

            // Update M
            M = (M * K_term) / kCubed;

            // L += 545140134
            L += L_INCREMENT;

            // X *= -262537412640768000
            X *= -X_MULTIPLIER;

            // S += term where term = (M * L) / X
            BigInteger ML = M * L;
            BigFloat term = BigFloat.Divide(new BigFloat(ML, 0), new BigFloat(X, 0), workingPrecision);
            S += term;

            // K += 12
            K += K_INCREMENT;
        }

        // pi = C / S
        BigFloat result = BigFloat.Divide(C_CONST, S, precision);
        return result;
    }
}

class Program
{
    static int Main(string[] args)
    {
        int terms = 100;
        int precision = 100;
        string? outputFile = null;
        bool parseError = false;

        // Parse command line arguments
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-o" || args[i] == "--output")
            {
                if (i + 1 < args.Length)
                {
                    outputFile = args[++i];
                }
                else
                {
                    Console.Error.WriteLine("Error: -o/--output requires a file path argument.");
                    parseError = true;
                    break;
                }
            }
            else if (args[i] == "-p" || args[i] == "--precision")
            {
                if (i + 1 >= args.Length)
                {
                    Console.Error.WriteLine("Error: -p/--precision requires a digits argument.");
                    parseError = true;
                    break;
                }
                string pArg = args[++i];
                if (!int.TryParse(pArg, out int p) || p < 1)
                {
                    Console.Error.WriteLine($"Error: invalid or non-positive precision '{pArg}'.");
                    parseError = true;
                    break;
                }
                precision = p;
            }
            else if (args[i].StartsWith("-"))
            {
                // Unknown flag — warn but tolerate
                Console.Error.WriteLine($"Warning: unknown option '{args[i]}' (ignored).");
            }
            else if (int.TryParse(args[i], out int t))
            {
                if (t < 1)
                {
                    Console.Error.WriteLine("Error: terms must be >= 1.");
                    parseError = true;
                    break;
                }
                terms = t;
            }
            else
            {
                Console.Error.WriteLine($"Warning: unrecognized argument '{args[i]}' (ignored).");
            }
        }

        if (parseError)
            return 2;

        Console.WriteLine("--- Ramanujan-Chudnovsky Pi Engine ---");
        Console.WriteLine($"Target iterations: {terms}");
        Console.WriteLine($"Requested precision: {precision} digits");

        try
        {
            Console.WriteLine("Calculating...");
            BigFloat pi = PiCalculator.CalculatePi(terms, precision);

            string resultStr = pi.ToString(precision);

            if (outputFile != null)
            {
                System.IO.File.WriteAllText(outputFile, resultStr);
                Console.WriteLine($"\nSuccess! Result written to: {outputFile}");
            }
            else
            {
                // Print result to terminal
                Console.WriteLine("\nResult:");
                Console.WriteLine(resultStr);
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"\nAn error occurred: {ex.Message}");
            return 1;
        }
    }
}
