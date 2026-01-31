using System.Text;

namespace PersistLauncher.Services;

public sealed class FileLog
{
    private readonly string _path;
    private readonly object _lock = new();
    private readonly long _maxBytes;
    private readonly int _keepFiles;

    public FileLog(string path, long maxBytes = 5 * 1024 * 1024, int keepFiles = 3)
    {
        _path = path;
        _maxBytes = maxBytes;
        _keepFiles = keepFiles;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
    }

    public void Info(string message) => Write("INFO", message);
    public void Debug(string message) => Write("DEBUG", message);
    public void Warn(string message) => Write("WARN", message);
    public void Error(string message, Exception? ex = null) => Write("ERROR", $"{message}{Format(ex)}");

    private void Write(string level, string message)
    {
        var line = $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff}Z [{level}] {message}";
        lock (_lock)
        {
            RotateIfNeeded_NoThrow();
            File.AppendAllText(_path, line + Environment.NewLine, Encoding.UTF8);
        }
    }

    private void RotateIfNeeded_NoThrow()
    {
        try
        {
            var fi = new FileInfo(_path);
            if (fi.Exists && fi.Length < _maxBytes) return;

            for (int i = _keepFiles - 1; i >= 1; i--)
            {
                var src = _path + "." + i;
                var dst = _path + "." + (i + 1);
                if (File.Exists(dst)) File.Delete(dst);
                if (File.Exists(src)) File.Move(src, dst);
            }

            var first = _path + ".1";
            if (File.Exists(first)) File.Delete(first);
            if (File.Exists(_path)) File.Move(_path, first);
        }
        catch { }
    }

    private static string Format(Exception? ex)
        => ex is null ? "" : $"{Environment.NewLine}{ex}";
}
