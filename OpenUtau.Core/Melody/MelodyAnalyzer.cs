using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Core.Melody {
    public sealed class SourceMelodyNote {
        public int Index;
        public int Position;
        public int AbsolutePosition;
        public int Duration;
        public int Midi;
        public string Lyric = string.Empty;
        public int Velocity = 100;
        public int SourceTrack;
    }

    public sealed class MelodyKeySection {
        public int StartTick;
        public int EndTick;
        public int TonicPitchClass;
        public bool Minor;
        public double Confidence;

        public string Name => $"{MelodyAnalyzer.PitchNames[UTuningConfig.Mod(TonicPitchClass, 12)]}{(Minor ? "m" : "")}";
        public override string ToString() => $"{Name} @ {StartTick}-{EndTick} ({Confidence:0.00})";
    }

    public sealed class AnalyzedMelodyNote {
        public SourceMelodyNote Source = new SourceMelodyNote();
        public MelodyKeySection Key = new MelodyKeySection();
        public int Degree;
        public string DegreeRole = string.Empty;
        public string FunctionRole = string.Empty;
        public bool IsChromatic;
        public double Confidence;
        public List<string> Flags = new List<string>();
        public bool HasHarmony;
        public string RomanNumeral = string.Empty;
        public string ChordQuality = string.Empty;
        public int ChordRootDegree;

        public string DegreeName => Degree > 0 ? Degree.ToString() : "?";
        public override string ToString() =>
            $"{MelodyAnalyzer.PitchNames[UTuningConfig.Mod(Source.Midi, 12)]} {DegreeName} {DegreeRole}";
    }

    public sealed class MelodyAnalysis {
        public List<SourceMelodyNote> SourceNotes = new List<SourceMelodyNote>();
        public List<MelodyKeySection> KeySections = new List<MelodyKeySection>();
        public List<AnalyzedMelodyNote> AnalyzedNotes = new List<AnalyzedMelodyNote>();
        public List<SourceChord> Chords = new List<SourceChord>();
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Lightweight 12-EDO analysis for the melody lab: key detection (global or
    /// windowed), scale-degree roles and a coarse harmonic-function tag per note.
    /// </summary>
    public static class MelodyAnalyzer {
        public static readonly string[] PitchNames = {
            "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B",
        };

        static readonly int[] MajorOffsets = { 0, 2, 4, 5, 7, 9, 11 };
        static readonly int[] MinorOffsets = { 0, 2, 3, 5, 7, 8, 10 };

        // Krumhansl-Kessler key profiles.
        static readonly double[] MajorProfile = {
            6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88,
        };
        static readonly double[] MinorProfile = {
            6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17,
        };

        public static MelodyAnalysis Analyze(
                UProject sourceProject, UVoicePart part, MelodyImportSettings settings,
                int? keyTonicOverride = null, bool? keyMinorOverride = null,
                IReadOnlyList<MelodyKeySection>? keySectionsOverride = null) {
            var analysis = new MelodyAnalysis();
            int index = 0;
            foreach (var note in part.notes.OrderBy(note => note.position).ThenBy(note => note.tone)) {
                if (IsRest(note.lyric)) {
                    continue;
                }
                analysis.SourceNotes.Add(new SourceMelodyNote {
                    Index = index++,
                    Position = note.position,
                    AbsolutePosition = part.position + note.position,
                    Duration = note.duration,
                    Midi = note.tone,
                    Lyric = note.lyric ?? string.Empty,
                    SourceTrack = part.trackNo,
                });
            }
            if (analysis.SourceNotes.Count == 0) {
                analysis.Warnings.Add("The selected track has no pitched notes.");
                return analysis;
            }

            bool fixedKey = keyTonicOverride.HasValue || settings.KeyMode == MelodyKeyMode.Fixed;
            int fallbackTonic = UTuningConfig.Mod(settings.FixedKeyTonic, 12);
            bool fallbackMinor = settings.FixedKeyMinor;

            if (keySectionsOverride != null && keySectionsOverride.Count > 0) {
                var ordered = keySectionsOverride
                    .OrderBy(section => section.StartTick)
                    .Select(section => new MelodyKeySection {
                        StartTick = Math.Max(0, section.StartTick),
                        EndTick = int.MaxValue,
                        TonicPitchClass = UTuningConfig.Mod(section.TonicPitchClass, 12),
                        Minor = section.Minor,
                        Confidence = section.Confidence,
                    })
                    .ToList();
                for (int i = 0; i < ordered.Count; i++) {
                    ordered[i].EndTick = i + 1 < ordered.Count ? ordered[i + 1].StartTick : int.MaxValue;
                }
                if (ordered[0].StartTick > 0) {
                    ordered.Insert(0, new MelodyKeySection {
                        StartTick = 0,
                        EndTick = ordered[0].StartTick,
                        TonicPitchClass = ordered[0].TonicPitchClass,
                        Minor = ordered[0].Minor,
                        Confidence = ordered[0].Confidence,
                    });
                }
                analysis.KeySections.AddRange(ordered);
            } else if (fixedKey) {
                analysis.KeySections.Add(new MelodyKeySection {
                    StartTick = 0,
                    EndTick = int.MaxValue,
                    TonicPitchClass = UTuningConfig.Mod(keyTonicOverride ?? fallbackTonic, 12),
                    Minor = keyMinorOverride ?? fallbackMinor,
                    Confidence = 1.0,
                });
            } else if (analysis.SourceNotes.Count < 8) {
                var detected = DetectKey(analysis.SourceNotes);
                analysis.KeySections.Add(new MelodyKeySection {
                    StartTick = 0,
                    EndTick = int.MaxValue,
                    TonicPitchClass = detected.TonicPitchClass,
                    Minor = detected.Minor,
                    Confidence = detected.Confidence,
                });
            } else {
                analysis.KeySections.AddRange(DetectSections(sourceProject, analysis.SourceNotes));
            }

            analysis.Chords = MelodyChordAnalyzer.Analyze(
                CollectChordNotes(sourceProject),
                part.position,
                analysis.KeySections,
                Math.Max(5, sourceProject.resolution / 16));

            foreach (var source in analysis.SourceNotes) {
                var analyzed = AnalyzeNote(source, SectionFor(analysis.KeySections, source.Position), settings);
                var chord = analysis.Chords.FirstOrDefault(candidate =>
                    candidate.Quality != "unknown"
                    && source.AbsolutePosition >= candidate.Start
                    && source.AbsolutePosition < candidate.End);
                if (chord != null && !string.IsNullOrEmpty(chord.RomanNumeral)) {
                    analyzed.HasHarmony = true;
                    analyzed.RomanNumeral = chord.RomanNumeral;
                    analyzed.ChordQuality = chord.Quality;
                    analyzed.ChordRootDegree = chord.RootDegree;
                    if (!string.IsNullOrEmpty(chord.FunctionRole)) {
                        analyzed.FunctionRole = chord.FunctionRole;
                    }
                    if (chord.Confidence < 0.75) {
                        analyzed.Flags.Add("uncertain-chord");
                    }
                }
                analysis.AnalyzedNotes.Add(analyzed);
            }
            int chromatic = analysis.AnalyzedNotes.Count(note => note.IsChromatic);
            if (chromatic > 0) {
                analysis.Warnings.Add($"{chromatic} note(s) are outside the detected key and were flagged as chromatic.");
            }
            return analysis;
        }

        static List<SourceMelodyNote> CollectChordNotes(UProject project) {
            var result = new List<SourceMelodyNote>();
            foreach (var voicePart in project.parts.OfType<UVoicePart>()) {
                foreach (var note in voicePart.notes) {
                    if (IsRest(note.lyric)) {
                        continue;
                    }
                    result.Add(new SourceMelodyNote {
                        Position = note.position,
                        AbsolutePosition = voicePart.position + note.position,
                        Duration = note.duration,
                        Midi = note.tone,
                        Lyric = note.lyric ?? string.Empty,
                        SourceTrack = voicePart.trackNo,
                    });
                }
            }
            return result;
        }

        static bool IsRest(string? lyric) {
            if (string.IsNullOrWhiteSpace(lyric)) {
                return true;
            }
            string value = lyric.Trim().ToUpperInvariant();
            return value == "R" || value == "-" || value == "SP" || value == "AP";
        }

        public static MelodyKeySection SectionFor(List<MelodyKeySection> sections, int position) {
            if (sections.Count == 0) {
                return new MelodyKeySection { Confidence = 0.0 };
            }
            MelodyKeySection result = sections[0];
            foreach (var section in sections) {
                if (section.StartTick <= position) {
                    result = section;
                } else {
                    break;
                }
            }
            return result;
        }

        static List<MelodyKeySection> DetectSections(UProject project, List<SourceMelodyNote> notes) {
            int resolution = Math.Max(1, project.resolution);
            int window = resolution * 16; // four bars of 4/4
            int start = notes.Min(note => note.Position);
            int end = notes.Max(note => note.Position + note.Duration);
            var sections = new List<MelodyKeySection>();
            MelodyKeySection? previous = null;
            for (int windowStart = start; windowStart < end; windowStart += window) {
                int windowEnd = windowStart + window;
                var inWindow = notes
                    .Where(note => note.Position >= windowStart && note.Position < windowEnd)
                    .ToList();
                MelodyKeySection current;
                if (inWindow.Count < 3 && previous != null) {
                    current = new MelodyKeySection {
                        StartTick = windowStart,
                        EndTick = windowEnd,
                        TonicPitchClass = previous.TonicPitchClass,
                        Minor = previous.Minor,
                        Confidence = previous.Confidence,
                    };
                } else {
                    var detected = DetectKey(inWindow);
                    bool keepPrevious = previous != null
                        && (detected.Confidence < 0.55
                            || (detected.TonicPitchClass == previous.TonicPitchClass && detected.Minor == previous.Minor));
                    current = new MelodyKeySection {
                        StartTick = windowStart,
                        EndTick = windowEnd,
                        TonicPitchClass = keepPrevious ? previous!.TonicPitchClass : detected.TonicPitchClass,
                        Minor = keepPrevious ? previous!.Minor : detected.Minor,
                        Confidence = keepPrevious ? previous!.Confidence : detected.Confidence,
                    };
                }
                if (previous != null && sections.Count > 0
                        && sections[^1].TonicPitchClass == current.TonicPitchClass
                        && sections[^1].Minor == current.Minor) {
                    sections[^1].EndTick = current.EndTick;
                } else {
                    sections.Add(current);
                }
                previous = current;
            }
            if (sections.Count == 0) {
                var detected = DetectKey(notes);
                sections.Add(new MelodyKeySection {
                    StartTick = 0,
                    EndTick = int.MaxValue,
                    TonicPitchClass = detected.TonicPitchClass,
                    Minor = detected.Minor,
                    Confidence = detected.Confidence,
                });
            } else {
                sections[^1].EndTick = int.MaxValue;
            }
            return sections;
        }

        public static MelodyKeySection DetectKey(IReadOnlyList<SourceMelodyNote> notes) {
            var histogram = new double[12];
            foreach (var note in notes) {
                histogram[UTuningConfig.Mod(note.Midi, 12)] += Math.Max(1, note.Duration);
            }
            if (histogram.All(value => value == 0.0)) {
                return new MelodyKeySection { Confidence = 0.0 };
            }
            double best = double.NegativeInfinity;
            int bestTonic = 0;
            bool bestMinor = false;
            for (int tonic = 0; tonic < 12; tonic++) {
                double major = Correlation(histogram, tonic, MajorProfile);
                double minor = Correlation(histogram, tonic, MinorProfile);
                if (major > best) {
                    best = major;
                    bestTonic = tonic;
                    bestMinor = false;
                }
                if (minor > best) {
                    best = minor;
                    bestTonic = tonic;
                    bestMinor = true;
                }
            }
            return new MelodyKeySection {
                StartTick = 0,
                EndTick = int.MaxValue,
                TonicPitchClass = bestTonic,
                Minor = bestMinor,
                Confidence = Math.Clamp(best, 0.0, 1.0),
            };
        }

        static double Correlation(double[] histogram, int tonic, double[] profile) {
            double[] h = new double[12];
            for (int i = 0; i < 12; i++) {
                h[i] = histogram[UTuningConfig.Mod(i + tonic, 12)];
            }
            double meanH = h.Average();
            double meanP = profile.Average();
            double numerator = 0;
            double denomH = 0;
            double denomP = 0;
            for (int i = 0; i < 12; i++) {
                double dh = h[i] - meanH;
                double dp = profile[i] - meanP;
                numerator += dh * dp;
                denomH += dh * dh;
                denomP += dp * dp;
            }
            if (denomH <= 1e-12 || denomP <= 1e-12) {
                return 0;
            }
            return numerator / Math.Sqrt(denomH * denomP);
        }

        static AnalyzedMelodyNote AnalyzeNote(
                SourceMelodyNote source, MelodyKeySection key, MelodyImportSettings settings) {
            var result = new AnalyzedMelodyNote {
                Source = source,
                Key = key,
                Confidence = key.Confidence,
            };
            int[] offsets = key.Minor ? MinorOffsets : MajorOffsets;
            int pitchClass = UTuningConfig.Mod(source.Midi - key.TonicPitchClass, 12);
            int index = Array.IndexOf(offsets, pitchClass);
            if (index < 0) {
                if (settings.Chromatic == MelodyFallbackPolicy.Skip) {
                    result.Flags.Add("chromatic-skip");
                    return result;
                }
                int best = 0;
                int bestDistance = int.MaxValue;
                for (int i = 0; i < offsets.Length; i++) {
                    int distance = CircularDistance(pitchClass, offsets[i]);
                    if (distance < bestDistance) {
                        bestDistance = distance;
                        best = i;
                    }
                }
                index = best;
                result.IsChromatic = true;
                result.Flags.Add("chromatic");
            }
            result.Degree = index + 1;
            result.DegreeRole = UScaleRoleIds.ForOrdinal(index);
            result.FunctionRole = UScaleRoleIds.FunctionForDegreeRole(result.DegreeRole);
            if (key.Confidence * 100.0 < settings.LowConfidenceThreshold) {
                result.Flags.Add("low-confidence");
            }
            return result;
        }

        static int CircularDistance(int a, int b) {
            int distance = Math.Abs(a - b) % 12;
            return Math.Min(distance, 12 - distance);
        }
    }
}
