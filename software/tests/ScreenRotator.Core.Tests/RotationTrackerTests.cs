using System.Numerics;
using ScreenRotator.Core.Orientation;

namespace ScreenRotator.Core.Tests;

[TestClass]
public sealed class RotationTrackerTests
{
    private static readonly Vector3 L = new(-1, 0, 0);
    private static readonly Vector3 P = new(0, -1, 0);
    private static readonly Calibration Cal = new(L, P, Rotation.Portrait);

    [TestMethod]
    public void FirstReadingIsApplied()
    {
        var tracker = new RotationTracker();
        Assert.IsTrue(tracker.TryUpdate("a", L, Cal, out var rotation));
        Assert.AreEqual(Rotation.Landscape, rotation);
    }

    [TestMethod]
    public void HeartbeatInTheSamePositionIsNotApplied()
    {
        var tracker = new RotationTracker();
        tracker.TryUpdate("a", L, Cal, out _);
        Assert.IsFalse(tracker.TryUpdate("a", L, Cal, out _));
    }

    [TestMethod]
    public void TurningIsApplied()
    {
        var tracker = new RotationTracker();
        tracker.TryUpdate("a", L, Cal, out _);
        Assert.IsTrue(tracker.TryUpdate("a", P, Cal, out var rotation));
        Assert.AreEqual(Rotation.Portrait, rotation);
    }

    [TestMethod]
    public void HalfwayKeepsTheLastRotation()
    {
        var tracker = new RotationTracker();
        tracker.TryUpdate("a", L, Cal, out _);
        Assert.IsFalse(tracker.TryUpdate("a", Vector3.Normalize(L + P), Cal, out _));
        Assert.IsFalse(tracker.TryUpdate("a", L, Cal, out _));
    }

    [TestMethod]
    public void DevicesAreIndependent()
    {
        var tracker = new RotationTracker();
        tracker.TryUpdate("a", L, Cal, out _);
        Assert.IsTrue(tracker.TryUpdate("b", L, Cal, out _));
    }

    [TestMethod]
    public void ForgetAppliesTheNextReadingAgain()
    {
        var tracker = new RotationTracker();
        tracker.TryUpdate("a", L, Cal, out _);
        tracker.Forget("a");
        Assert.IsTrue(tracker.TryUpdate("a", L, Cal, out _));
        tracker.Clear();
        Assert.IsTrue(tracker.TryUpdate("a", L, Cal, out _));
    }
}
