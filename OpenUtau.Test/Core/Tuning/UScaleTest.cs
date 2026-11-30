using System.Linq;
using Xunit;

namespace OpenUtau.Core.Tuning {
    public class UScaleTest {
        [Fact]
        public void TwelveEdoMajorPatternIsExact() {
            var scale = new UScale {
                id = "major",
                name = "Major",
                divisions = 12,
                degrees = new[] { 0, 2, 4, 5, 7, 9, 11 },
                defaultTonic = 3,
            };
            Assert.True(scale.IsValid);
            Assert.Equal(new[] { 2, 2, 1, 2, 2, 2, 1 }, scale.ScaleIntervals());
            Assert.Equal(12, UScale.IntervalTotal(scale.ScaleIntervals()));
        }

        [Fact]
        public void TwelveEdoNaturalMinorPatternIsExact() {
            var scale = new UScale {
                id = "minor",
                name = "Natural Minor",
                divisions = 12,
                degrees = new[] { 0, 2, 3, 5, 7, 8, 10 },
            };
            Assert.Equal(new[] { 2, 1, 2, 2, 1, 2, 2 }, scale.ScaleIntervals());
        }

        [Fact]
        public void ParseIntervalPatternBuildsDegrees() {
            var result = UScale.ParseIntervalPattern("2 2 1 2 2 2 1", 12);
            Assert.True(result.IsValid);
            Assert.Equal(new[] { 0, 2, 4, 5, 7, 9, 11 }, result.Degrees);
            Assert.Equal(12, result.Total);
        }

        [Fact]
        public void ParseIntervalPatternRejectsWrongTotal() {
            var result = UScale.ParseIntervalPattern("2 2 2", 12);
            Assert.False(result.IsValid);
            Assert.NotEmpty(result.Issues);
        }

        [Fact]
        public void MembershipWorksAcrossPeriodsAndTransposition() {
            var scale = new UScale {
                id = "uranian-diatonic",
                name = "Uranian Diatonic",
                divisions = 17,
                degrees = new[] { 0, 3, 5, 8, 10, 13, 15 },
                defaultTonic = 0,
            };
            Assert.True(scale.Contains(0, 0));
            Assert.True(scale.Contains(3, 0));
            Assert.False(scale.Contains(1, 0));
            Assert.True(scale.Contains(20, 0)); // 20 mod 17 = 3
            Assert.True(scale.Contains(-14, 0)); // -14 mod 17 = 3

            // Transpose tonic by one degree: membership shifts with the pattern.
            Assert.True(scale.Contains(1, 1));
            Assert.True(scale.Contains(4, 1));
            Assert.False(scale.Contains(0, 1));
        }

        [Fact]
        public void NormalizeRemovesDuplicatesAndSorts() {
            var degrees = UScale.NormalizeDegrees(new[] { 5, 2, 5, 9, -1, 17 }, 17);
            Assert.Equal(new[] { 2, 5, 9 }, degrees);
        }
    }
}
