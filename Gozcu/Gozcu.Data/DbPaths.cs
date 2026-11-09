namespace Gozcu.Data;
public static class DbPaths
{
    public static string DatabaseFile
    {
        get
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gozcu");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "gozcu.db");
        }
    }
}