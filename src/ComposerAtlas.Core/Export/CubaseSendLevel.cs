namespace ComposerAtlas.Core.Export;

public static class CubaseSendLevel
{
    /// <summary>Matches the fader positions that Cubase Pro 15 exports for sends from -60 to 0 dB.</summary>
    public static double FaderValue(double gain) => gain > 0.5 ? 11520 + 14336 * gain : 18688 * Math.Sqrt(2 * gain);
}
