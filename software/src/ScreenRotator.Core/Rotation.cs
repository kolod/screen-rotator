namespace ScreenRotator.Core;

/// <summary>Screen rotation in degrees, as reported by the device.</summary>
public enum Rotation
{
    Landscape = 0,
    Portrait = 90,
    LandscapeFlipped = 180,
    PortraitFlipped = 270,
}

public static class RotationExtensions
{
    public static bool IsPortrait(this Rotation rotation) =>
        rotation is Rotation.Portrait or Rotation.PortraitFlipped;

    public static bool TryFromDegrees(int degrees, out Rotation rotation)
    {
        rotation = (Rotation)degrees;
        return degrees is 0 or 90 or 180 or 270;
    }

    public static string ToDisplayString(this Rotation rotation) => rotation switch
    {
        Rotation.Landscape => "Landscape",
        Rotation.Portrait => "Portrait",
        Rotation.LandscapeFlipped => "Landscape (flipped)",
        Rotation.PortraitFlipped => "Portrait (flipped)",
        _ => rotation.ToString(),
    };
}
