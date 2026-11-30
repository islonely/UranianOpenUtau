using System;
using OpenUtau.Core.Tuning;
using Xunit;

namespace OpenUtau.Core.Tuning {
    public class UTuningConfigTest {
        [Fact]
        public void TwelveEdoHasOneHundredCentsPerStep() {
            var tuning = UTuningConfig.CreateStandardTwelveEdo();
            Assert.Equal(100.0, tuning.StepCents(), 9);
            Assert.Equal(1200.0, tuning.PeriodCents(), 9);
            Assert.True(tuning.IsStandardTwelveEdo);
        }

        [Fact]
        public void SeventeenEdtHasExpectedStepAndExactTritave() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            Assert.Equal(111.8797, tuning.StepCents(), 4);
            Assert.Equal(3.0, tuning.PeriodRatio(), 12);
            Assert.Equal(3.0, tuning.FrequencyForStep(17) / tuning.FrequencyForStep(0), 12);
            Assert.Equal(3.0, tuning.FrequencyForPitch(1, 0) / tuning.FrequencyForPitch(0, 0), 12);
        }

        [Fact]
        public void SeventeenEdoHasExpectedStep() {
            var tuning = new UTuningConfig {
                id = "17-edo",
                name = "17-EDO",
                divisions = 17,
                mode = UTuningMode.Period,
                periodRatio = 2.0,
            };
            Assert.Equal(70.5882, tuning.StepCents(), 4);
        }

        [Fact]
        public void StepModeTwentySevenByOneHundredHas2700CentPeriod() {
            var tuning = new UTuningConfig {
                id = "27-100c",
                name = "27 x 100c",
                divisions = 27,
                mode = UTuningMode.Step,
                periodRatio = null,
                stepCents = 100.0,
            };
            Assert.Equal(100.0, tuning.StepCents(), 9);
            Assert.Equal(2700.0, tuning.PeriodCents(), 9);
            Assert.Equal(Math.Pow(2, 2700.0 / 1200.0), tuning.PeriodRatio(), 12);
        }

        [Fact]
        public void SemitoneAndStepRoundTripForSeventeenEdt() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            for (int step = -50; step <= 50; step++) {
                double semitone = tuning.SemitoneForStep(step);
                Assert.Equal(step, tuning.StepForSemitone(semitone), 9);
            }
        }

        [Fact]
        public void TwoHundredTwentyEightHertzIsContinuousNotRounded() {
            double frequency = 228.0;
            double semitone = 69.0 + 12.0 * Math.Log2(frequency / 440.0);
            var tuning = UTuningConfig.CreateSeventeenEdt();

            double step = tuning.StepForSemitone(semitone);
            double roundTrip = tuning.FrequencyForStep(step);

            Assert.Equal(228.0, roundTrip, 9);
            Assert.Equal(58, tuning.MidiForStep(step));
            Assert.Equal(-38.1636, tuning.DetuneCentsForStep(step), 3);
            Assert.NotEqual(233.0819, roundTrip, 3);
        }

        [Fact]
        public void SignatureTracksTuningMathNotName() {
            var a = UTuningConfig.CreateSeventeenEdt();
            var b = UTuningConfig.CreateSeventeenEdt();
            b.name = "Renamed";
            b.colorSeed = 0.9;
            Assert.Equal(a.Signature(), b.Signature());

            b.periodRatio = 3.0000001;
            Assert.NotEqual(a.Signature(), b.Signature());
        }

        [Fact]
        public void SplitStepHandlesNegativeSteps() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var (period, pitchIndex) = tuning.SplitStep(-1);
            Assert.Equal(-1, period);
            Assert.Equal(16, pitchIndex);
            Assert.Equal(-1, tuning.CombineStep(period, pitchIndex));
        }

        [Fact]
        public void ValidationRejectsInvalidSettings() {
            var tuning = new UTuningConfig {
                divisions = 1,
                periodRatio = 1.0,
                referenceFrequency = 0,
            };
            var issues = tuning.Validate();
            Assert.NotEmpty(issues);
        }
    }
}
