using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace OpenUtau.Core.Tuning {
    public class UPitchPaletteTest {
        [Fact]
        public void PaletteIsDeterministic() {
            var a = UPitchPalette.GeneratePitchColors(17, 0.37);
            var b = UPitchPalette.GeneratePitchColors(17, 0.37);
            Assert.Equal(a.Select(c => c.Hex), b.Select(c => c.Hex));
        }

        [Fact]
        public void PaletteHasDistinctColoursForSeventeenAndFiftyThree() {
            Assert.Equal(17, UPitchPalette.GeneratePitchColors(17, 0.37).Select(c => c.Hex).Distinct().Count());
            Assert.Equal(53, UPitchPalette.GeneratePitchColors(53, 0.37).Select(c => c.Hex).Distinct().Count());
        }

        [Fact]
        public void TextMeetsWcagAaContrast() {
            foreach (var color in UPitchPalette.GeneratePitchColors(53, 0.37)) {
                double contrast = UPitchPalette.ContrastRatio(
                    color.R, color.G, color.B,
                    color.TextR, color.TextG, color.TextB);
                Assert.True(contrast >= 4.5, $"Contrast {contrast} for {color.Hex}");
            }
        }

        [Fact]
        public void PitchColourRepeatsByPitchIndex() {
            var a = UPitchPalette.ForPitch(17, 0.37, 0);
            var b = UPitchPalette.ForPitch(17, 0.37, 17);
            var c = UPitchPalette.ForPitch(17, 0.37, -17);
            Assert.Equal(a.Hex, b.Hex);
            Assert.Equal(a.Hex, c.Hex);
        }

        [Fact]
        public void ForTuningUsesTuningDivisionsAndSeed() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var colors = UPitchPalette.ForTuning(tuning);
            Assert.Equal(17, colors.Length);
            Assert.Equal(UPitchPalette.ForPitch(17, tuning.colorSeed, 8).Hex, colors[8].Hex);
        }
    }
}
