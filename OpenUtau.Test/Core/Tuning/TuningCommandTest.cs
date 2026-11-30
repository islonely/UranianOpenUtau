using System.Linq;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using Xunit;
using UstxFormat = OpenUtau.Core.Format.Ustx;

namespace OpenUtau.Core {
    public class TuningCommandTest {
        static (UProject project, UVoicePart part, UNote note) CreateProject(int step) {
            var project = UstxFormat.Create();
            var part = new UVoicePart { name = "A", trackNo = 0, position = 0, duration = 960 };
            project.parts.Add(part);
            var note = project.CreateNote(69, 0, 480);
            note.SetStep(project.Tuning, step);
            note.SyncTuning(project.Tuning);
            note.placedTuning = UTuningStamp.From(project.Tuning);
            part.notes.Add(note);
            return (project, part, note);
        }

        static UTuningSystem TwelveEdo() {
            return UTuningLibrary.CreateDefault().Find(UTuningLibrary.TwelveEdoSystemId)!;
        }

        [Fact]
        public void InRangeForeignNoteIsMutedByDefaultAndCanBeForced() {
            var (project, _, note) = CreateProject(8);
            var twelve = TwelveEdo();
            new ChangeTuningCommand(project, twelve).Execute();

            Assert.True(note.IsForeign(project.Tuning));
            Assert.False(note.PitchInvalidForTuning);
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
        public void OutOfRangeForeignNoteIsInvalidAndAlwaysMuted() {
            var (project, _, note) = CreateProject(16);
            var twelve = TwelveEdo();
            new ChangeTuningCommand(project, twelve).Execute();

            Assert.True(note.IsForeign(project.Tuning));
            Assert.True(note.PitchInvalidForTuning);
            bool original = Preferences.Default.PlayForeignNotes;
            try {
                Preferences.Default.PlayForeignNotes = true;
                Assert.True(Pipeline.PhraseSource.ShouldMute(note, project));
            } finally {
                Preferences.Default.PlayForeignNotes = original;
            }
        }

        [Fact]
        public void ChangeTuningUndoRestoresIdentityAndProvenance() {
            var (project, _, note) = CreateProject(16);
            var oldTuning = project.Tuning.Signature();
            var oldPeriod = note.period;
            var oldPitchIndex = note.pitchIndex;
            var oldStamp = note.placedTuning!.signature;

            var command = new ChangeTuningCommand(project, TwelveEdo());
            command.Execute();
            Assert.NotEqual(oldTuning, project.Tuning.Signature());

            command.Unexecute();
            Assert.Equal(oldTuning, project.Tuning.Signature());
            Assert.Equal(oldPeriod, note.period);
            Assert.Equal(oldPitchIndex, note.pitchIndex);
            Assert.Equal(oldStamp, note.placedTuning!.signature);
        }

        [Fact]
        public void RetuneMapsForeignNoteToCurrentStepAndStampsIt() {
            var (project, _, note) = CreateProject(16);
            new ChangeTuningCommand(project, TwelveEdo()).Execute();
            Assert.True(note.PitchInvalidForTuning);

            new ResolveForeignNotesCommand(project, new[] { note }, adoptOnly: false).Execute();

            Assert.False(note.IsForeign(project.Tuning));
            Assert.False(note.PitchInvalidForTuning);
            Assert.InRange(note.pitchIndex!.Value, 0, project.Tuning.divisions - 1);
        }

        [Fact]
        public void AdoptLeavesIdentityButUpdatesStampForInRangeNote() {
            var (project, _, note) = CreateProject(8);
            new ChangeTuningCommand(project, TwelveEdo()).Execute();
            var foreignPeriod = note.period;
            var foreignIndex = note.pitchIndex;

            new ResolveForeignNotesCommand(project, new[] { note }, adoptOnly: true).Execute();

            Assert.False(note.IsForeign(project.Tuning));
            Assert.Equal(foreignPeriod, note.period);
            Assert.Equal(foreignIndex, note.pitchIndex);
        }
    }
}
