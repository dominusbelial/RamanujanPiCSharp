using System.Runtime.InteropServices;

namespace RamanujanPiCSharp;

/// <summary>
/// Where <c>-o</c> writes. A file is written under a temporary name in the same folder and takes the real name only
/// when it is complete, so a full disk or Ctrl+C leaves an older result as it was. Devices and pipes are written directly.
/// </summary>
internal sealed class OutputFile : IDisposable
{
    private readonly FileStream _stream;
    private readonly string? _temporary, _target;   // null: written directly
    private readonly PosixSignalRegistration[] _signals = [];

    private OutputFile(FileStream direct) => _stream = direct;

    private OutputFile(string target)
    {
        _target = target;
        _temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        _stream = new FileStream(_temporary, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        // The signal still ends the program afterwards; it only takes the temporary file along.
        _signals = [.. new[] { PosixSignal.SIGINT, PosixSignal.SIGTERM }.Select(s => PosixSignalRegistration.Create(s, _ => DeleteTemporary()))];
    }

    /// <summary>Checks that the path can be written and changes nothing that is there.</summary>
    public static OutputFile Open(string path)
    {
        if (Directory.Exists(path))
            throw new IOException("it is a folder.");
        if (!Path.Exists(path) && new FileInfo(path).LinkTarget is null)
            return new OutputFile(Path.GetFullPath(path));

        var existing = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
        if (!IsRegularFile(existing, path))
            return new OutputFile(existing);

        existing.Dispose();
        // Through a link, the file it points to is replaced, not the link.
        return new OutputFile(File.ResolveLinkTarget(path, returnFinalTarget: true)?.FullName ?? Path.GetFullPath(path));
    }

    // Only a regular file accepts a length. /dev/stdout may be a file someone else is writing to: never replace that.
    private static bool IsRegularFile(FileStream stream, string path)
    {
        if (!stream.CanSeek || Path.GetFullPath(path).StartsWith("/dev/", StringComparison.Ordinal))
            return false;
        try
        {
            stream.SetLength(stream.Length);
            return true;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    public void Save(string text)
    {
        if (_temporary is null && _stream.CanSeek)
            _stream.Seek(0, SeekOrigin.End);
        using (var writer = new StreamWriter(_stream))
            writer.Write(text);
        if (_temporary is null)
            return;

        if (!OperatingSystem.IsWindows() && File.Exists(_target))
            File.SetUnixFileMode(_temporary, File.GetUnixFileMode(_target));
        File.Move(_temporary, _target!, overwrite: true);
    }

    public void Dispose()
    {
        foreach (var signal in _signals)
            signal.Dispose();
        try
        {
            _stream.Dispose();
        }
        catch (IOException)
        {
            // The write has already failed and been reported.
        }
        DeleteTemporary();
    }

    private void DeleteTemporary()
    {
        if (_temporary is not null)
            File.Delete(_temporary);
    }
}
