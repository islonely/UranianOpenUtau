using System;

namespace OpenUtau.Core.Tuning {
    /// <summary>
    /// Maps piano-roll rows to tuning steps and continuous fractional semitones.
    ///
    /// Row 0 is the top (highest) row. For the standard 12-EDO tuning the range
    /// matches OpenUtau's legacy 132-row piano roll; for Uranian tunings the
    /// range is a configurable number of periods centred on the reference.
    /// </summary>
    public sealed class UPitchAxis {
        public const int DefaultRegisterCount = 9;
        public const int TwelveEdoRowCount = 132;
        public const int TwelveEdoTopStep = 62;
        public const int TwelveEdoBottomStep = -69;

        public UTuningConfig Tuning { get; }
        public int RegisterCount { get; }
        public int RowCount { get; }
        public int TopStep { get; }
        public int BottomStep { get; }

        public UPitchAxis(UTuningConfig tuning, int registerCount = DefaultRegisterCount) {
            Tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            if (tuning.divisions < UTuningConfig.MinDivisions) {
                throw new ArgumentException("Tuning divisions are outside the supported range.", nameof(tuning));
            }
            RegisterCount = Math.Max(1, registerCount);
            if (tuning.IsStandardTwelveEdo) {
                // Preserve OpenUtau's conventional 132-row layout exactly.
                TopStep = TwelveEdoTopStep;
                BottomStep = TwelveEdoBottomStep;
            } else {
                int half = RegisterCount / 2;
                int topPeriod = half;
                int bottomPeriod = -(RegisterCount - half - 1);
                TopStep = topPeriod * tuning.divisions + (tuning.divisions - 1);
                BottomStep = bottomPeriod * tuning.divisions;
            }
            RowCount = TopStep - BottomStep + 1;
        }

        public bool IsTwelveEdo => Tuning.IsStandardTwelveEdo;

        public int StepForRow(int row) {
            return TopStep - row;
        }

        public int RowForStep(int step) {
            return TopStep - step;
        }

        public double RowForSemitone(double semitone) {
            return TopStep - Tuning.StepForSemitone(semitone);
        }

        public double SemitoneForRow(double row) {
            return Tuning.SemitoneForStep(TopStep - row);
        }

        public int PitchIndexForRow(int row) {
            return UTuningConfig.Mod(StepForRow(row), Tuning.divisions);
        }

        public int PeriodForRow(int row) {
            return (int)Math.Floor(StepForRow(row) / (double)Tuning.divisions);
        }

        public int PitchNumberForRow(int row) {
            return PitchIndexForRow(row) + 1;
        }

        /// <summary>
        /// Scale-degree number relative to the given tonic: the tonic row is 1,
        /// the next step is 2, and so on. This is the number shown in the
        /// Uranian gutter; it shifts when the project key/tonic changes.
        /// </summary>
        public int DegreeNumberForRow(int row, int tonic) {
            return UTuningConfig.Mod(PitchIndexForRow(row) - tonic, Tuning.divisions) + 1;
        }

        public string LabelForRow(int row) {
            return Tuning.LabelForPitchIndex(PitchIndexForRow(row));
        }

        /// <summary>
        /// Conventional note name for a 12-EDO row, or null for other tunings.
        /// The UI uses this as the primary label in 12-EDO and alpha as secondary.
        /// </summary>
        public string? ConventionalNameForRow(int row) {
            if (!IsTwelveEdo) {
                return null;
            }
            int tone = StepForRow(row) + 69;
            if (tone < 0 || tone > 131) {
                return null;
            }
            return MusicMath.GetToneName(tone);
        }

        public UPitchColor ColorForRow(int row) {
            return UPitchPalette.ForPitch(Tuning.divisions, Tuning.colorSeed, PitchIndexForRow(row));
        }

        public double FrequencyForRow(int row) {
            return Tuning.FrequencyForStep(StepForRow(row));
        }

        public bool ContainsStep(int step) {
            return step >= BottomStep && step <= TopStep;
        }

        public bool ContainsRow(int row) {
            return row >= 0 && row < RowCount;
        }
    }
}
