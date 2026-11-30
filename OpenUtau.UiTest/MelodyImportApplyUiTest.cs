using System;
using System.IO;
using System.Linq;
using OpenUtau.App.ViewModels;
using OpenUtau.Core;
using OpenUtau.Core.Format;
using OpenUtau.Core.Ustx;
using Xunit;
using UstxFormat = OpenUtau.Core.Format.Ustx;

namespace OpenUtau.UiTest {
    public class MelodyImportApplyUiTest {
        [Fact]
        public void RoleBasedImportAppliesANewTrack() {
            HeadlessUi.Run(() => {
                MainWindowTest.InitCore();
                var project = UstxFormat.Create();
                DocManager.Inst.ExecuteCmd(new LoadProjectNotification(project));

                string path = Path.Combine(Path.GetTempPath(),
                    "openutau-ui-melody-" + Guid.NewGuid().ToString("N") + ".mid");
                try {
                    var source = new UProject();
                    var part = new UVoicePart { name = "Melody", trackNo = 0, position = 0 };
                    source.parts.Add(part);
                    int[] midis = { 60, 64, 67, 71, 72 };
                    for (int i = 0; i < midis.Length; i++) {
                        var note = source.CreateNote(midis[i], i * 480, 480);
                        note.lyric = "a";
                        part.notes.Add(note);
                    }
                    MidiWriter.Save(path, source);

                    var vm = new MelodyImportViewModel();
                    vm.LoadFile(path);
                    Assert.True(vm.CanApply, vm.Status + "\n" + vm.PreviewText);
                    Assert.True(vm.Apply(), vm.Status);

                    Assert.Contains(project.tracks, track => track.TrackName == "Melody");
                    var imported = Assert.Single(project.parts.OfType<UVoicePart>());
                    Assert.Equal("Melody", imported.name);
                    Assert.Equal(5, imported.notes.Count);
                    Assert.All(imported.notes, note => {
                        var (_, pitchIndex) = project.Tuning.SplitStep(note.GetStep(project.Tuning));
                        Assert.InRange(pitchIndex, 0, project.Tuning.divisions - 1);
                        Assert.False(note.IsForeign(project.Tuning));
                    });
                } finally {
                    File.Delete(path);
                }
            });
        }
    }
}
