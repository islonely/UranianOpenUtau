using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using OpenUtau.Core.Format;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;

namespace OpenUtau.Core.Melody {
    public sealed class MelodyImportResult {
        public UProject SourceProject = new UProject();
        public UVoicePart SourcePart = new UVoicePart();
        public MelodyAnalysis Analysis = new MelodyAnalysis();
        public MelodyMappingResult Mapping = new MelodyMappingResult();
        public MelodyImportSettings Settings = new MelodyImportSettings();
    }

    /// <summary>
    /// Loads a MIDI/MusicXML file, analyzes the chosen melodic line in 12-EDO,
    /// and maps it into a target tuning system/scale by role.
    /// </summary>
    public static class MelodyImporter {
        public static bool IsSupported(string file) {
            string extension = Path.GetExtension(file).ToLowerInvariant();
            return extension == ".mid" || extension == ".midi"
                || extension == ".musicxml" || extension == ".xml";
        }

        public static List<UVoicePart> GetPitchParts(UProject source) {
            return source.parts
                .OfType<UVoicePart>()
                .Where(part => part.notes.Any(note => !IsRest(note.lyric)))
                .ToList();
        }

        public static UVoicePart? ChoosePart(UProject source, MelodyImportSettings settings) {
            var parts = GetPitchParts(source);
            if (parts.Count == 0) {
                return null;
            }
            if (settings.TrackMode == MelodyTrackMode.Specific
                    && settings.TrackIndex >= 0 && settings.TrackIndex < parts.Count) {
                return parts[settings.TrackIndex];
            }
            return parts
                .OrderByDescending(part => part.notes.Count(note => !IsRest(note.lyric)))
                .ThenByDescending(part => part.notes
                    .Where(note => !IsRest(note.lyric))
                    .Select(note => note.tone)
                    .DefaultIfEmpty(0)
                    .Average())
                .First();
        }

        public static MelodyImportResult Import(
                string file, MelodyImportSettings settings,
                UTuningSystem system, UScale scale, int tonicPitchIndex) {
            var source = LoadSource(file);
            var part = ChoosePart(source, settings)
                ?? throw new InvalidOperationException("No pitched track was found in the source file.");
            return Import(source, part, file, settings, system, scale, tonicPitchIndex);
        }

        public static MelodyImportResult Import(
                UProject source, UVoicePart part, string file, MelodyImportSettings settings,
                UTuningSystem system, UScale scale, int tonicPitchIndex) {
            var result = new MelodyImportResult {
                Settings = settings,
                SourceProject = source,
                SourcePart = part,
            };
            int? keyTonic = null;
            bool? keyMinor = null;
            if (settings.KeyMode == MelodyKeyMode.Fixed) {
                keyTonic = settings.FixedKeyTonic;
                keyMinor = settings.FixedKeyMinor;
            } else if (IsMusicXml(file)) {
                var key = ReadMusicXmlKey(file);
                if (key.HasValue) {
                    keyTonic = key.Value.tonic;
                    keyMinor = key.Value.minor;
                }
            }

            result.Analysis = MelodyAnalyzer.Analyze(source, part, settings, keyTonic, keyMinor);
            result.Mapping = MelodyMapper.Map(result.Analysis, system, scale, tonicPitchIndex, settings);
            return result;
        }

        public static UProject LoadSource(string file) {
            if (!File.Exists(file)) {
                throw new FileNotFoundException("Source file not found.", file);
            }
            string extension = Path.GetExtension(file).ToLowerInvariant();
            switch (extension) {
                case ".mid":
                case ".midi":
                    return MidiWriter.LoadProject(file);
                case ".musicxml":
                case ".xml":
                    return MusicXML.LoadProject(file);
                default:
                    throw new NotSupportedException($"Unsupported melody source: {extension}");
            }
        }

        /// <summary>
        /// Flattened source notes for a mapped result, in the source part's tick
        /// positions/durations, ready to be written into the project's tuning.
        /// </summary>
        public static UVoicePart BuildPart(UProject project, MelodyMappingResult mapping, MelodyImportSettings settings) {
            var part = new UVoicePart {
                name = "Melody",
                trackNo = 0,
                position = 0,
            };
            int end = 0;
            foreach (var mapped in mapping.Notes.Where(note => !note.Skipped)) {
                int duration = settings.CarryDuration ? Math.Max(10, mapped.Source.Duration) : 480;
                var note = project.CreateNote(69, mapped.Source.Position, duration);
                note.SetStep(project.Tuning, mapped.Step);
                note.SyncTuning(project.Tuning);
                note.placedTuning = UTuningStamp.From(project.Tuning);
                note.lyric = settings.CarryLyrics && !string.IsNullOrWhiteSpace(mapped.Source.Lyric)
                    ? mapped.Source.Lyric
                    : NotePresets.Default.DefaultLyric;
                part.notes.Add(note);
                end = Math.Max(end, note.End);
            }
            part.Duration = end;
            return part;
        }

        static bool IsMusicXml(string file) {
            string extension = Path.GetExtension(file).ToLowerInvariant();
            return extension == ".musicxml" || extension == ".xml";
        }

        static bool IsRest(string? lyric) {
            if (string.IsNullOrWhiteSpace(lyric)) {
                return true;
            }
            string value = lyric.Trim().ToUpperInvariant();
            return value == "R" || value == "-" || value == "SP" || value == "AP";
        }

        static readonly string[] MajorByFifths = {
            "Cb", "Gb", "Db", "Ab", "Eb", "Bb", "F", "C", "G", "D", "A", "E", "B", "F#", "C#",
        };
        static readonly string[] MinorByFifths = {
            "Ab", "Eb", "Bb", "F", "C", "G", "D", "A", "E", "B", "F#", "C#", "G#", "D#", "A#",
        };

        /// <summary>Reads the first key signature in a MusicXML file, if any.</summary>
        public static (int tonic, bool minor)? ReadMusicXmlKey(string file) {
            try {
                var document = XDocument.Load(file);
                var key = document.Descendants().FirstOrDefault(element => element.Name.LocalName == "key");
                if (key == null) {
                    return null;
                }
                var fifthsElement = key.Elements().FirstOrDefault(element => element.Name.LocalName == "fifths");
                if (fifthsElement == null || !int.TryParse(fifthsElement.Value.Trim(), out int fifths)) {
                    return null;
                }
                var modeElement = key.Elements().FirstOrDefault(element => element.Name.LocalName == "mode");
                bool minor = modeElement != null
                    && modeElement.Value.Trim().Equals("minor", StringComparison.OrdinalIgnoreCase);
                int index = Math.Clamp(fifths + 7, 0, 14);
                string name = minor ? MinorByFifths[index] : MajorByFifths[index];
                int tonic = PitchClassFromName(name);
                return (tonic, minor);
            } catch {
                return null;
            }
        }

        static int PitchClassFromName(string name) {
            int accidental = 0;
            char letter = name[0];
            for (int i = 1; i < name.Length; i++) {
                if (name[i] == '#') {
                    accidental++;
                } else if (name[i] == 'b') {
                    accidental--;
                }
            }
            int natural = letter switch {
                'C' => 0,
                'D' => 2,
                'E' => 4,
                'F' => 5,
                'G' => 7,
                'A' => 9,
                'B' => 11,
                _ => 0,
            };
            return UTuningConfig.Mod(natural + accidental, 12);
        }
    }
}
