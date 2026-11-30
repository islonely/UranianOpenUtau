using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Core {
    /// <summary>
    /// Replace the project's tuning system. Notes keep their pitch identity and
    /// provenance stamp; notes that no longer belong are marked foreign/invalid
    /// and are muted by the phrase builder.
    /// </summary>
    public sealed class ChangeTuningCommand : ProjectCommand {
        readonly UTuningSystem newSystem;
        readonly string? newActiveScaleId;
        readonly int? newTonicPitchIndex;
        readonly UTuningConfig? oldTuningSnapshot;
        readonly string? oldTuningSystemId;
        readonly List<UScale>? oldScaleSnapshots;
        readonly string? oldActiveScaleId;
        readonly int? oldTonicPitchIndex;
        readonly int oldKey;
        readonly bool oldScaleHighlighting;
        readonly List<NotePitchSnapshot> oldNotes;

        public ChangeTuningCommand(
                UProject project,
                UTuningSystem system,
                string? activeScaleId = null,
                int? tonicPitchIndex = null) : base(project) {
            newSystem = system.Clone();
            var preferredScale = system.PreferredScale();
            newActiveScaleId = activeScaleId
                ?? preferredScale?.id;
            newTonicPitchIndex = tonicPitchIndex
                ?? system.FindScale(newActiveScaleId)?.defaultTonic
                ?? preferredScale?.defaultTonic;
            oldTuningSnapshot = project.tuningSnapshot?.Clone();
            oldTuningSystemId = project.tuningSystemId;
            oldScaleSnapshots = project.scaleSnapshots?.Select(scale => scale.Clone()).ToList();
            oldActiveScaleId = project.activeScaleId;
            oldTonicPitchIndex = project.tonicPitchIndex;
            oldKey = project.key;
            oldScaleHighlighting = project.scaleHighlighting;
            oldNotes = SnapshotNotes(project);
        }

        public override string ToString() => $"Change tuning to {newSystem.name}";

        public override void Execute() {
            project.tuningSystemId = newSystem.id;
            project.tuningSnapshot = newSystem.config.Clone();
            project.scaleSnapshots = newSystem.scales.Select(scale => scale.Clone()).ToList();
            project.activeScaleId = newActiveScaleId;
            project.tonicPitchIndex = newTonicPitchIndex;
            if (newSystem.config.IsStandardTwelveEdo) {
                int tonic = newTonicPitchIndex ?? newSystem.config.referencePitchIndex;
                project.key = UTuningConfig.Mod(tonic - 3, 12);
            }
            foreach (var snapshot in oldNotes) {
                snapshot.Note.SyncTuning(project.Tuning);
            }
        }

        public override void Unexecute() {
            project.tuningSnapshot = oldTuningSnapshot?.Clone();
            project.tuningSystemId = oldTuningSystemId;
            project.scaleSnapshots = oldScaleSnapshots?.Select(scale => scale.Clone()).ToList();
            project.activeScaleId = oldActiveScaleId;
            project.tonicPitchIndex = oldTonicPitchIndex;
            project.key = oldKey;
            project.scaleHighlighting = oldScaleHighlighting;
            foreach (var snapshot in oldNotes) {
                snapshot.Restore();
            }
        }

        internal static List<NotePitchSnapshot> SnapshotNotes(UProject project) {
            var notes = project.parts
                .OfType<UVoicePart>()
                .SelectMany(part => part.notes)
                .ToList();
            foreach (var note in notes) {
                note.EnsurePlacedTuning(project.Tuning);
            }
            return notes
                .Select(note => new NotePitchSnapshot(note))
                .ToList();
        }
    }

    internal sealed class NotePitchSnapshot {
        public readonly UNote Note;
        readonly int? period;
        readonly int? pitchIndex;
        readonly int tone;
        readonly double tuningTone;
        readonly UTuningStamp? placedTuning;
        readonly bool invalid;
        readonly double displayTone;

        public NotePitchSnapshot(UNote note) {
            Note = note;
            period = note.period;
            pitchIndex = note.pitchIndex;
            tone = note.tone;
            tuningTone = note.TuningTone;
            placedTuning = note.placedTuning?.Clone();
            invalid = note.PitchInvalidForTuning;
            displayTone = note.DisplayTone;
        }

        public void Restore() {
            Note.period = period;
            Note.pitchIndex = pitchIndex;
            Note.tone = tone;
            Note.TuningTone = tuningTone;
            Note.placedTuning = placedTuning?.Clone();
            Note.PitchInvalidForTuning = invalid;
            Note.DisplayTone = displayTone;
        }
    }

    public sealed class SetActiveScaleCommand : ProjectCommand {
        readonly string? newScaleId;
        readonly int? newTonic;
        readonly string? oldScaleId;
        readonly int? oldTonic;

        public SetActiveScaleCommand(UProject project, string? scaleId, int? tonic) : base(project) {
            newScaleId = scaleId;
            newTonic = tonic;
            oldScaleId = project.activeScaleId;
            oldTonic = project.tonicPitchIndex;
        }

        public override string ToString() => "Change active scale";

        public override void Execute() {
            project.activeScaleId = newScaleId;
            project.tonicPitchIndex = newTonic;
        }

        public override void Unexecute() {
            project.activeScaleId = oldScaleId;
            project.tonicPitchIndex = oldTonic;
        }
    }

    public sealed class SetScaleHighlightingCommand : ProjectCommand {
        readonly bool newValue;
        readonly bool oldValue;

        public SetScaleHighlightingCommand(UProject project, bool value) : base(project) {
            newValue = value;
            oldValue = project.scaleHighlighting;
        }

        public override string ToString() => "Toggle scale highlighting";

        public override void Execute() => project.scaleHighlighting = newValue;
        public override void Unexecute() => project.scaleHighlighting = oldValue;
    }

    /// <summary>
    /// Resolve foreign notes against the current tuning. Retune maps each note
    /// to the nearest current step; Adopt keeps the existing identity and only
    /// updates the provenance stamp (in-range notes only).
    /// </summary>
    public sealed class ResolveForeignNotesCommand : ProjectCommand {
        readonly List<UNote> notes;
        readonly bool adoptOnly;
        readonly List<NotePitchSnapshot> snapshots;

        public ResolveForeignNotesCommand(UProject project, IEnumerable<UNote> notes, bool adoptOnly)
                : base(project) {
            this.notes = notes.Distinct().ToList();
            this.adoptOnly = adoptOnly;
            snapshots = this.notes.Select(note => new NotePitchSnapshot(note)).ToList();
        }

        public override string ToString() => adoptOnly ? "Adopt foreign notes" : "Retune foreign notes";

        public override void Execute() {
            foreach (var note in notes) {
                if (!note.IsForeign(project.Tuning) && !note.PitchInvalidForTuning) {
                    continue;
                }
                if (adoptOnly) {
                    if (!note.PitchInvalidForTuning) {
                        note.placedTuning = UTuningStamp.From(project.Tuning);
                    }
                    continue;
                }
                int step = project.Tuning.NearestStepForSemitone(note.AdjustedTone);
                note.SetStep(project.Tuning, step);
                note.SyncTuning(project.Tuning);
                note.placedTuning = UTuningStamp.From(project.Tuning);
            }
        }

        public override void Unexecute() {
            foreach (var snapshot in snapshots) {
                snapshot.Restore();
            }
        }
    }
}
