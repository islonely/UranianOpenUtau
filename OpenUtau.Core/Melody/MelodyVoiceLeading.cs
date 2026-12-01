using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Tuning;

namespace OpenUtau.Core.Melody {
    /// <summary>
    /// A light voice-leading guard: at each onset, the mapped notes are kept in
    /// the same low-to-high order as their sources by shifting a crossing voice
    /// by whole periods. This preserves each note's role/pitch class while
    /// avoiding crossed voices.
    /// </summary>
    public static class MelodyVoiceLeading {
        public static void Apply(
                IEnumerable<MelodyMappingResult> results, UTuningConfig tuning, bool enabled) {
            if (!enabled) {
                return;
            }
            var notes = results
                .SelectMany(result => result.Notes)
                .Where(note => !note.Skipped)
                .ToList();
            foreach (var group in notes.GroupBy(note => note.Source.AbsolutePosition)) {
                var voices = group
                    .OrderBy(note => note.Source.Midi)
                    .ThenBy(note => note.Step)
                    .ToList();
                int previousStep = int.MinValue;
                int previousMidi = int.MinValue;
                foreach (var voice in voices) {
                    int step = voice.Step;
                    bool sameSourcePitch = voice.Source.Midi == previousMidi;
                    while (sameSourcePitch ? step < previousStep : step <= previousStep) {
                        step += tuning.divisions;
                    }
                    if (step != voice.Step) {
                        voice.Step = step;
                        var (period, pitchIndex) = tuning.SplitStep(step);
                        voice.Period = period;
                        voice.PitchIndex = pitchIndex;
                        voice.Frequency = tuning.FrequencyForStep(step);
                        if (!voice.Flags.Contains("voice-leading")) {
                            voice.Flags.Add("voice-leading");
                        }
                    }
                    previousStep = step;
                    previousMidi = voice.Source.Midi;
                }
            }
        }
    }
}
