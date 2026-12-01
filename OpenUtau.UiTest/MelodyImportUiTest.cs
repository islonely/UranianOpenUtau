using System.Linq;
using Avalonia.Controls;
using OpenUtau.App.Views;
using Xunit;

namespace OpenUtau.UiTest {
    public class MelodyImportUiTest {
        [Fact]
        public void MelodyImportDialogOpensWithoutErrors() {
            HeadlessUi.Run(() => {
                MainWindowTest.InitCore();
                HeadlessUi.Errors.Clear();
                var dialog = new MelodyImportDialog {
                    Width = 1000,
                    Height = 720,
                };
                try {
                    dialog.Show();
                    HeadlessUi.Flush();
                    var preview = dialog.FindControl<Avalonia.Controls.TextBox>("PreviewBox");
                    Assert.NotNull(preview);
                    Assert.True(preview!.Bounds.Height > 40,
                        $"Preview box should fill the available height, was {preview.Bounds.Height}.");
                    var errors = HeadlessUi.Errors.Snapshot();
                    Assert.True(errors.Count == 0, "Errors reported:\n" + string.Join("\n", errors));
                } finally {
                    dialog.Close();
                }
            });
        }
    }
}
