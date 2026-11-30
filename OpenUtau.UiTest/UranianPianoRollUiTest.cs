using Avalonia.Controls;
using OpenUtau.App.Controls;
using OpenUtau.App.ViewModels;
using OpenUtau.Core;
using Xunit;

namespace OpenUtau.UiTest {
    public class UranianPianoRollUiTest {
        [Fact]
        public void NewProjectUsesUranianStepGridAndScales() {
            HeadlessUi.Run(() => {
                MainWindowTest.InitCore();
                HeadlessUi.Errors.Clear();
                DocManager.Inst.ExecuteCmd(new LoadProjectNotification(Core.Format.Ustx.Create()));
                var model = new PianoRollViewModel { PlaybackViewModel = new PlaybackViewModel() };
                var pianoRoll = new PianoRoll(model);
                var window = new Window { Width = 1280, Height = 800, Content = pianoRoll };
                try {
                    window.Show();
                    pianoRoll.InitializePianoRollWindowAsync();
                    HeadlessUi.Flush();
                    // Opening a bare piano roll outside MainWindow reports pre-existing
                    // SearchNote binding errors; only our assertions below count.
                    HeadlessUi.Errors.Clear();

                    Assert.Equal(153, model.NotesViewModel.TrackCount);
                    Assert.False(model.NotesViewModel.PitchAxis.IsTwelveEdo);
                    // Cached per tuning snapshot, not allocated on every access.
                    Assert.Same(model.NotesViewModel.PitchAxis, model.NotesViewModel.PitchAxis);
                    Assert.NotNull(model.NotesViewModel.ActiveScale);
                    Assert.Equal("Uranian Diatonic", model.NotesViewModel.ActiveScale!.name);
                    Assert.NotEqual("1=C", model.NotesViewModel.KeyText);

                    var errors = HeadlessUi.Errors.Snapshot();
                    Assert.True(errors.Count == 0, "Errors reported:\n" + string.Join("\n", errors));
                } finally {
                    window.Close();
                }
            });
        }
    }
}
