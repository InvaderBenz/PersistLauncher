using System.Text.Json;

namespace PersistLauncher.Services;

public sealed class HashCache
{
    private readonly string _path;
    private readonly FileLog _log;
    private readonly object _lock = new();
    private Dictionary<string, Entry> _db = new(StringComparer.OrdinalIgnoreCase);

    private sealed record Entry(long Size, long LastWriteUtcTicks, string Sha256Hex);

    public HashCache(string path, FileLog log)
    {
        _path = path;
        _log = log;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        Load();
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_path)) return;
            var json = File.ReadAllText(_path);
            _db = JsonSerializer.Deserialize<Dictionary<string, Entry>>(json) ?? _db;
        }
        catch (Exception ex)
        {
            _log.Warn($"HashCache load failed: {ex.Message}");
        }
    }

    private void Save()
    {
        try
        {
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_db));
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex)
        {
            _log.Warn($"HashCache save failed: {ex.Message}");
        }
    }

    public bool TryGetValid(string filePath, out string sha256Hex)
    {
        sha256Hex = "";
        try
        {
            if (!File.Exists(filePath)) return false;

            var fi = new FileInfo(filePath);
            var key = Normalize(filePath);

            lock (_lock)
            {
                if (_db.TryGetValue(key, out var e))
                {
                    if (e.Size == fi.Length && e.LastWriteUtcTicks == fi.LastWriteTimeUtc.Ticks)
                    {
                        sha256Hex = e.Sha256Hex;
                        return true;
                    }
                }
            }
        }
        catch { }
        return false;
    }

    public void Put(string filePath, string sha256Hex)
    {
        try
        {
            var fi = new FileInfo(filePath);
            var key = Normalize(filePath);

            lock (_lock)
            {
                _db[key] = new Entry(fi.Length, fi.LastWriteTimeUtc.Ticks, sha256Hex);
                Save();
            }
        }
        catch { }
    }

    private static string Normalize(string p) => Path.GetFullPath(p);
}
