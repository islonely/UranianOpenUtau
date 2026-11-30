using System;
using System.IO;
using System.Linq;
using OpenUtau.Core.Tuning;
using Xunit;

namespace OpenUtau.App.ViewModels {
    public class TuningManagerViewModelTest {
        [Fact]
        public void UserSystemAndScaleCanBeCreatedAndPersisted() {
            string directory = Path.Combine(Path.GetTempPath(), "openutau-tunings-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(directory, "tunings.json");
            try {
                var manager = new UTuningLibraryManager(path);
                var vm = new TuningManagerViewModel(manager);
                Assert.Equal(UTuningLibrary.DefaultSystemId, vm.SelectedSystem!.id);

                vm.NewSystem();
                Assert.False(vm.SelectedSystem!.builtin);
                vm.EditName = "My System";
                vm.EditDivisions = 17;
                vm.EditModeIndex = 0;
                vm.EditPeriodRatio = "3";
                vm.SaveSystem();
                Assert.Equal("My System", vm.SelectedSystem!.name);

                vm.NewScale();
                Assert.NotNull(vm.SelectedScale);
                vm.EditScaleName = "My Scale";
                vm.EditScalePattern = "3 2 3 2 3 2 2";
                vm.EditScaleTonic = 0;
                vm.SaveScale();
                Assert.Contains(vm.Scales, scale => scale.name == "My Scale");

                var reloaded = new UTuningLibraryManager(path);
                var system = reloaded.Find(vm.SelectedSystem!.id);
                Assert.NotNull(system);
                Assert.Contains(system!.scales, scale => scale.name == "My Scale");
            } finally {
                if (Directory.Exists(directory)) {
                    Directory.Delete(directory, true);
                }
            }
        }
    }
}
