using System.Numerics;

namespace ScreenRotator.Core.Orientation;

/// <summary>Result of <see cref="Calibration.Check"/>.</summary>
public enum CalibrationCheck
{
    Ok,
    /// <summary>A reading is far from 1 g: the monitor was moving, or the reading is broken.</summary>
    NotAtRest,
    /// <summary>The two readings are almost the same: the monitor was not turned far enough.</summary>
    TooClose,
    /// <summary>The two readings are nearly opposite: the monitor was turned upside down, not to portrait.</summary>
    TooFar,
}

/// <summary>
/// How one device sits on its monitor, measured in two positions. The device can be plugged into
/// any USB port, in any direction, so its axes mean nothing until the monitor has been shown to it
/// once in landscape and once in portrait.
/// </summary>
/// <param name="Landscape">Gravity in device axes with the monitor in normal landscape.</param>
/// <param name="Portrait">Gravity in device axes with the monitor turned to portrait.</param>
/// <param name="PortraitAs">
/// The Windows rotation that shows the picture upright in that portrait position:
/// <see cref="Rotation.Portrait"/> or <see cref="Rotation.PortraitFlipped"/>, depending on which way the monitor turns.
/// </param>
public sealed record Calibration(Vector3 Landscape, Vector3 Portrait, Rotation PortraitAs)
{
    /// <summary>A reading at rest is 1 g; allow for sensor offset and noise.</summary>
    public const float MinRestG = 0.7f, MaxRestG = 1.3f;

    /// <summary>Accepted angle between the two calibration readings. Exactly 90° for an upright monitor, less when it is tilted.</summary>
    public const float MinTurnDeg = 60f, MaxTurnDeg = 120f;

    /// <summary>A reading must be within this angle of a calibrated position to count as that position.</summary>
    public const float SnapDeg = 30f;

    /// <summary>
    /// Below this share of gravity in the turning plane the monitor lies (nearly) flat and its
    /// rotation cannot be told.
    /// </summary>
    public const float MinInPlaneShare = 0.5f;

    public static bool IsAtRest(Vector3 g) => g.Length() is >= MinRestG and <= MaxRestG;

    public static CalibrationCheck Check(Vector3 landscape, Vector3 portrait)
    {
        if (!IsAtRest(landscape) || !IsAtRest(portrait)) return CalibrationCheck.NotAtRest;
        var angle = AngleDeg(landscape, portrait);
        return angle < MinTurnDeg ? CalibrationCheck.TooClose
             : angle > MaxTurnDeg ? CalibrationCheck.TooFar
             : CalibrationCheck.Ok;
    }

    /// <summary>
    /// The screen rotation for a gravity reading, or null when it is between positions or the
    /// monitor lies flat (keep the current rotation then).
    /// </summary>
    /// <remarks>
    /// The two calibration readings span the plane the monitor turns in. The reading is projected
    /// onto it and its angle measured from landscape towards portrait: about 0° is landscape,
    /// 90° the calibrated portrait, 180° landscape upside down and 270° the other portrait.
    /// </remarks>
    public Rotation? Classify(Vector3 gravity)
    {
        var length = gravity.Length();
        if (length < 1e-3f) return null;

        var e0 = Vector3.Normalize(Landscape);
        var e1 = Vector3.Normalize(Portrait - Vector3.Dot(Portrait, e0) * e0);
        var a = Vector3.Dot(gravity, e0);
        var b = Vector3.Dot(gravity, e1);
        if (MathF.Sqrt(a * a + b * b) < MinInPlaneShare * length) return null;

        var angle = MathF.Atan2(b, a) * 180f / MathF.PI;
        if (angle < 0) angle += 360f;
        var sector = (int)MathF.Round(angle / 90f);
        if (MathF.Abs(angle - sector * 90f) > SnapDeg) return null;

        return (sector % 4) switch
        {
            0 => Rotation.Landscape,
            1 => PortraitAs,
            2 => Rotation.LandscapeFlipped,
            _ => PortraitAs == Rotation.Portrait ? Rotation.PortraitFlipped : Rotation.Portrait,
        };
    }

    public static float AngleDeg(Vector3 a, Vector3 b)
    {
        var la = a.Length();
        var lb = b.Length();
        if (la < 1e-6f || lb < 1e-6f) return 0;
        return MathF.Acos(Math.Clamp(Vector3.Dot(a, b) / (la * lb), -1f, 1f)) * 180f / MathF.PI;
    }
}
