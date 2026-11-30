using OpenUtau.Core.Format;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Util;
using Xunit;
using UstxFormat = OpenUtau.Core.Format.Ustx;

namespace OpenUtau.Core.Ustx {
    public class UProjectTuningTest {
        [Fact]
        public void UstxCreateDefaultsToSeventeenEdt() {
            var project = UstxFormat.Create();
            Assert.Equal(17, project.Tuning.divisions);
            Assert.Equal("17-EDT", project.Tuning.name);
            Assert.Equal(3.0, project.Tuning.PeriodRatio(), 12);
            Assert.NotNull(project.ActiveScale);
            Assert.Equal("Uranian Diatonic", project.ActiveScale!.name);
            Assert.True(project.UsesUranianGrid);
        }

        [Fact]
        public void DecatonicUserScaleBecomesDefaultForSeventeenEdt() {
            var library = UTuningLibrary.CreateDefault();
            library.AddScale(UTuningLibrary.DefaultSystemId, new UScale {
                id = "user-decatonic",
                name = "Uranian Decatonic",
                divisions = 17,
                degrees = new[] { 0, 2, 4, 5, 7, 9, 11, 12, 14, 16 },
                defaultTonic = 0,
            });
            var project = UstxFormat.Create(library);
            Assert.NotNull(project.ActiveScale);
            Assert.Equal("Uranian Decatonic", project.ActiveScale!.name);
        }

        [Fact]
        public void ProjectTuningAndScaleRoundTrip() {
            var project = UstxFormat.Create();
            string yaml = Yaml.DefaultSerializer.Serialize(project);
            var restored = Yaml.DefaultDeserializer.Deserialize<UProject>(yaml)!;

            Assert.NotNull(restored.tuningSnapshot);
            Assert.Equal(17, restored.Tuning.divisions);
            Assert.Equal(3.0, restored.Tuning.PeriodRatio(), 12);
            Assert.NotNull(restored.scaleSnapshots);
            Assert.NotEmpty(restored.scaleSnapshots!);
            Assert.Equal(project.activeScaleId, restored.activeScaleId);
            Assert.Equal(project.tonicPitchIndex, restored.tonicPitchIndex);
        }

        [Fact]
        public void NotePitchIdentityRoundTrips() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var note = UNote.Create();
            note.position = 0;
            note.duration = 480;
            note.lyric = "la";
            note.SetStep(tuning, 8);
            note.SyncTuning(tuning);
            note.EnsurePlacedTuning(tuning);

            string yaml = Yaml.DefaultSerializer.Serialize(note);
            var restored = Yaml.DefaultDeserializer.Deserialize<UNote>(yaml)!;

            Assert.Equal(note.period, restored.period);
            Assert.Equal(note.pitchIndex, restored.pitchIndex);
            Assert.NotNull(restored.placedTuning);
            Assert.Equal(note.placedTuning!.signature, restored.placedTuning!.signature);
            Assert.Equal(note.placedTuning.name, restored.placedTuning.name);
        }

        [Fact]
        public void LegacyNoteWithoutIdentityMigratesToTwelveEdo() {
            const string yaml = "position: 0\nduration: 480\ntone: 60\nlyric: la\n";
            var note = Yaml.DefaultDeserializer.Deserialize<UNote>(yaml)!;
            var project = new UProject();

            note.EnsurePlacedTuning(project.Tuning);
            note.SyncTuning(project.Tuning);

            Assert.Equal(-1, note.period);
            Assert.Equal(3, note.pitchIndex);
            Assert.Equal(60.0, note.TuningTone, 9);
            Assert.False(note.PitchInvalidForTuning);
        }
    }
}
