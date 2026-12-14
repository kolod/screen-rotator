namespace ScreenRotator.Core;

/// <summary>Screen rotation in degrees, as Windows names it (DMDO_DEFAULT, DMDO_90, ...).</summary>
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

    public static string ToDisplayString(this Rotation rotation) => rotation switch
    {
        Rotation.Landscape => "Landscape",
        Rotation.Portrait => "Portrait",
        Rotation.LandscapeFlipped => "Landscape (flipped)",
        Rotation.PortraitFlipped => "Portrait (flipped)",
        _ => rotation.ToString(),
    };
}
