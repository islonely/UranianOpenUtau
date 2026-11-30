using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Tuning;

namespace OpenUtau.Core.Melody {
    public sealed class SourceChord {
        public int Start;
        public int End;
        public List<int> MidiNotes = new List<int>();
        public int RootPitchClass;
        public int BassPitchClass;
        public string Quality = "unknown";
        public string RomanNumeral = string.Empty;
        public string FunctionRole = string.Empty;
        public int RootDegree;
        public double Confidence;

        public override string ToString() => $"{RomanNumeral} {Quality} @ {Start}-{End}";
    }

    /// <summary>
    /// Simple chord/roman-numeral analysis over all source tracks. It groups
    /// near-simultaneous notes, matches major/minor/diminished/augmented and
    /// common seventh/sus templates, and assigns a coarse tonic/subdominant/
    /// dominant function by the chord root's scale degree.
    /// </summary>
    public static class MelodyChordAnalyzer {
        sealed class Template {
            public string Quality = string.Empty;
            public int[] Intervals = Array.Empty<int>();
            public bool Upper;
            public string Suffix = string.Empty;
        }

        static readonly Template[] Templates = {
            new Template { Quality = "major", Intervals = new[] { 0, 4, 7 }, Upper = true },
            new Template { Quality = "minor", Intervals = new[] { 0, 3, 7 }, Upper = false },
            new Template { Quality = "diminished", Intervals = new[] { 0, 3, 6 }, Upper = false, Suffix = "°" },
            new Template { Quality = "augmented", Intervals = new[] { 0, 4, 8 }, Upper = true, Suffix = "+" },
            new Template { Quality = "sus4", Intervals = new[] { 0, 5, 7 }, Upper = true, Suffix = "sus4" },
            new Template { Quality = "sus2", Intervals = new[] { 0, 2, 7 }, Upper = true, Suffix = "sus2" },
            new Template { Quality = "dominant7", Intervals = new[] { 0, 4, 7, 10 }, Upper = true, Suffix = "7" },
            new Template { Quality = "major7", Intervals = new[] { 0, 4, 7, 11 }, Upper = true, Suffix = "maj7" },
            new Template { Quality = "minor7", Intervals = new[] { 0, 3, 7, 10 }, Upper = false, Suffix = "7" },
            new Template { Quality = "diminished7", Intervals = new[] { 0, 3, 6, 9 }, Upper = false, Suffix = "°7" },
            new Template { Quality = "half-diminished7", Intervals = new[] { 0, 3, 6, 10 }, Upper = false, Suffix = "ø7" },
        };

        static readonly string[] UpperRoman = { "I", "II", "III", "IV", "V", "VI", "VII" };
        static readonly string[] LowerRoman = { "i", "ii", "iii", "iv", "v", "vi", "vii" };
        static readonly string[] InversionSuffix = { "", "6", "64", "42" };

        public static List<SourceChord> Analyze(
                IReadOnlyList<SourceMelodyNote> notes, int melodyPartOffset,
                IReadOnlyList<MelodyKeySection> keys, int tolerance) {
            var result = new List<SourceChord>();
            if (notes.Count == 0) {
                return result;
            }
            var sorted = notes
                .OrderBy(note => note.AbsolutePosition)
                .ThenBy(note => note.Midi)
                .ToList();
            var clusters = new List<List<SourceMelodyNote>>();
            foreach (var note in sorted) {
                if (clusters.Count == 0
                        || note.AbsolutePosition - clusters[^1][0].AbsolutePosition > tolerance) {
                    clusters.Add(new List<SourceMelodyNote>());
                }
                clusters[^1].Add(note);
            }
            for (int i = 0; i < clusters.Count; i++) {
                var cluster = clusters[i];
                int start = cluster.Min(note => note.AbsolutePosition);
                int end = i + 1 < clusters.Count
                    ? clusters[i + 1].Min(note => note.AbsolutePosition)
                    : cluster.Max(note => note.AbsolutePosition + note.Duration);
                var midis = cluster.Select(note => note.Midi).Distinct().OrderBy(midi => midi).ToList();
                var chord = new SourceChord {
                    Start = start,
                    End = end,
                    MidiNotes = midis,
                    BassPitchClass = UTuningConfig.Mod(midis[0], 12),
                };
                var key = MelodyAnalyzer.SectionFor(keys.ToList(), start - melodyPartOffset);
                Recognize(chord, key);
                result.Add(chord);
            }
            return result;
        }

        static void Recognize(SourceChord chord, MelodyKeySection key) {
            var pitchClasses = chord.MidiNotes
                .Select(midi => UTuningConfig.Mod(midi, 12))
                .Distinct()
                .ToArray();
            if (pitchClasses.Length < 3) {
                return;
            }
            double bestScore = double.NegativeInfinity;
            int bestRoot = 0;
            Template? bestTemplate = null;
            int[] bestIntervals = Array.Empty<int>();
            foreach (int root in pitchClasses) {
                var intervals = pitchClasses
                    .Select(pitchClass => UTuningConfig.Mod(pitchClass - root, 12))
                    .Distinct()
                    .OrderBy(value => value)
                    .ToArray();
                foreach (var template in Templates) {
                    if (!template.Intervals.All(intervals.Contains)) {
                        continue;
                    }
                    int extra = intervals.Length - template.Intervals.Length;
                    double score = template.Intervals.Length - extra * 1.5;
                    if (score > bestScore) {
                        bestScore = score;
                        bestRoot = root;
                        bestTemplate = template;
                        bestIntervals = intervals;
                    }
                }
            }
            if (bestTemplate == null) {
                return;
            }
            chord.RootPitchClass = bestRoot;
            chord.Quality = bestTemplate.Quality;
            chord.Confidence = bestTemplate.Intervals.Length / (double)Math.Max(bestIntervals.Length, 1);
            int bassInterval = UTuningConfig.Mod(chord.BassPitchClass - bestRoot, 12);
            int inversion = Array.IndexOf(bestTemplate.Intervals, bassInterval);
            string inversionSuffix = inversion >= 0 && inversion < InversionSuffix.Length
                ? InversionSuffix[inversion]
                : string.Empty;
            chord.RootDegree = DegreeOf(bestRoot, key);
            if (chord.RootDegree > 0) {
                string roman = (bestTemplate.Upper ? UpperRoman : LowerRoman)[chord.RootDegree - 1];
                chord.RomanNumeral = roman + bestTemplate.Suffix + inversionSuffix;
                chord.FunctionRole = UScaleRoleIds.FunctionForDegree(chord.RootDegree);
            }
        }

        static int DegreeOf(int pitchClass, MelodyKeySection key) {
            int[] offsets = key.Minor
                ? new[] { 0, 2, 3, 5, 7, 8, 10 }
                : new[] { 0, 2, 4, 5, 7, 9, 11 };
            int relative = UTuningConfig.Mod(pitchClass - key.TonicPitchClass, 12);
            int index = Array.IndexOf(offsets, relative);
            return index < 0 ? 0 : index + 1;
        }
    }
}
