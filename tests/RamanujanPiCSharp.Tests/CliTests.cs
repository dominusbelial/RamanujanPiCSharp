using RamanujanPiCSharp;

namespace RamanujanPiCSharp.Tests;

public class CliTests
{
    private static (int Code, string Stdout, string Stderr) Run(params string[] args)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        int code = Cli.Run(args, stdout, stderr);
        return (code, stdout.ToString(), stderr.ToString());
    }

    [Fact]
    public void HelpExitsZero()
    {
        var help = Run("--help");
        Assert.Equal(Cli.ExitOk, help.Code);
        Assert.Contains("Usage:", help.Stdout);
        Assert.Contains("Exit codes:", help.Stdout);
        Assert.Equal("", help.Stderr);

        Assert.Equal(Cli.ExitOk, Run("-h").Code);
    }

    [Fact]
    public void DefaultRunPrintsRoundedPi()
    {
        var result = Run("-p", "10");

        Assert.Equal(Cli.ExitOk, result.Code);
        Assert.Contains("3.1415926536", result.Stdout);
        Assert.Equal("", result.Stderr);
    }

    [Fact]
    public void UnknownFlagIsUsageError()
    {
        var result = Run("-x", "5");

        Assert.Equal(Cli.ExitUsage, result.Code);
        Assert.Contains("unknown option '-x'", result.Stderr);
        Assert.Equal("", result.Stdout);
    }

    [Fact]
    public void OutputOptionDoesNotSwallowAnotherFlag()
    {
        var result = Run("-o", "-p", "10");

        Assert.Equal(Cli.ExitUsage, result.Code);
        Assert.Contains("requires a file path", result.Stderr);
    }

    [Theory]
    [InlineData("-p", "abc")]
    [InlineData("-p", "0")]
    [InlineData("-p", "-5")]
    [InlineData("-p", "10000001")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("abc")]
    [InlineData("1", "2")]
    public void BadArgumentsAreUsageErrors(params string[] args)
    {
        var result = Run(args);

        Assert.Equal(Cli.ExitUsage, result.Code);
        Assert.StartsWith("Error:", result.Stderr);
    }

    [Fact]
    public void MissingOptionValuesAreUsageErrors()
    {
        Assert.Equal(Cli.ExitUsage, Run("-p").Code);
        Assert.Equal(Cli.ExitUsage, Run("-o").Code);
    }

    [Fact]
    public void BadOutputPathFailsBeforeComputing()
    {
        string path = Path.Combine(Path.GetTempPath(), "no-such-dir-" + Guid.NewGuid().ToString("N"), "pi.txt");

        var result = Run("-p", "10000", "-o", path);

        Assert.Equal(Cli.ExitRuntimeError, result.Code);
        Assert.Contains("cannot write to", result.Stderr);
        Assert.DoesNotContain("Calculating", result.Stdout);
    }

    [Fact]
    public void FewTermsWarnOnStderrAndOutputStaysCorrect()
    {
        var result = Run("5", "-p", "100");

        Assert.Equal(Cli.ExitOk, result.Code);
        Assert.Contains("using 11 terms for 100 decimals", result.Stderr);
        Assert.Contains(Golden.Pi100, result.Stdout);
    }

    [Fact]
    public void ExcessTermsAreQuietlyTrimmed()
    {
        var result = Run("5000", "-p", "50");

        Assert.Equal(Cli.ExitOk, result.Code);
        Assert.Equal("", result.Stderr);
        Assert.Contains(Golden.Pi50, result.Stdout);
    }

    [Fact]
    public void OutputFileReceivesExactlyTheResult()
    {
        string path = Path.Combine(Path.GetTempPath(), "pi-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var result = Run("-p", "50", "-o", path);

            Assert.Equal(Cli.ExitOk, result.Code);
            Assert.Equal(Golden.Pi50, File.ReadAllText(path).Trim());
            Assert.Contains("written to", result.Stdout);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void NoWarningAboutATermCountNobodyGave()
    {
        var result = Run("-p", "5000");

        Assert.Equal(Cli.ExitOk, result.Code);
        Assert.Equal("", result.Stderr);
    }

    [Fact]
    public void ALongerOldFileIsReplacedCompletely()
    {
        string folder = Directory.CreateTempSubdirectory("pi-").FullName, path = Path.Combine(folder, "pi.txt");
        try
        {
            File.WriteAllText(path, new string('x', 5000));
            string target = path;
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                target = Path.Combine(folder, "link.txt");
                File.CreateSymbolicLink(target, path);
            }

            Assert.Equal(Cli.ExitOk, Run("-p", "50", "-o", target).Code);

            Assert.Equal(Golden.Pi50 + Environment.NewLine, File.ReadAllText(path));
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
                Assert.Equal(path, new FileInfo(target).LinkTarget);
                Assert.Equal(2, Directory.GetFiles(folder).Length);   // no temporary file left
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ADeviceIsWrittenDirectly()
    {
        if (OperatingSystem.IsWindows())
            return;

        Assert.Equal(Cli.ExitOk, Run("-p", "50", "-o", "/dev/null").Code);
        Assert.Equal(Cli.ExitRuntimeError, Run("-p", "50", "-o", Path.GetTempPath()).Code);   // a folder
    }
}
