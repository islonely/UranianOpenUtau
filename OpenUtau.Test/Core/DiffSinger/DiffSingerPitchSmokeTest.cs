using System;
using System.IO;
using System.Linq;
using OpenUtau.Core.Pipeline;
using OpenUtau.Core.Render;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using Xunit;

namespace OpenUtau.Core.DiffSinger {
    /// <summary>
    /// End-to-end pitch measurement with a real DiffSinger voicebank's pitch
    /// predictor. A 17-EDT note is placed ~47.5 cents from either 12-EDO
    /// semitone; a model that quantized the note would land on 73 or 74, while
    /// a continuous-f0 model follows the exact 73.475-pitch input.
    ///
    /// Opt-in, because it needs a voicebank with a pitch predictor:
    /// <code>
    /// OPENUTAU_TEST_SINGERS="C:\...\Singers" dotnet run --project OpenUtau.Test
    /// </code>
    /// </summary>
    [Collection(RenderSingletonCollection.Name)]
    public class DiffSingerPitchSmokeTest {
        [Fact]
        public void DiffSingerPitchModelFollowsExactUranianPitch() {
            string? singersRoot = Environment.GetEnvironmentVariable("OPENUTAU_TEST_SINGERS");
            if (string.IsNullOrEmpty(singersRoot) || !Directory.Exists(singersRoot)) {
                Assert.Skip("Set OPENUTAU_TEST_SINGERS to a directory containing a DiffSinger voicebank with a pitch predictor to run this live test.");
            }

            string? previousSingerPath = Preferences.Default.AdditionalSingerPath;
            try {
                Preferences.Default.AdditionalSingerPath = singersRoot!;
                SingerManager.Inst.SearchAllSingers();
                var singer = SingerManager.Inst.Singers.Values
                    .OfType<DiffSingerSinger>()
                    .FirstOrDefault(candidate => candidate.HasPitchPredictor);
                Assert.True(singer != null, $"No DiffSinger voicebank with a pitch predictor found under {singersRoot}.");
                singer!.EnsureLoaded();
                Assert.True(singer.Loaded, string.Join("; ", singer.Errors));

                var project = new UProject {
                    tuningSnapshot = UTuningConfig.CreateSeventeenEdt(),
                };
                project.RegisterExpression(new UExpressionDescriptor("engine", "eng", 0, 100, 0) {
                    options = new[] { "" },
                });
                project.RegisterExpression(new UExpressionDescriptor("volume", "vol", 0, 100, 100));
                project.RegisterExpression(new UExpressionDescriptor("velocity", "vel", 0, 100, 100));
                project.RegisterExpression(new UExpressionDescriptor("modulation", "mod", 0, 100, 0));
                project.RegisterExpression(new UExpressionDescriptor("direct", "dir", 0, 100, 0));
                project.RegisterExpression(new UExpressionDescriptor("shift", "shft", 0, 100, 0));
                project.RegisterExpression(new UExpressionDescriptor("attack", "atk", 0, 100, 100));
                project.RegisterExpression(new UExpressionDescriptor("decay", "dec", 0, 100, 100));

                var track = project.tracks[0];
                track.Singer = singer;
                track.RendererSettings.Renderer = new DiffSingerRenderer();
                var part = new UVoicePart { trackNo = 0, position = 0 };
                project.parts.Add(part);

                // 17-EDT step 4 = 73.4752 semitones: ~47.5 cents from 73 or 74.
                var note = project.CreateNote(73, 0, 960);
                note.SetStep(project.Tuning, 4);
                note.SyncTuning(project.Tuning);
                note.placedTuning = UTuningStamp.From(project.Tuning);
                note.lyric = "a";
                note.ExtendedDuration = 960;
                part.notes.Add(note);

                string phonemeName = singer.phonemes.Contains("a")
                    ? "a"
                    : singer.phonemes.FirstOrDefault(p => p != "SP" && p != "AP") ?? "a";
                var phoneme = new UPhoneme { position = 0, phoneme = phonemeName, Parent = note };
                part.phonemes.Add(phoneme);
                phoneme.Validate(new ValidateOptions(), project, track, part, note);
                Assert.False(phoneme.Error, phoneme.ErrorException?.Message);

                var source = PhraseSource.FromPart(project, track, part, generation: 1);
                Assert.NotNull(source);
                var phrase = Assert.Single(source!.BuildPhrases());

                // The model input is the exact continuous pitch.
                Assert.Equal(7347.52, phrase.pitches[0], 1);

                var renderer = (DiffSingerRenderer)track.RendererSettings.Renderer;
                var result = renderer.LoadRenderedPitch(phrase);
                Assert.NotNull(result);
                int start = (int)(result.ticks.Length * 0.25);
                int end = (int)(result.ticks.Length * 0.75);
                var tones = Enumerable.Range(start, Math.Max(0, end - start))
                    .Where(i => (result.voiced == null || result.voiced[i]) && result.tones[i] > 0)
                    .Select(i => (double)result.tones[i])
                    .ToArray();
                Assert.NotEmpty(tones);
                Array.Sort(tones);
                double median = tones[tones.Length / 2];
                // Continuous-f0 model. A note-name quantizer would be ~0.475 off.
                Assert.InRange(median, 73.4752 - 0.3, 73.4752 + 0.3);
            } finally {
                Preferences.Default.AdditionalSingerPath = previousSingerPath;
            }
        }
    }
}
