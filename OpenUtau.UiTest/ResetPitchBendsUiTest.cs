using System.Linq;
using OpenUtau.Core;
using OpenUtau.Core.Editing;
using OpenUtau.Core.Format;
using OpenUtau.Core.Ustx;
using Xunit;

namespace OpenUtau.UiTest {
    public class ResetPitchBendsUiTest {
        [Fact]
        public void ResetPitchBendsFlattensNotesAndPitd() {
            HeadlessUi.Run(() => {
                MainWindowTest.InitCore();
                var project = Ustx.Create();
                var part = new UVoicePart { name = "A", trackNo = 0, position = 0, duration = 960 };
                project.parts.Add(part);

                var note = project.CreateNote(69, 0, 480);
                note.SetStep(project.Tuning, 8);
                note.SyncTuning(project.Tuning);
                part.notes.Add(note);

                var descriptor = project.expressions[Ustx.PITD];
                var pitd = new UCurve(descriptor) {
                    xs = { 0, 480, 960 },
                    ys = { 300, -250, 300 },
                };
                part.curves.Add(pitd);

                DocManager.Inst.ExecuteCmd(new LoadProjectNotification(project));
                new ResetPitchBends().Run(project, part, part.notes.ToList(), DocManager.Inst);

                Assert.All(note.pitch.data, point => Assert.Equal(0, point.Y));
                // PITD is flattened over the selected note's range; values outside
                // the selection are intentionally preserved.
                for (int x = 0; x <= note.End; x += 5) {
                    Assert.Equal(0, pitd.Sample(x));
                }
            });
        }
    }
}
