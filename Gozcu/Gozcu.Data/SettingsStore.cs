namespace Gozcu.Data;

public static class SettingsStore
{
    public static string? Get(string key)
    {
        using var db = DatabaseInitializer.Create();
        return db.AppSettings.Find(key)?.Value;
    }

    public static void Set(string key, string value)
    {
        using var db = DatabaseInitializer.Create();
        var setting = db.AppSettings.Find(key);
        if (setting == null)
            db.AppSettings.Add(new AppSetting { Key = key, Value = value });
        else
            setting.Value = value;
        db.SaveChanges();
    }
}