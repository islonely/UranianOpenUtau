using System;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Util;
using Xunit;

namespace OpenUtau.Core.Ustx {
    public class UNoteTuningTest {
        [Fact]
        public void TwelveEdoMigrationPreservesLegacyPitch() {
            var tuning = UTuningConfig.CreateStandardTwelveEdo();
            var note = UNote.Create();
            note.tone = 60;
            note.EnsurePlacedTuning(tuning);
            note.SyncTuning(tuning);

            Assert.Equal(-1, note.period);
            Assert.Equal(3, note.pitchIndex);
            Assert.Equal(60.0, note.TuningTone, 9);
            Assert.Equal(60.0, note.AdjustedTone, 6);
            Assert.Equal(60, note.tone);
            Assert.NotNull(note.placedTuning);
            Assert.False(note.IsForeign(tuning));
        }

        [Fact]
        public void SeventeenEdtStepProducesExactPitch() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var note = UNote.Create();
            note.SetStep(tuning, 8);
            note.SyncTuning(tuning);

            Assert.Equal(8, note.GetStep(tuning));
            Assert.Equal(tuning.SemitoneForStep(8), note.TuningTone, 9);
            Assert.Equal(tuning.SemitoneForStep(8), note.AdjustedTone, 5);
            Assert.Equal(tuning.MidiForStep(8), note.tone);
        }

        [Fact]
        public void TwoHundredTwentyEightHertzIsNeverRoundedToTwelveEdo() {
            // A custom 17-EDT system whose reference step is 228 Hz. This is the
            // owner's example: the note must sound at 228 Hz, not A#3 233.08 Hz.
            var tuning = UTuningConfig.CreateSeventeenEdt();
            tuning.referenceFrequency = 228.0;
            var note = UNote.Create();
            note.SetStep(tuning, 0);
            note.SyncTuning(tuning);

            Assert.Equal(228.0, tuning.FrequencyForStep(note.GetStep(tuning)), 9);
            Assert.Equal(57.61836, note.AdjustedTone, 4);
            Assert.Equal(58, note.tone);
            Assert.Equal(-38.1636, tuning.DetuneCentsForStep(note.GetStep(tuning)), 3);
            Assert.NotEqual(233.0819, tuning.FrequencyForStep(note.GetStep(tuning)), 2);
        }

        [Fact]
        public void FineTuningAddsCentsWithoutRounding() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var note = UNote.Create();
            note.SetStep(tuning, 0);
            note.tuning = 50;
            note.SyncTuning(tuning);

            Assert.Equal(tuning.SemitoneForStep(0) + 0.5, note.AdjustedTone, 5);
        }

        [Fact]
        public void ForeignNotesAreDetected() {
            var seventeen = UTuningConfig.CreateSeventeenEdt();
            var twelve = UTuningConfig.CreateStandardTwelveEdo();
            var note = UNote.Create();
            note.SetStep(seventeen, 8);
            note.SyncTuning(seventeen);
            note.EnsurePlacedTuning(seventeen);

            note.SyncTuning(twelve);

            Assert.True(note.IsForeign(twelve));
            Assert.False(note.PitchInvalidForTuning);
            Assert.Equal(twelve.SemitoneForStep(8), note.TuningTone, 9);
        }

        [Fact]
        public void OutOfRangeForeignNoteIsInvalidAndMuted() {
            var seventeen = UTuningConfig.CreateSeventeenEdt();
            var twelve = UTuningConfig.CreateStandardTwelveEdo();
            var note = UNote.Create();
            note.SetStep(seventeen, 16);
            note.SyncTuning(seventeen);
            note.EnsurePlacedTuning(seventeen);

            note.SyncTuning(twelve);

            Assert.True(note.IsForeign(twelve));
            Assert.True(note.PitchInvalidForTuning);
            Assert.True(double.IsNaN(note.TuningTone));
            Assert.True(double.IsNaN(note.DisplayTone) == false);
        }

        [Fact]
        public void TransposeStepsMovesByTuningStep() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var note = UNote.Create();
            note.SetStep(tuning, 16);
            note.SyncTuning(tuning);
            double before = note.TuningTone;

            note.TransposeSteps(tuning, 1);

            Assert.Equal(1, note.period);
            Assert.Equal(0, note.pitchIndex);
            Assert.Equal(tuning.SemitoneForStep(17), note.TuningTone, 9);
            Assert.NotEqual(before, note.TuningTone, 3);
        }

        [Fact]
        public void CloneCopiesIdentityAndStamp() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var note = UNote.Create();
            note.SetStep(tuning, 5);
            note.SyncTuning(tuning);
            note.EnsurePlacedTuning(tuning);
            note.tuning = 23;

            var clone = note.Clone();

            Assert.Equal(note.period, clone.period);
            Assert.Equal(note.pitchIndex, clone.pitchIndex);
            Assert.Equal(note.TuningTone, clone.TuningTone);
            Assert.Equal(note.tuning, clone.tuning);
            Assert.Equal(note.placedTuning?.signature, clone.placedTuning?.signature);
        }

        [Fact]
        public void CopyPitchFromPreservesIdentityForSplitNotes() {
            var tuning = UTuningConfig.CreateSeventeenEdt();
            var source = UNote.Create();
            source.SetStep(tuning, 12);
            source.SyncTuning(tuning);
            source.EnsurePlacedTuning(tuning);
            source.tuning = -17;

            var split = UNote.Create();
            split.CopyPitchFrom(source, tuning);

            Assert.Equal(source.period, split.period);
            Assert.Equal(source.pitchIndex, split.pitchIndex);
            Assert.Equal(source.TuningTone, split.TuningTone);
            Assert.Equal(source.tuning, split.tuning);
            Assert.Equal(source.placedTuning?.signature, split.placedTuning?.signature);
        }

        [Fact]
        public void ProjectCreateNoteMapsMidiToTuningStep() {
            var project = new UProject();
            project.tuningSnapshot = UTuningConfig.CreateSeventeenEdt();
            var note = project.CreateNote(69, 0, 480);
            Assert.Equal(0, note.GetStep(project.Tuning));
            Assert.Equal(69, note.tone);

            var c4 = project.CreateNote(60, 0, 480);
            Assert.Equal(project.Tuning.NearestStepForSemitone(60), c4.GetStep(project.Tuning));
        }

        [Fact]
        public void ForeignNoteMutePreferenceWorks() {
            var seventeen = UTuningConfig.CreateSeventeenEdt();
            var twelve = UTuningConfig.CreateStandardTwelveEdo();
            var note = UNote.Create();
            note.SetStep(seventeen, 8);
            note.SyncTuning(seventeen);
            note.EnsurePlacedTuning(seventeen);
            note.SyncTuning(twelve);

            var project = new UProject { tuningSnapshot = twelve };
            bool original = Preferences.Default.PlayForeignNotes;
            try {
                Preferences.Default.PlayForeignNotes = false;
                Assert.True(Pipeline.PhraseSource.ShouldMute(note, project));
                Preferences.Default.PlayForeignNotes = true;
                Assert.False(Pipeline.PhraseSource.ShouldMute(note, project));
            } finally {
                Preferences.Default.PlayForeignNotes = original;
            }
        }

        [Fact]
        public void CreateNoteIsFlatByDefault() {
            bool original = Preferences.Default.FlatPitchByDefault;
            try {
                Preferences.Default.FlatPitchByDefault = true;
                var project = new UProject { tuningSnapshot = UTuningConfig.CreateSeventeenEdt() };
                var note = project.CreateNote(69, 0, 480);

                Assert.False(note.pitch.snapFirst);
                Assert.Equal(2, note.pitch.data.Count);
                Assert.All(note.pitch.data, point => Assert.Equal(0, point.Y));
                Assert.Equal(project.Tuning.SemitoneForStep(note.GetStep(project.Tuning)),
                    note.AdjustedTone, 5);
            } finally {
                Preferences.Default.FlatPitchByDefault = original;
            }
        }

        [Fact]
        public void CreateNoteUsesPortamentoWhenFlatDisabled() {
            bool original = Preferences.Default.FlatPitchByDefault;
            try {
                Preferences.Default.FlatPitchByDefault = false;
                var project = new UProject { tuningSnapshot = UTuningConfig.CreateSeventeenEdt() };
                var note = project.CreateNote(69, 0, 480);

                Assert.Equal(2, note.pitch.data.Count);
                Assert.All(note.pitch.data, point => Assert.Equal(0, point.Y));
            } finally {
                Preferences.Default.FlatPitchByDefault = original;
            }
        }
    }
}
