using System;
using System.IO;
using System.Linq;
using System.Text;
using OpenUtau.Classic;
using OpenUtau.Core.Pipeline;
using OpenUtau.Core.Render;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Ustx;
using Xunit;

namespace OpenUtau.Core {
    /// <summary>
    /// End-to-end smoke test with a real Classic voicebank: a 17-EDT note must
    /// reach the renderer as its exact continuous pitch (A4 = 440 Hz), not the
    /// nearest 12-EDO note and not a sine fallback.
    ///
    /// Opt-in, because it needs a voicebank on disk:
    /// <code>
    /// OPENUTAU_TEST_CLASSIC_SINGER="C:\...\Singers\My Voicebank" dotnet run --project OpenUtau.Test
    /// </code>
    /// Skipped when the variable is unset, so CI and everyday runs are unaffected.
    /// </summary>
    [Collection(RenderSingletonCollection.Name)]
    public class RealSingerPitchSmokeTest {
        [Fact]
        public void ClassicSingerReceivesExactUranianPitch() {
            string? voicebankPath = Environment.GetEnvironmentVariable("OPENUTAU_TEST_CLASSIC_SINGER");
            if (string.IsNullOrEmpty(voicebankPath)
                    || !File.Exists(Path.Combine(voicebankPath, "character.txt"))) {
                Assert.Skip("Set OPENUTAU_TEST_CLASSIC_SINGER to a Classic voicebank folder containing character.txt to run this live test.");
            }

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            VoicebankLoader.IsTest = true;
            var voicebank = new Voicebank {
                File = Path.Combine(voicebankPath!, "character.txt"),
                BasePath = voicebankPath!,
            };
            VoicebankLoader.LoadVoicebank(voicebank);
            using var singer = new ClassicSinger(voicebank);
            singer.EnsureLoaded();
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
            track.RendererSettings.Renderer = new WorldlineRenderer(version: 10);
            var part = new UVoicePart { trackNo = 0, position = 0 };
            project.parts.Add(part);

            // Step 0 of the default 17-EDT is A4 = 440 Hz (MIDI 69).
            var note = project.CreateNote(69, 0, 480);
            note.SetStep(project.Tuning, 0);
            note.SyncTuning(project.Tuning);
            note.placedTuning = UTuningStamp.From(project.Tuning);
            note.lyric = "a";
            note.ExtendedDuration = 480;
            part.notes.Add(note);

            var oto = singer.Otos.FirstOrDefault(oto => File.Exists(oto.File)) ?? singer.Otos.First();
            var phoneme = new UPhoneme { position = 0, phoneme = oto.Alias, Parent = note };
            part.phonemes.Add(phoneme);
            phoneme.Validate(new ValidateOptions(), project, track, part, note);
            Assert.False(phoneme.Error, phoneme.ErrorException?.Message);

            var source = PhraseSource.FromPart(project, track, part, generation: 1);
            Assert.NotNull(source);
            var phrase = Assert.Single(source!.BuildPhrases());
            Assert.NotSame(SineRenderer.Instance, phrase.renderer);

            // The real singer path receives the exact continuous pitch, not a
            // 12-EDO-rounded note and not the sine fallback.
            Assert.Equal(69.0, note.AdjustedTone, 6);
            Assert.Equal(6900, phrase.pitches[0], 1);
        }
    }
}
