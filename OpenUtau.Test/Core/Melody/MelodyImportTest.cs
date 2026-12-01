using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenUtau.Core.Format;
using OpenUtau.Core.Melody;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Ustx;
using Xunit;

namespace OpenUtau.Core.Melody {
    public class MelodyImportTest {
        static (UProject project, UVoicePart part) BuildSource(params int[] midis) {
            var project = new UProject();
            var part = new UVoicePart { trackNo = 0, position = 0 };
            project.parts.Add(part);
            for (int i = 0; i < midis.Length; i++) {
                var note = project.CreateNote(midis[i], i * 480, 480);
                note.lyric = "a";
                part.notes.Add(note);
            }
            return (project, part);
        }

        static UScale MathScaleWithRoles() {
            return new UScale {
                id = "math",
                name = "Math",
                divisions = 17,
                degrees = new[] { 0, 2, 4, 5, 7, 8, 9, 11, 13, 15 },
                roles = new System.Collections.Generic.List<UScaleRole> {
                    new UScaleRole { degree = 0, role = UScaleRoleIds.Tonic },
                    new UScaleRole { degree = 2, role = UScaleRoleIds.Supertonic },
                    new UScaleRole { degree = 4, role = UScaleRoleIds.Mediant },
                    new UScaleRole { degree = 5, role = UScaleRoleIds.Subdominant },
                    new UScaleRole { degree = 7, role = UScaleRoleIds.Dominant },
                    new UScaleRole { degree = 8, role = UScaleRoleIds.Submediant },
                    new UScaleRole { degree = 9, role = UScaleRoleIds.Leadingtone },
                },
            };
        }

        [Fact]
        public void AnalyzerFindsCMajorDegreesAndRoles() {
            var (project, part) = BuildSource(60, 64, 67, 71, 72);
            var analysis = MelodyAnalyzer.Analyze(project, part, new MelodyImportSettings());

            Assert.Single(analysis.KeySections);
            Assert.Equal(0, analysis.KeySections[0].TonicPitchClass);
            Assert.False(analysis.KeySections[0].Minor);
            Assert.Equal(new[] { 1, 3, 5, 7, 1 }, analysis.AnalyzedNotes.Select(note => note.Degree));
            Assert.Equal(UScaleRoleIds.Tonic, analysis.AnalyzedNotes[0].DegreeRole);
            Assert.Equal(UScaleRoleIds.Leadingtone, analysis.AnalyzedNotes[3].DegreeRole);
            Assert.All(analysis.AnalyzedNotes, note => Assert.False(note.IsChromatic));
        }

        [Fact]
        public void ChromaticNoteIsFlaggedAndMappedByNearestDegree() {
            var (project, part) = BuildSource(60, 61, 64); // C, C#, E
            var settings = new MelodyImportSettings {
                KeyMode = MelodyKeyMode.Fixed,
                FixedKeyTonic = 0,
                FixedKeyMinor = false,
            };
            var analysis = MelodyAnalyzer.Analyze(project, part, settings);

            Assert.True(analysis.AnalyzedNotes[1].IsChromatic);
            Assert.Contains("chromatic", analysis.AnalyzedNotes[1].Flags);
            Assert.InRange(analysis.AnalyzedNotes[1].Degree, 1, 2);
        }

        [Fact]
        public void MapperPreservesRolesIntoMathScale() {
            var (project, part) = BuildSource(60, 64, 67, 71, 72);
            var analysis = MelodyAnalyzer.Analyze(project, part, new MelodyImportSettings());
            var system = UTuningLibrary.CreateDefault().DefaultSystem();
            var scale = MathScaleWithRoles();

            var mapping = MelodyMapper.Map(analysis, system, scale, 0, new MelodyImportSettings());

            Assert.Equal(5, mapping.Notes.Count);
            Assert.All(mapping.Notes, note => Assert.False(note.Skipped));
            var expected = new[] { 0, 4, 7, 9, 0 };
            for (int i = 0; i < expected.Length; i++) {
                var (_, pitchIndex) = system.config.SplitStep(mapping.Notes[i].Step);
                Assert.Equal(expected[i], UTuningConfig.Mod(pitchIndex - 0, system.config.divisions));
            }
            Assert.All(mapping.Notes, note => Assert.True(note.Frequency > 0));
        }

        [Fact]
        public void MapperDoesNotDriftAwayFromTheSourceRegister() {
            var (project, part) = BuildSource(60, 64, 67, 72, 67, 64, 60);
            var analysis = MelodyAnalyzer.Analyze(project, part, new MelodyImportSettings());
            var system = UTuningLibrary.CreateDefault().DefaultSystem();
            var mapping = MelodyMapper.Map(analysis, system, MathScaleWithRoles(), 0, new MelodyImportSettings());

            // The descending tail returns to the same register as the opening note.
            double first = mapping.Notes[0].Frequency;
            double last = mapping.Notes[^1].Frequency;
            Assert.InRange(last, first / 2.0, first * 2.0);
        }

        [Fact]
        public void MusicXmlKeyIsReadFromFifthsAndMode() {
            string path = Path.Combine(Path.GetTempPath(), "openutau-key-" + Guid.NewGuid().ToString("N") + ".musicxml");
            try {
                File.WriteAllText(path,
                    "<score-partwise><part><measure><attributes><key><fifths>0</fifths><mode>minor</mode></key></attributes></measure></part></score-partwise>");
                var minor = MelodyImporter.ReadMusicXmlKey(path);
                Assert.NotNull(minor);
                Assert.Equal(9, minor!.Value.tonic); // A minor
                Assert.True(minor.Value.minor);

                File.WriteAllText(path,
                    "<score-partwise><part><measure><attributes><key><fifths>1</fifths><mode>major</mode></key></attributes></measure></part></score-partwise>");
                var major = MelodyImporter.ReadMusicXmlKey(path);
                Assert.NotNull(major);
                Assert.Equal(7, major!.Value.tonic); // G major
                Assert.False(major.Value.minor);
            } finally {
                File.Delete(path);
            }
        }

        [Fact]
        public void VoiceLeadingKeepsSourceOrderWithoutChangingPitchClass() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var lower = new MappedMelodyNote {
                Analyzed = new AnalyzedMelodyNote {
                    Source = new SourceMelodyNote { AbsolutePosition = 0, Midi = 60 },
                },
                Step = 10,
            };
            var upper = new MappedMelodyNote {
                Analyzed = new AnalyzedMelodyNote {
                    Source = new SourceMelodyNote { AbsolutePosition = 0, Midi = 67 },
                },
                Step = 5,
            };
            var result = new MelodyMappingResult();
            result.Notes.Add(lower);
            result.Notes.Add(upper);

            MelodyVoiceLeading.Apply(new[] { result }, tuning, enabled: true);

            Assert.Equal(10, lower.Step);
            Assert.Equal(5 + tuning.divisions, upper.Step);
            Assert.Equal(5, tuning.SplitStep(upper.Step).pitchIndex);
            Assert.Contains("voice-leading", upper.Flags);
        }

        [Fact]
        public void MusicXmlKeyChangesBecomeTimedSections() {
            string path = Path.Combine(Path.GetTempPath(), "openutau-keys-" + Guid.NewGuid().ToString("N") + ".musicxml");
            try {
                File.WriteAllText(path,
                    "<score-partwise><part>" +
                    "<measure number=\"1\"><attributes><divisions>1</divisions>" +
                    "<time><beats>4</beats><beat-type>4</beat-type></time>" +
                    "<key><fifths>0</fifths><mode>major</mode></key></attributes></measure>" +
                    "<measure number=\"2\"><attributes>" +
                    "<key><fifths>1</fifths><mode>major</mode></key></attributes></measure>" +
                    "</part></score-partwise>");

                var sections = MelodyImporter.ReadMusicXmlKeySections(path, 480, 0);

                Assert.Equal(2, sections.Count);
                Assert.Equal(0, sections[0].StartTick);
                Assert.Equal(0, sections[0].TonicPitchClass);
                Assert.False(sections[0].Minor);
                Assert.Equal(1920, sections[1].StartTick);
                Assert.Equal(7, sections[1].TonicPitchClass);
                Assert.False(sections[1].Minor);
            } finally {
                File.Delete(path);
            }
        }

        [Fact]
        public void ScaleRolesRoundTripThroughTheLibrary() {
            var library = UTuningLibrary.CreateDefault();
            var scale = MathScaleWithRoles();
            library.AddScale(UTuningLibrary.DefaultSystemId, scale);

            var restored = UTuningLibrary.FromJson(library.ToJson());
            var restoredSystem = restored.Find(UTuningLibrary.DefaultSystemId)!;
            var restoredScale = restoredSystem.FindScale(scale.id);
            Assert.NotNull(restoredScale);
            Assert.NotNull(restoredScale!.roles);
            Assert.Equal(scale.roles!.Count, restoredScale.roles!.Count);
            Assert.Contains(restoredScale.roles!, role =>
                role.degree == 4 && role.role == UScaleRoleIds.Mediant);
        }

        static (UProject project, UVoicePart melody) BuildHarmonyFixture() {
            var project = new UProject();
            var melody = new UVoicePart { trackNo = 0, position = 0 };
            var harmony = new UVoicePart { trackNo = 1, position = 0 };
            project.parts.Add(melody);
            project.parts.Add(harmony);
            int[] roots = { 60, 65, 67 };
            int[][] triads = {
                new[] { 60, 64, 67 },
                new[] { 65, 69, 72 },
                new[] { 67, 71, 74 },
            };
            for (int i = 0; i < roots.Length; i++) {
                var melodyNote = project.CreateNote(roots[i], i * 480, 480);
                melodyNote.lyric = "a";
                melody.notes.Add(melodyNote);
                foreach (int midi in triads[i]) {
                    var harmonyNote = project.CreateNote(midi, i * 480, 480);
                    harmonyNote.lyric = "a";
                    harmony.notes.Add(harmonyNote);
                }
            }
            return (project, melody);
        }

        [Fact]
        public void ChordAnalyzerRecognizesRomanNumeralsAndFunctions() {
            var notes = new List<SourceMelodyNote>();
            void AddChord(int position, params int[] midis) {
                foreach (int midi in midis) {
                    notes.Add(new SourceMelodyNote {
                        Position = position,
                        AbsolutePosition = position,
                        Duration = 480,
                        Midi = midi,
                        Lyric = "a",
                    });
                }
            }
            AddChord(0, 60, 64, 67);
            AddChord(480, 65, 69, 72);
            AddChord(960, 67, 71, 74);
            var key = new MelodyKeySection {
                StartTick = 0,
                EndTick = int.MaxValue,
                TonicPitchClass = 0,
                Minor = false,
                Confidence = 1.0,
            };

            var chords = MelodyChordAnalyzer.Analyze(
                notes, 0, new List<MelodyKeySection> { key }, 10);

            Assert.Equal(3, chords.Count);
            Assert.Equal("I", chords[0].RomanNumeral);
            Assert.Equal(UScaleRoleIds.FunctionTonic, chords[0].FunctionRole);
            Assert.Equal("IV", chords[1].RomanNumeral);
            Assert.Equal(UScaleRoleIds.FunctionSubdominant, chords[1].FunctionRole);
            Assert.Equal("V", chords[2].RomanNumeral);
            Assert.Equal(UScaleRoleIds.FunctionDominant, chords[2].FunctionRole);
        }

        [Fact]
        public void AnalyzerUsesChordFunctionsFromAllTracks() {
            var (project, melody) = BuildHarmonyFixture();
            var settings = new MelodyImportSettings {
                KeyMode = MelodyKeyMode.Fixed,
                FixedKeyTonic = 0,
                FixedKeyMinor = false,
            };

            var analysis = MelodyAnalyzer.Analyze(project, melody, settings);

            Assert.Equal(3, analysis.AnalyzedNotes.Count);
            Assert.True(analysis.AnalyzedNotes[0].HasHarmony);
            Assert.Equal(UScaleRoleIds.FunctionTonic, analysis.AnalyzedNotes[0].FunctionRole);
            Assert.Equal(UScaleRoleIds.FunctionSubdominant, analysis.AnalyzedNotes[1].FunctionRole);
            Assert.Equal(UScaleRoleIds.FunctionDominant, analysis.AnalyzedNotes[2].FunctionRole);
        }

        [Fact]
        public void MapperUsesChordFunctionRolesWithoutDegreeRoles() {
            var (project, melody) = BuildHarmonyFixture();
            var analysis = MelodyAnalyzer.Analyze(project, melody, new MelodyImportSettings {
                KeyMode = MelodyKeyMode.Fixed,
                FixedKeyTonic = 0,
                FixedKeyMinor = false,
            });
            var system = UTuningLibrary.CreateDefault().DefaultSystem();
            var scale = new UScale {
                id = "function-scale",
                name = "Function",
                divisions = 17,
                degrees = new[] { 0, 4, 7 },
                roles = new List<UScaleRole> {
                    new UScaleRole { degree = 0, role = UScaleRoleIds.FunctionTonic },
                    new UScaleRole { degree = 4, role = UScaleRoleIds.FunctionSubdominant },
                    new UScaleRole { degree = 7, role = UScaleRoleIds.FunctionDominant },
                },
            };
            var settings = new MelodyImportSettings {
                KeyMode = MelodyKeyMode.Fixed,
                FixedKeyTonic = 0,
                FixedKeyMinor = false,
                RoleLayer = MelodyRoleLayer.DegreeAndFunction,
            };

            var mapping = MelodyMapper.Map(analysis, system, scale, 0, settings);

            int[] expected = { 0, 4, 7 };
            for (int i = 0; i < expected.Length; i++) {
                var (_, pitchIndex) = system.config.SplitStep(mapping.Notes[i].Step);
                Assert.Equal(expected[i], pitchIndex);
            }
        }

        [Fact]
        public void MidiFileRoundTripsThroughTheRoleMapper() {
            string path = Path.Combine(Path.GetTempPath(), "openutau-melody-" + Guid.NewGuid().ToString("N") + ".mid");
            try {
                var project = new UProject();
                var part = new UVoicePart { name = "Melody", trackNo = 0, position = 0 };
                project.parts.Add(part);
                int[] midis = { 60, 64, 67, 71, 72 };
                for (int i = 0; i < midis.Length; i++) {
                    var note = project.CreateNote(midis[i], i * 480, 480);
                    note.lyric = "a";
                    part.notes.Add(note);
                }
                MidiWriter.Save(path, project);

                var system = UTuningLibrary.CreateDefault().DefaultSystem();
                var result = MelodyImporter.Import(
                    path, new MelodyImportSettings(), system, MathScaleWithRoles(), 0);

                Assert.Equal(5, result.Analysis.SourceNotes.Count);
                Assert.Equal(5, result.Mapping.Notes.Count);
                Assert.All(result.Mapping.Notes, note => Assert.False(note.Skipped));
            } finally {
                File.Delete(path);
            }
        }

        [Fact]
        public void BuiltInMajorAndMinorHaveRoles() {
            var library = UTuningLibrary.CreateDefault();
            var twelve = library.Find(UTuningLibrary.TwelveEdoSystemId)!;
            var major = twelve.FindScale("builtin-12-edo-major")!;
            var minor = twelve.FindScale("builtin-12-edo-natural-minor")!;
            Assert.Equal(UScaleRoleIds.Tonic, major.PrimaryRoleForDegree(0));
            Assert.Equal(UScaleRoleIds.Leadingtone, major.PrimaryRoleForDegree(11));
            Assert.Equal(UScaleRoleIds.Subtonic, minor.PrimaryRoleForDegree(10));
        }
    }
}
