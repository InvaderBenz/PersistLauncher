namespace PersistLauncher.Services;

public static class InstallLocationGuard
{
    public static bool IsWritable(string directory, out string error)
    {
        error = "";
        try
        {
            Directory.CreateDirectory(directory);
            var test = Path.Combine(directory, ".write_test");
            File.WriteAllText(test, "ok");
            File.Delete(test);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
