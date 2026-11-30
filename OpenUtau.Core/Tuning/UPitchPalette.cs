using System;
using System.Collections.Concurrent;
using System.Globalization;

namespace OpenUtau.Core.Tuning {
    /// <summary>
    /// An 8-bit sRGB pitch colour with a readable text colour.
    /// </summary>
    public readonly record struct UPitchColor(
        byte R, byte G, byte B,
        byte TextR, byte TextG, byte TextB) {
        public string Hex => $"#{R:X2}{G:X2}{B:X2}";
        public string TextHex => $"#{TextR:X2}{TextG:X2}{TextB:X2}";
    }

    /// <summary>
    /// Deterministic pitch colours generated in OKLCH.
    ///
    /// A pitch identity's colour depends only on the division count, colour seed,
    /// and pitch index. It never depends on the note, register, or theme.
    /// </summary>
    public static class UPitchPalette {
        const double DefaultHueOffset = 8.0;
        const double DefaultLightness = 0.7;
        const double DefaultChroma = 0.14;
        const double DarkTextR = 0x11, DarkTextG = 0x13, DarkTextB = 0x18;
        const double LightTextR = 0xF7, LightTextG = 0xF8, LightTextB = 0xFA;

        static readonly double[] LightnessBands = { 0.70, 0.58, 0.80, 0.65 };
        static readonly double[] ChromaBands = { 0.13, 0.17, 0.09, 0.15 };

        static readonly ConcurrentDictionary<string, UPitchColor[]> Cache = new();

        public static UPitchColor[] ForTuning(UTuningConfig tuning) {
            return GeneratePitchColors(tuning.divisions, tuning.colorSeed);
        }

        public static UPitchColor ForPitch(int divisions, double colorSeed, int pitchIndex) {
            var colors = Generated(divisions, colorSeed);
            return colors[UTuningConfig.Mod(pitchIndex, divisions)];
        }

        public static UPitchColor[] GeneratePitchColors(int divisions, double colorSeed) {
            if (divisions < 1) {
                throw new ArgumentOutOfRangeException(nameof(divisions));
            }
            var colors = new UPitchColor[divisions];
            bool dense = divisions > 20;
            double goldenOffset = (colorSeed * 360.0 * 0.38196601125) % 360.0;
            for (int pitchIndex = 0; pitchIndex < divisions; pitchIndex++) {
                double hue = (goldenOffset + DefaultHueOffset + pitchIndex * 360.0 / divisions) % 360.0;
                int band = dense ? pitchIndex % LightnessBands.Length : 0;
                double lightness = dense ? LightnessBands[band] : DefaultLightness;
                double chroma = dense ? ChromaBands[band] : DefaultChroma;
                var (r, g, b) = OklchToRgb(lightness, chroma, hue);
                var (tr, tg, tb) = ReadableTextColor(r, g, b);
                int guard = 0;
                while (ContrastRatio(r, g, b, tr, tg, tb) < 4.5 && guard < 40) {
                    lightness = Math.Clamp(
                        lightness + (IsDarkText(tr, tg, tb) ? 0.01 : -0.01),
                        0.3, 0.95);
                    (r, g, b) = OklchToRgb(lightness, chroma, hue);
                    (tr, tg, tb) = ReadableTextColor(r, g, b);
                    guard++;
                }
                colors[pitchIndex] = new UPitchColor(r, g, b, tr, tg, tb);
            }
            return colors;
        }

        public static (byte r, byte g, byte b) OklchToRgb(double l, double c, double h) {
            double hRad = h * Math.PI / 180.0;
            double a = c * Math.Cos(hRad);
            double bComponent = c * Math.Sin(hRad);

            double lPrime = l + 0.3963377774 * a + 0.2158037573 * bComponent;
            double mPrime = l - 0.1055613458 * a - 0.0638541728 * bComponent;
            double sPrime = l - 0.0894841775 * a - 1.291485548 * bComponent;

            double l3 = lPrime * lPrime * lPrime;
            double m3 = mPrime * mPrime * mPrime;
            double s3 = sPrime * sPrime * sPrime;

            double red = 4.0767416621 * l3 - 3.3077115913 * m3 + 0.2309699292 * s3;
            double green = -1.2684380046 * l3 + 2.6097574011 * m3 - 0.3413193965 * s3;
            double blue = -0.0041960863 * l3 - 0.7034186147 * m3 + 1.707614701 * s3;

            return (
                (byte)Math.Round(Clamp01(LinearToSrgb(Clamp01(red))) * 255.0),
                (byte)Math.Round(Clamp01(LinearToSrgb(Clamp01(green))) * 255.0),
                (byte)Math.Round(Clamp01(LinearToSrgb(Clamp01(blue))) * 255.0));
        }

        public static (byte r, byte g, byte b) ReadableTextColor(byte r, byte g, byte b) {
            var dark = (r: (byte)DarkTextR, g: (byte)DarkTextG, b: (byte)DarkTextB);
            var light = (r: (byte)LightTextR, g: (byte)LightTextG, b: (byte)LightTextB);
            return ContrastRatio(r, g, b, dark.r, dark.g, dark.b)
                >= ContrastRatio(r, g, b, light.r, light.g, light.b)
                ? dark
                : light;
        }

        public static double ContrastRatio(byte r1, byte g1, byte b1, byte r2, byte g2, byte b2) {
            double l1 = RelativeLuminance(r1, g1, b1);
            double l2 = RelativeLuminance(r2, g2, b2);
            double lighter = Math.Max(l1, l2);
            double darker = Math.Min(l1, l2);
            return (lighter + 0.05) / (darker + 0.05);
        }

        public static double RelativeLuminance(byte r, byte g, byte b) {
            return 0.2126 * SrgbToLinear(r / 255.0)
                + 0.7152 * SrgbToLinear(g / 255.0)
                + 0.0722 * SrgbToLinear(b / 255.0);
        }

        static UPitchColor[] Generated(int divisions, double colorSeed) {
            string key = divisions.ToString(CultureInfo.InvariantCulture)
                + ":"
                + colorSeed.ToString("R", CultureInfo.InvariantCulture);
            return Cache.GetOrAdd(key, _ => GeneratePitchColors(divisions, colorSeed));
        }

        static bool IsDarkText(byte r, byte g, byte b) {
            return r == (byte)DarkTextR && g == (byte)DarkTextG && b == (byte)DarkTextB;
        }

        static double Clamp01(double value) {
            return Math.Min(1.0, Math.Max(0.0, value));
        }

        static double LinearToSrgb(double value) {
            return value <= 0.0031308
                ? 12.92 * value
                : 1.055 * Math.Pow(value, 1.0 / 2.4) - 0.055;
        }

        static double SrgbToLinear(double value) {
            return value <= 0.04045
                ? value / 12.92
                : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }
}
