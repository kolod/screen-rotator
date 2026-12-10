using ScreenRotator.Core.Settings;

namespace ScreenRotator.Core.Tests;

[TestClass]
public sealed class SettingsStoreTests
{
    private string _dir = null!;

    [TestInitialize]
    public void Init() => _dir = Directory.CreateTempSubdirectory("screen-rotator-tests").FullName;

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_dir, recursive: true);

    [TestMethod]
    public void MissingFileGivesDefaults()
    {
        var settings = new SettingsStore(Path.Combine(_dir, "none.json")).Load();
        Assert.AreEqual(4210, settings.Port);
        Assert.IsFalse(settings.Paused);
        Assert.IsEmpty(settings.Links);
    }

    [TestMethod]
    public void RoundTrips()
    {
        var store = new SettingsStore(Path.Combine(_dir, "sub", "settings.json"));
        var saved = new AppSettings { Paused = true, Port = 5000 }.WithLink("a", @"\\?\DISPLAY#ABC");
        store.Save(saved);

        var loaded = store.Load();
        Assert.IsTrue(loaded.Paused);
        Assert.AreEqual(5000, loaded.Port);
        Assert.AreEqual(@"\\?\DISPLAY#ABC", loaded.FindLink("a")!.MonitorId);
    }

    [TestMethod]
    public void CorruptFileGivesDefaults()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ not json");
        Assert.AreEqual(4210, new SettingsStore(path).Load().Port);
    }

    [TestMethod]
    public void WithLinkReplacesAndRemoves()
    {
        var settings = new AppSettings().WithLink("a", "m1").WithLink("b", "m2").WithLink("a", "m3");
        Assert.HasCount(2, settings.Links);
        Assert.AreEqual("m3", settings.FindLink("a")!.MonitorId);

        settings = settings.WithLink("a", null);
        Assert.IsNull(settings.FindLink("a"));
        Assert.AreEqual("m2", settings.FindLink("b")!.MonitorId);
    }
}
