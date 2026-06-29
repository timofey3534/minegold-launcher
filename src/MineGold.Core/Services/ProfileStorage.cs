using System.Text.Json;

namespace MineGold.Core.Services;

public class ProfileStorage
{
    private readonly string _path;
    private StoredProfile _data = new();

    public ProfileStorage()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MineGold");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "profile.json");
        Load();
    }

    public string Username
    {
        get => _data.Username;
        set { _data.Username = value; Save(); }
    }

    public string JavaArgs
    {
        get => _data.JavaArgs;
        set { _data.JavaArgs = value; Save(); }
    }

    public int RamMb
    {
        get => _data.RamMb;
        set { _data.RamMb = value; Save(); }
    }

    public string ThemeId
    {
        get => _data.ThemeId;
        set { _data.ThemeId = value; Save(); }
    }

    private void Load()
    {
        if (!File.Exists(_path)) return;
        try { _data = JsonSerializer.Deserialize<StoredProfile>(File.ReadAllText(_path)) ?? new(); }
        catch { _data = new(); }
    }

    private void Save() =>
        File.WriteAllText(_path, JsonSerializer.Serialize(_data));

    private class StoredProfile
    {
        public string Username { get; set; } = "Player";
        public string JavaArgs { get; set; } = "";
        public int RamMb { get; set; } = SystemRam.DefaultMb;
        public string ThemeId { get; set; } = "dark-gold";
    }
}
