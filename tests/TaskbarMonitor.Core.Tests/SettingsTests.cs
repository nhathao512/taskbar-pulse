using Microsoft.Win32;
using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Settings;

namespace TaskbarMonitor.Core.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"TaskbarMonitor.Tests-{Guid.NewGuid():N}");
    private readonly string _registryKey = $@"Software\TaskbarMonitor.Tests-{Guid.NewGuid():N}";
    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }

        Registry.CurrentUser.DeleteSubKeyTree(_registryKey, throwOnMissingSubKey: false);
    }

    [Fact]
    public void Store_MissingFile_ReturnsNull() => Assert.Null(new JsonFileStore<AppSettings>(FilePath).Load());

    [Fact]
    public void Store_RoundTripsSettings()
    {
        var store = new JsonFileStore<AppSettings>(FilePath);
        store.Save(new AppSettings { LowBatteryThreshold = 30, HiddenDeviceKeys = ["hid:x"] });
        var loaded = store.Load()!;
        Assert.Equal(30, loaded.LowBatteryThreshold);
        Assert.Equal(["hid:x"], loaded.HiddenDeviceKeys);
    }

    [Fact]
    public void Store_RoundTripsHistory()
    {
        var store = new JsonFileStore<KnownDevice[]>(FilePath);
        KnownDevice[] devices = [new("bt:1", "AirPods của An", 80, DateTimeOffset.Now), new("hid:2", "Phím", null, null)];
        store.Save(devices);
        Assert.Equal(devices, store.Load());
        Assert.Contains("của An", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Store_CorruptFile_ReturnsNullAndKeepsBackup()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "{ hỏng");
        Assert.Null(new JsonFileStore<AppSettings>(FilePath).Load());
        Assert.True(File.Exists(FilePath + ".bad"));
    }

    [Theory]
    [InlineData(-10, 5)]
    [InlineData(20, 20)]
    [InlineData(70, 70)]
    [InlineData(999, 95)]
    public void Threshold_IsClamped(int value, int expected) =>
        Assert.Equal(expected, new AppSettings { LowBatteryThreshold = value }.LowBatteryThreshold);

    [Fact]
    public void Startup_TogglesOnlyForThisExecutable()
    {
        var startup = new StartupRegistration("App", @"C:\Thư mục\App.exe", _registryKey);
        Assert.False(startup.IsEnabled);
        startup.SetEnabled(true);
        Assert.True(startup.IsEnabled);
        Assert.False(new StartupRegistration("App", @"D:\Other\App.exe", _registryKey).IsEnabled);
        startup.SetEnabled(false);
        startup.SetEnabled(false);
        Assert.False(startup.IsEnabled);
    }
}
