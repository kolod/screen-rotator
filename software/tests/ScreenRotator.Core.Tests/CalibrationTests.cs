using System.Numerics;
using ScreenRotator.Core.Orientation;

namespace ScreenRotator.Core.Tests;

[TestClass]
public sealed class CalibrationTests
{
    // The real board on a monitor: in landscape gravity points along -X, in portrait along -Y.
    private static readonly Vector3 L = new(-1, 0, 0);
    private static readonly Vector3 P = new(0, -1, 0);
    private static readonly Calibration Cal = new(L, P, Rotation.Portrait);

    /// <summary>Gravity with the monitor turned by <paramref name="deg"/> from landscape towards the calibrated portrait.</summary>
    private static Vector3 Turned(float deg)
    {
        var r = deg * MathF.PI / 180f;
        return MathF.Cos(r) * L + MathF.Sin(r) * P;
    }

    [TestMethod]
    public void ClassifiesTheFourPositions()
    {
        Assert.AreEqual(Rotation.Landscape, Cal.Classify(L));
        Assert.AreEqual(Rotation.Portrait, Cal.Classify(P));
        Assert.AreEqual(Rotation.LandscapeFlipped, Cal.Classify(-L));
        Assert.AreEqual(Rotation.PortraitFlipped, Cal.Classify(-P));
    }

    [TestMethod]
    public void PortraitTheOtherWay()
    {
        var cal = Cal with { PortraitAs = Rotation.PortraitFlipped };
        Assert.AreEqual(Rotation.PortraitFlipped, cal.Classify(P));
        Assert.AreEqual(Rotation.Portrait, cal.Classify(-P));
        Assert.AreEqual(Rotation.Landscape, cal.Classify(L));
    }

    [TestMethod]
    [DataRow(25f, Rotation.Landscape)]
    [DataRow(-25f, Rotation.Landscape)]
    [DataRow(70f, Rotation.Portrait)]
    [DataRow(200f, Rotation.LandscapeFlipped)]
    [DataRow(290f, Rotation.PortraitFlipped)]
    public void ToleratesAnImperfectPosition(float deg, Rotation expected) =>
        Assert.AreEqual(expected, Cal.Classify(Turned(deg)));

    [TestMethod]
    [DataRow(45f)]
    [DataRow(135f)]
    [DataRow(-45f)]
    public void HalfwayIsUndecided(float deg) => Assert.IsNull(Cal.Classify(Turned(deg)));

    [TestMethod]
    public void FlatIsUndecided()
    {
        Assert.IsNull(Cal.Classify(new Vector3(0, 0, -1)));
        Assert.IsNull(Cal.Classify(Vector3.Zero));
    }

    [TestMethod]
    public void IgnoresScaleAndOffAxisNoise()
    {
        Assert.AreEqual(Rotation.Portrait, Cal.Classify(new Vector3(0.05f, -0.97f, 0.1f)));
        Assert.AreEqual(Rotation.Landscape, Cal.Classify(new Vector3(-1.08f, 0.02f, -0.2f)));
    }

    [TestMethod]
    public void WorksWithAnyMounting()
    {
        // Device plugged in at an angle: its axes have nothing to do with the screen.
        var q = Quaternion.CreateFromYawPitchRoll(0.7f, -1.1f, 2.3f);
        var cal = new Calibration(Vector3.Transform(L, q), Vector3.Transform(P, q), Rotation.Portrait);
        Assert.AreEqual(Rotation.Landscape, cal.Classify(Vector3.Transform(L, q)));
        Assert.AreEqual(Rotation.Portrait, cal.Classify(Vector3.Transform(P, q)));
        Assert.AreEqual(Rotation.LandscapeFlipped, cal.Classify(Vector3.Transform(-L, q)));
        Assert.AreEqual(Rotation.PortraitFlipped, cal.Classify(Vector3.Transform(-P, q)));
    }

    [TestMethod]
    public void WorksOnATiltedMonitor()
    {
        // Screen leaning back 20°: every position has the same component along the turning axis (Z).
        var tilt = 20f * MathF.PI / 180f;
        Vector3 At(Vector3 inPlane) => MathF.Cos(tilt) * inPlane + MathF.Sin(tilt) * Vector3.UnitZ;
        var cal = new Calibration(At(L), At(P), Rotation.Portrait);

        Assert.AreEqual(CalibrationCheck.Ok, Calibration.Check(At(L), At(P)));
        Assert.AreEqual(Rotation.Landscape, cal.Classify(At(L)));
        Assert.AreEqual(Rotation.Portrait, cal.Classify(At(P)));
        Assert.AreEqual(Rotation.LandscapeFlipped, cal.Classify(At(-L)));
        Assert.AreEqual(Rotation.PortraitFlipped, cal.Classify(At(-P)));
    }

    [TestMethod]
    public void ChecksTheReadings()
    {
        Assert.AreEqual(CalibrationCheck.Ok, Calibration.Check(L, P));
        Assert.AreEqual(CalibrationCheck.Ok, Calibration.Check(L, Turned(70)));
        Assert.AreEqual(CalibrationCheck.TooClose, Calibration.Check(L, Turned(30)));
        Assert.AreEqual(CalibrationCheck.TooFar, Calibration.Check(L, -L));
        Assert.AreEqual(CalibrationCheck.NotAtRest, Calibration.Check(L, 0.3f * P));
        Assert.AreEqual(CalibrationCheck.NotAtRest, Calibration.Check(1.6f * L, P));
    }
}
