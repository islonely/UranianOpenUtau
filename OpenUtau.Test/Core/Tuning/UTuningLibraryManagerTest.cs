using System;
using System.IO;
using Xunit;

namespace OpenUtau.Core.Tuning {
    public class UTuningLibraryManagerTest {
        [Fact]
        public void UserSystemsPersistAcrossManagerInstances() {
            string directory = Path.Combine(Path.GetTempPath(), "openutau-tunings-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(directory, "tunings.json");
            try {
                var first = new UTuningLibraryManager(path);
                Assert.NotEmpty(first.Builtins);
                first.AddUserSystem(new UTuningSystem {
                    id = "user-persisted",
                    name = "Persisted",
                    config = UTuningConfig.CreateSeventeenEdt(),
                });
                Assert.True(File.Exists(path));

                var second = new UTuningLibraryManager(path);
                var restored = second.Find("user-persisted");
                Assert.NotNull(restored);
                Assert.Equal("Persisted", restored!.name);
                Assert.Equal(17, restored.config.divisions);
            } finally {
                if (Directory.Exists(directory)) {
                    Directory.Delete(directory, true);
                }
            }
        }

        [Fact]
        public void CorruptFileFallsBackToBuiltins() {
            string directory = Path.Combine(Path.GetTempPath(), "openutau-tunings-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(directory, "tunings.json");
            try {
                Directory.CreateDirectory(directory);
                File.WriteAllText(path, "{ not valid json");
                var manager = new UTuningLibraryManager(path);
                Assert.NotEmpty(manager.Builtins);
                Assert.Equal(UTuningLibrary.DefaultSystemId, manager.DefaultSystem().id);
            } finally {
                if (Directory.Exists(directory)) {
                    Directory.Delete(directory, true);
                }
            }
        }
    }
}
