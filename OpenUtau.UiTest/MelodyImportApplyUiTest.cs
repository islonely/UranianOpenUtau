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

        [Fact]
        public void ImportAllTracksCreatesOneMelodyTrackPerPart() {
            HeadlessUi.Run(() => {
                MainWindowTest.InitCore();
                var project = UstxFormat.Create();
                DocManager.Inst.ExecuteCmd(new LoadProjectNotification(project));

                string path = Path.Combine(Path.GetTempPath(),
                    "openutau-ui-melody-all-" + Guid.NewGuid().ToString("N") + ".mid");
                try {
                    var source = new UProject();
                    source.tracks.Add(new UTrack("Harmony") { TrackNo = 1 });
                    var melody = new UVoicePart { name = "Melody", trackNo = 0, position = 0 };
                    var harmony = new UVoicePart { name = "Harmony", trackNo = 1, position = 0 };
                    source.parts.Add(melody);
                    source.parts.Add(harmony);
                    int[] roots = { 60, 62, 64 };
                    for (int i = 0; i < roots.Length; i++) {
                        var melodyNote = source.CreateNote(roots[i], i * 480, 480);
                        melodyNote.lyric = "a";
                        melody.notes.Add(melodyNote);
                        foreach (int offset in new[] { 0, 4, 7 }) {
                            var harmonyNote = source.CreateNote(roots[i] + offset, i * 480, 480);
                            harmonyNote.lyric = "a";
                            harmony.notes.Add(harmonyNote);
                        }
                    }
                    MidiWriter.Save(path, source);

                    var vm = new MelodyImportViewModel { ImportAllTracks = true };
                    vm.LoadFile(path);
                    Assert.True(vm.CanApply, vm.Status + "\n" + vm.PreviewText);
                    Assert.True(vm.Apply(), vm.Status);

                    Assert.Equal(2, project.tracks.Count(track => track.TrackName.StartsWith("Melody")));
                    Assert.Equal(2, project.parts.OfType<UVoicePart>().Count());
                } finally {
                    File.Delete(path);
                }
            });
        }
    }
}
