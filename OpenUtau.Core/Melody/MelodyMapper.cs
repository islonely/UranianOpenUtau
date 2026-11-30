using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Util;

namespace OpenUtau.Core.Melody {
    public sealed class MappedMelodyNote {
        public AnalyzedMelodyNote Analyzed = new AnalyzedMelodyNote();
        public bool Skipped;
        public int Step;
        public int Period;
        public int PitchIndex;
        public double Frequency;
        public string TargetDegreeRole = string.Empty;
        public List<string> Flags = new List<string>();
        public double Confidence;
        public SourceMelodyNote Source => Analyzed.Source;
    }

    public sealed class MelodyMappingResult {
        public UTuningSystem? System;
        public UScale? Scale;
        public int TonicPitchIndex;
        public List<MappedMelodyNote> Notes = new List<MappedMelodyNote>();
        public List<string> Warnings = new List<string>();
        public int SkippedCount => Notes.Count(note => note.Skipped);
        public int FlaggedCount => Notes.Count(note => note.Flags.Count > 0);
    }

    /// <summary>
    /// Realizes analyzed 12-EDO roles in a target tuning. The role/degree picks
    /// the candidate pitch classes; register is chosen by policy (default:
    /// nearest to the source frequency); melodic direction only breaks ties.
    /// </summary>
    public static class MelodyMapper {
        public static MelodyMappingResult Map(
                MelodyAnalysis analysis, UTuningSystem system, UScale scale,
                int tonicPitchIndex, MelodyImportSettings settings) {
            var result = new MelodyMappingResult {
                System = system,
                Scale = scale,
                TonicPitchIndex = UTuningConfig.Mod(tonicPitchIndex, system.config.divisions),
            };
            if (scale.degrees.Length == 0) {
                result.Warnings.Add("The target scale has no degrees.");
                return result;
            }

            var roleDegrees = BuildRoleDegrees(scale);
            var ordinalDegrees = scale.degrees;
            var tuning = system.config;

            int? previousTargetStep = null;
            int? previousSourceMidi = null;
            int anchorSourceMidi = analysis.AnalyzedNotes.FirstOrDefault()?.Source.Midi ?? 60;
            int? anchorTargetPeriod = null;

            foreach (var analyzed in analysis.AnalyzedNotes) {
                var mapped = new MappedMelodyNote { Analyzed = analyzed, Confidence = analyzed.Confidence };
                mapped.Flags.AddRange(analyzed.Flags);
                result.Notes.Add(mapped);

                if (analyzed.Degree <= 0) {
                    mapped.Skipped = true;
                    continue;
                }
                if (analyzed.IsChromatic && settings.Chromatic == MelodyFallbackPolicy.Skip) {
                    mapped.Skipped = true;
                    continue;
                }
                if (analyzed.IsChromatic && settings.Chromatic == MelodyFallbackPolicy.KeepFrequency) {
                    mapped.Flags.Add("chromatic");
                    ChooseNearestTuningStep(mapped, tuning, analyzed.Source, ref previousTargetStep);
                    previousSourceMidi = analyzed.Source.Midi;
                    continue;
                }

                int[] candidates = FindCandidateDegrees(
                    analyzed, settings, roleDegrees, ordinalDegrees, out bool matched);
                if (candidates.Length == 0) {
                    if (settings.UnmatchedRole == MelodyFallbackPolicy.Skip) {
                        mapped.Skipped = true;
                        continue;
                    }
                    mapped.Flags.Add(analyzed.IsChromatic ? "chromatic" : "unmatched-role");
                    if (settings.UnmatchedRole == MelodyFallbackPolicy.KeepFrequency) {
                        ChooseNearestTuningStep(mapped, tuning, analyzed.Source, ref previousTargetStep);
                        previousSourceMidi = analyzed.Source.Midi;
                        continue;
                    }
                    candidates = ordinalDegrees;
                } else if (!matched) {
                    mapped.Flags.Add("unmatched-role");
                }

                double sourceFrequency = MusicMath.ToneToFreq(analyzed.Source.Midi);
                double sourceSemitone = 69.0 + 12.0 * Math.Log2(sourceFrequency / 440.0);

                var options = new List<Candidate>();
                foreach (int degree in candidates.Distinct()) {
                    int absolute = result.TonicPitchIndex + degree;
                    int center = (int)Math.Round((tuning.StepForSemitone(sourceSemitone) - absolute) / tuning.divisions);
                    for (int period = center - 2; period <= center + 2; period++) {
                        int step = period * tuning.divisions + absolute;
                        double frequency = tuning.FrequencyForStep(step);
                        var (splitPeriod, splitIndex) = tuning.SplitStep(step);
                        options.Add(new Candidate {
                            Step = step,
                            Period = splitPeriod,
                            PitchIndex = splitIndex,
                            Frequency = frequency,
                            RelDegree = degree,
                            Distance = Math.Abs(frequency - sourceFrequency),
                        });
                    }
                }
                if (options.Count == 0) {
                    mapped.Skipped = true;
                    continue;
                }

                if (settings.Register == MelodyRegisterPolicy.PeriodToPeriod && previousTargetStep.HasValue) {
                    int sourceOctave = (int)Math.Floor(analyzed.Source.Midi / 12.0);
                    int anchorOctave = (int)Math.Floor(anchorSourceMidi / 12.0);
                    if (!anchorTargetPeriod.HasValue) {
                        anchorTargetPeriod = tuning.SplitStep(previousTargetStep.Value).period;
                    }
                    int desiredPeriod = anchorTargetPeriod.Value + sourceOctave - anchorOctave;
                    var samePeriod = options.Where(option => option.Period == desiredPeriod).ToList();
                    if (samePeriod.Count > 0) {
                        options = samePeriod;
                    } else {
                        mapped.Flags.Add("register-fallback");
                    }
                }

                var direction = Direction(analyzed.Source.Midi, previousSourceMidi);
                var filtered = ApplyDirection(options, settings.Direction, direction, previousTargetStep);
                if (filtered.Count > 0) {
                    options = filtered;
                }

                if (settings.MaxLeapSteps > 0 && previousTargetStep.HasValue) {
                    var withinLeap = options
                        .Where(option => Math.Abs(option.Step - previousTargetStep.Value) <= settings.MaxLeapSteps)
                        .ToList();
                    if (withinLeap.Count > 0) {
                        options = withinLeap;
                    } else {
                        mapped.Flags.Add("max-leap");
                    }
                }

                var chosen = options
                    .OrderBy(option => option.Distance)
                    .ThenBy(option => previousTargetStep.HasValue
                        ? Math.Abs(option.Step - previousTargetStep.Value)
                        : 0)
                    .First();
                mapped.Step = chosen.Step;
                mapped.Period = chosen.Period;
                mapped.PitchIndex = chosen.PitchIndex;
                mapped.Frequency = chosen.Frequency;
                mapped.TargetDegreeRole = scale.PrimaryRoleForDegree(chosen.RelDegree) ?? string.Empty;
                if (anchorTargetPeriod == null) {
                    anchorTargetPeriod = chosen.Period;
                }
                previousTargetStep = chosen.Step;
                previousSourceMidi = analyzed.Source.Midi;
            }

            if (result.SkippedCount > 0) {
                result.Warnings.Add($"{result.SkippedCount} note(s) were skipped by the fallback policy.");
            }
            if (result.FlaggedCount > 0) {
                result.Warnings.Add($"{result.FlaggedCount} note(s) need review.");
            }
            return result;
        }

        static Dictionary<string, List<int>> BuildRoleDegrees(UScale scale) {
            var result = new Dictionary<string, List<int>>();
            if (scale.roles != null) {
                foreach (var role in scale.roles) {
                    if (string.IsNullOrWhiteSpace(role.role)) {
                        continue;
                    }
                    if (!result.TryGetValue(role.role, out var degrees)) {
                        degrees = new List<int>();
                        result[role.role] = degrees;
                    }
                    if (!degrees.Contains(role.degree)) {
                        degrees.Add(role.degree);
                    }
                }
            }
            if (result.Count == 0) {
                for (int i = 0; i < Math.Min(scale.degrees.Length, UScaleRoleIds.DegreeRoles.Length); i++) {
                    string role = UScaleRoleIds.ForOrdinal(i);
                    if (!result.TryGetValue(role, out var degrees)) {
                        degrees = new List<int>();
                        result[role] = degrees;
                    }
                    degrees.Add(scale.degrees[i]);
                }
            }
            return result;
        }

        static int[] FindCandidateDegrees(
                AnalyzedMelodyNote note, MelodyImportSettings settings,
                Dictionary<string, List<int>> roleDegrees, int[] ordinalDegrees, out bool matched) {
            var candidates = new List<int>();
            bool anyMatched = false;
            bool useFunction = settings.RoleLayer == MelodyRoleLayer.DegreeAndFunction
                && !string.IsNullOrEmpty(note.FunctionRole);
            bool ordinalAvailable = note.Degree >= 1 && note.Degree <= ordinalDegrees.Length;

            void AddRole(string role) {
                if (roleDegrees.TryGetValue(role, out var degrees) && degrees.Count > 0) {
                    candidates.AddRange(degrees);
                    anyMatched = true;
                }
            }
            void AddOrdinal() {
                if (ordinalAvailable) {
                    candidates.Add(ordinalDegrees[note.Degree - 1]);
                    anyMatched = true;
                }
            }

            switch (settings.MappingStrategy) {
                case MelodyMappingStrategy.DegreeFirst:
                    AddOrdinal();
                    AddRole(note.DegreeRole);
                    if (useFunction) {
                        AddRole(note.FunctionRole);
                    }
                    break;
                case MelodyMappingStrategy.Hybrid:
                    AddRole(note.DegreeRole);
                    AddOrdinal();
                    if (useFunction) {
                        AddRole(note.FunctionRole);
                    }
                    break;
                default:
                    AddRole(note.DegreeRole);
                    if (useFunction) {
                        AddRole(note.FunctionRole);
                    }
                    AddOrdinal();
                    break;
            }
            matched = anyMatched;
            return candidates.Distinct().ToArray();
        }

        static void ChooseNearestTuningStep(
                MappedMelodyNote mapped, UTuningConfig tuning, SourceMelodyNote source,
                ref int? previousTargetStep) {
            double sourceSemitone = 69.0 + 12.0 * Math.Log2(MusicMath.ToneToFreq(source.Midi) / 440.0);
            int step = tuning.NearestStepForSemitone(sourceSemitone);
            var (period, pitchIndex) = tuning.SplitStep(step);
            mapped.Step = step;
            mapped.Period = period;
            mapped.PitchIndex = pitchIndex;
            mapped.Frequency = tuning.FrequencyForStep(step);
            mapped.Flags.Add("kept-source-frequency");
            previousTargetStep = step;
        }

        static int Direction(int midi, int? previousMidi) {
            if (!previousMidi.HasValue) {
                return 0;
            }
            int difference = midi - previousMidi.Value;
            return Math.Sign(difference);
        }

        static List<Candidate> ApplyDirection(
                List<Candidate> options, MelodyDirectionPolicy policy, int sourceDirection, int? previousStep) {
            if (policy == MelodyDirectionPolicy.Nearest || policy == MelodyDirectionPolicy.Off
                    || !previousStep.HasValue) {
                return options;
            }
            int previous = previousStep.Value;
            switch (policy) {
                case MelodyDirectionPolicy.PreferUp:
                    return options.Where(option => option.Step >= previous).ToList();
                case MelodyDirectionPolicy.PreferDown:
                    return options.Where(option => option.Step <= previous).ToList();
                case MelodyDirectionPolicy.FollowContour:
                    if (sourceDirection == 0) {
                        return options;
                    }
                    return options
                        .Where(option => Math.Sign(option.Step - previous) == sourceDirection)
                        .ToList();
                default:
                    return options;
            }
        }

        sealed class Candidate {
            public int Step;
            public int Period;
            public int PitchIndex;
            public int RelDegree;
            public double Frequency;
            public double Distance;
        }
    }
}
