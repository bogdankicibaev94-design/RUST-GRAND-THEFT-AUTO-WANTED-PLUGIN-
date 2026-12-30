using System.Text.Json;

namespace BerriesStudio.Core;

public sealed class XAnimaSettings
{
    public string Theme { get; set; } = "Dark";
    public string AccentColor { get; set; } = "#367FC4";
    public string PreviewQuality { get; set; } = "High";
    public string RustInstallPath { get; set; } = "";
    public bool AutoSaveEnabled { get; set; } = true;
    public int AutoSaveMinutes { get; set; } = 5;
    public int DefaultFps { get; set; } = 30;
    public int DefaultDurationFrames { get; set; } = 150;
    public List<string> RecentProjects { get; set; } = new();

    public static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "XAnima", "settings.json");

    public static XAnimaSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return new XAnimaSettings();
            return JsonSerializer.Deserialize<XAnimaSettings>(File.ReadAllText(SettingsPath)) ?? new XAnimaSettings();
        }
        catch { return new XAnimaSettings(); }
    }

    public void Save()
    {
        string path = SettingsPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }

    public void AddRecent(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string full = Path.GetFullPath(path);
        RecentProjects.RemoveAll(p => string.Equals(p, full, StringComparison.OrdinalIgnoreCase));
        RecentProjects.Insert(0, full);
        if (RecentProjects.Count > 12) RecentProjects.RemoveRange(12, RecentProjects.Count - 12);
        Save();
    }
}
