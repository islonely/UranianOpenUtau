using Xunit;

namespace OpenUtau.Core.Tuning {
    public class UPitchLabelTest {
        [Theory]
        [InlineData(1, "A")]
        [InlineData(2, "B")]
        [InlineData(17, "Q")]
        [InlineData(26, "Z")]
        [InlineData(27, "AA")]
        [InlineData(28, "AB")]
        [InlineData(53, "BA")]
        [InlineData(703, "AAA")]
        public void LabelsMatchBijectiveBase26(int number, string expected) {
            Assert.Equal(expected, UPitchLabel.ForPitchNumber(number));
            Assert.Equal(number, UPitchLabel.NumberFromLabel(expected));
        }

        [Fact]
        public void PitchIndexIsOneBasedLabel() {
            Assert.Equal("A", UPitchLabel.ForPitchIndex(0));
            Assert.Equal("Q", UPitchLabel.ForPitchIndex(16));
            Assert.Equal("AA", UPitchLabel.ForPitchIndex(26));
        }

        [Fact]
        public void LabelsGenerateForAnyDivisionCount() {
            var labels = UPitchLabel.Labels(53);
            Assert.Equal(53, labels.Length);
            Assert.Equal("A", labels[0]);
            Assert.Equal("Z", labels[25]);
            Assert.Equal("AA", labels[26]);
            Assert.Equal("BA", labels[52]);
        }

        [Fact]
        public void InvalidLabelsReturnNull() {
            Assert.Null(UPitchLabel.NumberFromLabel(""));
            Assert.Null(UPitchLabel.NumberFromLabel("A1"));
            Assert.Null(UPitchLabel.NumberFromLabel("!"));
        }
    }
}
