using Avalonia.Controls;
using OpenUtau.App.Views;
using Xunit;

namespace OpenUtau.UiTest {
    public class TuningManagerUiTest {
        [Fact]
        public void TuningManagerOpensWithoutErrors() {
            HeadlessUi.Run(() => {
                MainWindowTest.InitCore();
                HeadlessUi.Errors.Clear();
                var dialog = new TuningManagerDialog {
                    Width = 900,
                    Height = 640,
                };
                try {
                    dialog.Show();
                    HeadlessUi.Flush();
                    var errors = HeadlessUi.Errors.Snapshot();
                    Assert.True(errors.Count == 0, "Errors reported:\n" + string.Join("\n", errors));
                } finally {
                    dialog.Close();
                }
            });
        }
    }
}
