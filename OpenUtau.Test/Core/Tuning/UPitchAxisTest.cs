using System;
using Xunit;

namespace OpenUtau.Core.Tuning {
    public class UPitchAxisTest {
        [Fact]
        public void SeventeenEdtHasNinePeriodsCentredOnReference() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var axis = new UPitchAxis(tuning);
            Assert.Equal(9, axis.RegisterCount);
            Assert.Equal(153, axis.RowCount);
            Assert.Equal(84, axis.TopStep);
            Assert.Equal(-68, axis.BottomStep);
            Assert.Equal(0, axis.StepForRow(84));
            Assert.Equal("A", axis.LabelForRow(84));
            Assert.Equal("Q", axis.LabelForRow(0));
        }

        [Fact]
        public void StandardTwelveEdoPreservesLegacyRowsAndNames() {
            var tuning = UTuningConfig.CreateStandardTwelveEdo();
            var axis = new UPitchAxis(tuning);
            Assert.Equal(132, axis.RowCount);
            Assert.Equal(62, axis.TopStep);
            Assert.Equal(-69, axis.BottomStep);
            Assert.Equal("B9", axis.ConventionalNameForRow(0));
            Assert.Equal("C-1", axis.ConventionalNameForRow(131));
            Assert.Null(new UPitchAxis(UTuningConfig.CreateSeventeenEdt()).ConventionalNameForRow(0));
        }

        [Fact]
        public void SemitoneRoundTripsThroughRows() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var axis = new UPitchAxis(tuning);
            for (int row = 0; row < axis.RowCount; row++) {
                double semitone = axis.SemitoneForRow(row);
                Assert.Equal(row, axis.RowForSemitone(semitone), 9);
            }
        }

        [Fact]
        public void DegreeNumbersShiftWithTonic() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var axis = new UPitchAxis(tuning);
            int tonicRow = axis.RowForStep(0);
            int thirdRow = axis.RowForStep(3);

            Assert.Equal(1, axis.DegreeNumberForRow(tonicRow, 0));
            Assert.Equal(4, axis.DegreeNumberForRow(thirdRow, 0));
            Assert.Equal(1, axis.DegreeNumberForRow(thirdRow, 3));
            Assert.Equal(15, axis.DegreeNumberForRow(tonicRow, 3));
        }

        [Fact]
        public void FrequencyOfRowIsExactTuningFrequency() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var axis = new UPitchAxis(tuning);
            int row = axis.RowForStep(8);
            double frequency = axis.FrequencyForRow(row);
            Assert.Equal(tuning.FrequencyForStep(8), frequency, 12);
            Assert.Equal(737.87, frequency, 1);
        }
    }
}
