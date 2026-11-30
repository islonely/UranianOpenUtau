using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace OpenUtau.Core.Tuning {
    /// <summary>
    /// A configurable equal-division tuning.
    ///
    /// The authoritative parameter is selected by <see cref="mode"/>: either a
    /// period ratio or a cents-per-step value. The other is derived and is never
    /// reconstructed from a rounded display value.
    ///
    /// Pitch identity is a continuous step index:
    ///   step = period * divisions + pitchIndex
    /// and the sounding pitch is a continuous fractional semitone:
    ///   semitone = 69 + 12 * log2(frequency / 440)
    /// It is never rounded to a 12-EDO note for rendering.
    /// </summary>
    public sealed class UTuningConfig {
        public const int MinDivisions = 2;
        public const int MaxDivisions = 128;
        public const int SchemaVersion = 1;
        public const string TwelveEdoId = "tuning-12-edo";
        public const string SeventeenEdtId = "tuning-17-edt";

        public string id = TwelveEdoId;
        public string name = "12-EDO";
        public int divisions = 12;
        public UTuningMode mode = UTuningMode.Period;
        public double? periodRatio = 2.0;
        public double? stepCents = null;
        public int referencePitchIndex = 0;
        public int referencePeriod = 0;
        public double referenceFrequency = 440.0;
        public string labeling = "alpha";
        public double colorSeed = 0.37;
        public int version = SchemaVersion;

        /// <summary>A fresh standard 12-EDO configuration (A = 0 at 440 Hz).</summary>
        public static UTuningConfig CreateStandardTwelveEdo() {
            return new UTuningConfig();
        }

        /// <summary>A fresh 17-EDT configuration (the Uranian default).</summary>
        public static UTuningConfig CreateSeventeenEdt() {
            return new UTuningConfig {
                id = SeventeenEdtId,
                name = "17-EDT",
                divisions = 17,
                mode = UTuningMode.Period,
                periodRatio = 3.0,
                stepCents = null,
                referencePitchIndex = 0,
                referencePeriod = 0,
                referenceFrequency = 440.0,
                labeling = "alpha",
                colorSeed = 0.37,
                version = SchemaVersion,
            };
        }

        public bool IsStandardTwelveEdo =>
            divisions == 12
            && mode == UTuningMode.Period
            && periodRatio.HasValue
            && Math.Abs(periodRatio.Value - 2.0) < 1e-9
            && referencePitchIndex == 0
            && referencePeriod == 0
            && Math.Abs(referenceFrequency - 440.0) < 1e-9;

        public List<string> Validate() {
            var issues = new List<string>();
            if (divisions < MinDivisions || divisions > MaxDivisions) {
                issues.Add($"Divisions must be an integer between {MinDivisions} and {MaxDivisions}.");
            }
            if (mode == UTuningMode.Period) {
                if (!periodRatio.HasValue || !IsFinite(periodRatio.Value) || periodRatio.Value <= 1.0) {
                    issues.Add("Period ratio must be greater than 1.");
                }
            } else {
                if (!stepCents.HasValue || !IsFinite(stepCents.Value) || stepCents.Value <= 0.0) {
                    issues.Add("Step size must be greater than 0 cents.");
                }
            }
            if (!IsFinite(referenceFrequency) || referenceFrequency <= 0.0) {
                issues.Add("Reference frequency must be greater than 0 Hz.");
            }
            if (referencePitchIndex < 0 || referencePitchIndex >= divisions) {
                issues.Add("Reference pitch must be a valid pitch index.");
            }
            if (!string.IsNullOrEmpty(labeling) && labeling != "alpha") {
                issues.Add("Only the alpha labeling scheme is supported.");
            }
            return issues;
        }

        [JsonIgnore] public bool IsValid => Validate().Count == 0;

        /// <summary>Cents between adjacent steps.</summary>
        public double StepCents() {
            if (mode == UTuningMode.Step) {
                if (!stepCents.HasValue) {
                    throw new InvalidOperationException("Step-mode tuning is missing stepCents.");
                }
                return stepCents.Value;
            }
            if (!periodRatio.HasValue) {
                throw new InvalidOperationException("Period-mode tuning is missing periodRatio.");
            }
            return 1200.0 * Math.Log2(periodRatio.Value) / divisions;
        }

        /// <summary>Frequency ratio of one full period.</summary>
        public double PeriodRatio() {
            if (mode == UTuningMode.Period) {
                if (!periodRatio.HasValue) {
                    throw new InvalidOperationException("Period-mode tuning is missing periodRatio.");
                }
                return periodRatio.Value;
            }
            if (!stepCents.HasValue) {
                throw new InvalidOperationException("Step-mode tuning is missing stepCents.");
            }
            return Math.Pow(2.0, divisions * stepCents.Value / 1200.0);
        }

        public double PeriodCents() {
            return StepCents() * divisions;
        }

        public int ReferenceStepIndex() {
            return referencePeriod * divisions + referencePitchIndex;
        }

        /// <summary>Frequency of a (possibly fractional) step index.</summary>
        public double FrequencyForStep(double step) {
            int referenceStep = ReferenceStepIndex();
            double offset = step - referenceStep;
            double ratio;
            if (mode == UTuningMode.Period) {
                if (!periodRatio.HasValue) {
                    throw new InvalidOperationException("Period-mode tuning is missing periodRatio.");
                }
                ratio = Math.Pow(periodRatio.Value, offset / divisions);
            } else {
                if (!stepCents.HasValue) {
                    throw new InvalidOperationException("Step-mode tuning is missing stepCents.");
                }
                ratio = Math.Pow(2.0, offset * stepCents.Value / 1200.0);
            }
            return referenceFrequency * ratio;
        }

        public double FrequencyForPitch(int period, int pitchIndex) {
            return FrequencyForStep(CombineStep(period, pitchIndex));
        }

        /// <summary>
        /// Continuous fractional MIDI semitone for a step. This is a log-frequency
        /// coordinate, not a rounded 12-EDO note.
        /// </summary>
        public double SemitoneForStep(double step) {
            double referenceSemitone = SemitoneForFrequency(referenceFrequency);
            return referenceSemitone + (step - ReferenceStepIndex()) * StepCents() / 100.0;
        }

        /// <summary>Inverse of <see cref="SemitoneForStep"/>.</summary>
        public double StepForSemitone(double semitone) {
            double referenceSemitone = SemitoneForFrequency(referenceFrequency);
            return ReferenceStepIndex() + (semitone - referenceSemitone) * 100.0 / StepCents();
        }

        public int NearestStepForSemitone(double semitone) {
            return (int)Math.Round(StepForSemitone(semitone), MidpointRounding.AwayFromZero);
        }

        /// <summary>Nearest integer MIDI note; for sample/model selection only.</summary>
        public int MidiForStep(double step) {
            return (int)Math.Round(SemitoneForStep(step), MidpointRounding.AwayFromZero);
        }

        /// <summary>Cents between the step and its nearest integer MIDI note.</summary>
        public double DetuneCentsForStep(double step) {
            double semitone = SemitoneForStep(step);
            return (semitone - Math.Round(semitone, MidpointRounding.AwayFromZero)) * 100.0;
        }

        public (int period, int pitchIndex) SplitStep(int step) {
            int period = (int)Math.Floor(step / (double)divisions);
            int pitchIndex = Mod(step, divisions);
            return (period, pitchIndex);
        }

        public int CombineStep(int period, int pitchIndex) {
            return period * divisions + pitchIndex;
        }

        public string LabelForPitchIndex(int pitchIndex) {
            return UPitchLabel.ForPitchIndex(Mod(pitchIndex, divisions));
        }

        public string LabelForStep(int step) {
            var (_, pitchIndex) = SplitStep(step);
            return UPitchLabel.ForPitchIndex(pitchIndex);
        }

        /// <summary>
        /// Stable fingerprint of the tuning math. Name, colour seed and labeling
        /// are excluded so renaming/recolouring does not invalidate note provenance.
        /// </summary>
        public string Signature() {
            string canonical = string.Create(CultureInfo.InvariantCulture,
                $"{version}|{divisions}|{(int)mode}|{periodRatio?.ToString("R", CultureInfo.InvariantCulture) ?? "null"}|{stepCents?.ToString("R", CultureInfo.InvariantCulture) ?? "null"}|{referencePitchIndex}|{referencePeriod}|{referenceFrequency.ToString("R", CultureInfo.InvariantCulture)}");
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        public UTuningConfig Clone() {
            return new UTuningConfig {
                id = id,
                name = name,
                divisions = divisions,
                mode = mode,
                periodRatio = periodRatio,
                stepCents = stepCents,
                referencePitchIndex = referencePitchIndex,
                referencePeriod = referencePeriod,
                referenceFrequency = referenceFrequency,
                labeling = labeling,
                colorSeed = colorSeed,
                version = version,
            };
        }

        public override string ToString() {
            return $"{name} ({divisions} divisions, {StepCents():0.###}¢/step)";
        }

        public static int Mod(int value, int modulus) {
            return ((value % modulus) + modulus) % modulus;
        }

        static bool IsFinite(double value) {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        static double SemitoneForFrequency(double frequency) {
            return 69.0 + 12.0 * Math.Log2(frequency / 440.0);
        }
    }
}
