using System.Globalization;

namespace RamanujanPiCSharp;

/// <summary>
/// Command-line front end. Kept separate from <c>Program</c> so parsing and exit codes
/// can be tested without spawning a process.
/// </summary>
public static class Cli
{
    public const int ExitOk = 0;
    public const int ExitRuntimeError = 1;
    public const int ExitUsage = 2;

    private const int DefaultTerms = 100;
    private const int DefaultPrecision = 100;

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        int terms = DefaultTerms;
        int precision = DefaultPrecision;
        string? outputPath = null;
        bool termsGiven = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];

            switch (arg)
            {
                case "-h":
                case "--help":
                    WriteUsage(stdout);
                    return ExitOk;

                case "-o":
                case "--output":
                    if (i + 1 >= args.Length)
                    {
                        WriteError(stderr, $"{arg} requires a file path.");
                        return ExitUsage;
                    }

                    string path = args[++i];
                    if (path.Length == 0 || path.StartsWith('-'))
                    {
                        WriteError(stderr, $"{arg} requires a file path; got '{path}', which is not a valid path.");
                        return ExitUsage;
                    }

                    outputPath = path;
                    break;

                case "-p":
                case "--precision":
                    if (i + 1 >= args.Length)
                    {
                        WriteError(stderr, $"{arg} requires a number of decimals.");
                        return ExitUsage;
                    }

                    string precisionText = args[++i];
                    if (!int.TryParse(precisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedPrecision))
                    {
                        WriteError(stderr, $"invalid precision '{precisionText}': expected a number of decimals.");
                        return ExitUsage;
                    }

                    if (parsedPrecision < 1 || parsedPrecision > PiCalculator.MaxDigits)
                    {
                        WriteError(stderr,
                            $"precision must be between 1 and {PiCalculator.MaxDigits:N0}; got {parsedPrecision}.");
                        return ExitUsage;
                    }

                    precision = parsedPrecision;
                    break;

                default:
                    if (arg.StartsWith('-'))
                    {
                        // A negative number is a term count, not an option; report it as such.
                        if (int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                            WriteError(stderr, $"terms must be a positive integer; got '{arg}'.");
                        else
                            WriteError(stderr, $"unknown option '{arg}'.");
                        return ExitUsage;
                    }

                    if (!int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedTerms))
                    {
                        WriteError(stderr, $"invalid term count '{arg}': expected a positive integer.");
                        return ExitUsage;
                    }

                    if (parsedTerms < 1)
                    {
                        WriteError(stderr, $"terms must be a positive integer; got '{arg}'.");
                        return ExitUsage;
                    }

                    if (termsGiven)
                    {
                        WriteError(stderr, $"unexpected extra argument '{arg}'.");
                        return ExitUsage;
                    }

                    terms = parsedTerms;
                    termsGiven = true;
                    break;
            }
        }

        TermPlan plan = PiCalculator.PlanTerms(terms, precision);

        // Open the output file before the expensive computation (R6), and keep the handle
        // so the path is known to be writable. The file is only truncated on success.
        FileStream? output = null;
        if (outputPath != null)
        {
            try
            {
                output = new FileStream(outputPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                WriteError(stderr, $"cannot write to '{outputPath}': {ex.Message}");
                return ExitRuntimeError;
            }
        }

        try
        {
            stdout.WriteLine("--- Ramanujan-Chudnovsky Pi Engine ---");
            stdout.WriteLine($"Terms: {plan.Used}");
            stdout.WriteLine($"Requested precision: {precision} decimals");
            if (plan.Raised)
            {
                stderr.WriteLine(
                    $"Warning: {plan.Requested} terms yield only about {plan.RequestedDigits:F1} correct digits; " +
                    $"using {plan.Needed} terms for {precision} decimals.");
            }

            stdout.WriteLine("Calculating...");
            BigFloat pi = PiCalculator.CalculatePi(plan.Used, precision);
            string result = pi.ToString(precision);

            if (output != null)
            {
                output.SetLength(0);
                using (var writer = new StreamWriter(output))
                    writer.Write(result + Environment.NewLine);
                stdout.WriteLine($"\nSuccess! Result written to: {outputPath}");
                output = null; // disposed by the StreamWriter
            }
            else
            {
                stdout.WriteLine("\nResult:");
                stdout.WriteLine(result);
            }

            return ExitOk;
        }
        catch (Exception ex)
        {
            stderr.WriteLine($"An error occurred: {ex.Message}");
            return ExitRuntimeError;
        }
        finally
        {
            output?.Dispose();
        }
    }

    private static void WriteError(TextWriter stderr, string message)
    {
        stderr.WriteLine($"Error: {message}");
    }

    private static void WriteUsage(TextWriter stdout)
    {
        stdout.WriteLine("RamanujanPiCSharp - Chudnovsky pi to arbitrary precision");
        stdout.WriteLine();
        stdout.WriteLine("Usage:");
        stdout.WriteLine("  RamanujanPiCSharp [terms] [-p|--precision <digits>] [-o|--output <file>]");
        stdout.WriteLine();
        stdout.WriteLine("Arguments:");
        stdout.WriteLine($"  terms                  Requested Chudnovsky terms (default {DefaultTerms}). The count is");
        stdout.WriteLine("                         derived from the precision: too few are raised, excess is trimmed.");
        stdout.WriteLine($"  -p, --precision <n>    Decimals to print, 1..{PiCalculator.MaxDigits:N0} (default {DefaultPrecision}).");
        stdout.WriteLine("  -o, --output <file>    Write the result to <file> instead of standard output.");
        stdout.WriteLine("  -h, --help             Show this help and exit.");
        stdout.WriteLine();
        stdout.WriteLine("Exit codes:");
        stdout.WriteLine("  0  success");
        stdout.WriteLine("  1  runtime or I/O error (including an unusable output path)");
        stdout.WriteLine("  2  usage error (unknown option, malformed number, invalid precision or terms)");
    }
}
