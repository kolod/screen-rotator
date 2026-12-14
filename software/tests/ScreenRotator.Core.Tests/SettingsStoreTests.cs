using System.Numerics;
using ScreenRotator.Core.Orientation;
using ScreenRotator.Core.Settings;

namespace ScreenRotator.Core.Tests;

[TestClass]
public sealed class SettingsStoreTests
{
    private static readonly Calibration Cal = new(new Vector3(-0.92f, -0.37f, -0.12f), new Vector3(0.35f, -0.93f, -0.1f), Rotation.PortraitFlipped);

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
        var saved = new AppSettings { Paused = true, Port = 5000 }.WithLink(new DeviceLink("a", @"\\?\DISPLAY#ABC", Cal));
        store.Save(saved);

        var loaded = store.Load();
        Assert.IsTrue(loaded.Paused);
        Assert.AreEqual(5000, loaded.Port);
        Assert.AreEqual(new DeviceLink("a", @"\\?\DISPLAY#ABC", Cal), loaded.FindLink("a"));

        var json = File.ReadAllText(store.Path);
        StringAssert.Contains(json, "\"PortraitFlipped\"");
        StringAssert.Contains(json, "-0.92");
    }

    [TestMethod]
    public void LinkFromAnOlderVersionHasNoCalibration()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, """{"links":[{"deviceId":"a","monitorId":"m1"}]}""");
        var link = new SettingsStore(path).Load().FindLink("a");
        Assert.AreEqual("m1", link!.MonitorId);
        Assert.IsNull(link.Calibration);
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
        var settings = new AppSettings()
            .WithLink(new DeviceLink("a", "m1", Cal))
            .WithLink(new DeviceLink("b", "m2", Cal))
            .WithLink(new DeviceLink("a", "m3", Cal));
        Assert.HasCount(2, settings.Links);
        Assert.AreEqual("m3", settings.FindLink("a")!.MonitorId);

        settings = settings.WithoutLink("a");
        Assert.IsNull(settings.FindLink("a"));
        Assert.AreEqual("m2", settings.FindLink("b")!.MonitorId);
    }

    [TestMethod]
    public void OneDevicePerMonitor()
    {
        var settings = new AppSettings()
            .WithLink(new DeviceLink("a", "m1", Cal))
            .WithLink(new DeviceLink("b", "m1", Cal));
        Assert.IsNull(settings.FindLink("a"));
        Assert.AreEqual("b", settings.FindLinkForMonitor("m1")!.DeviceId);
    }
}
