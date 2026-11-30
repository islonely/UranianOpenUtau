using System.Linq;
using Xunit;

namespace OpenUtau.Core.Tuning {
    public class UTuningLibraryTest {
        [Fact]
        public void DefaultLibraryHasSeventeenEdtAsDefault() {
            var library = UTuningLibrary.CreateDefault();
            var defaultSystem = library.DefaultSystem();
            Assert.Equal(UTuningLibrary.DefaultSystemId, defaultSystem.id);
            Assert.Equal(17, defaultSystem.config.divisions);
            Assert.Equal(3.0, defaultSystem.config.PeriodRatio(), 12);
            Assert.Contains(defaultSystem.scales, s => s.name == "Uranian Diatonic");
            Assert.Contains(defaultSystem.scales, s => s.name == "Uranian Pentatonic");
            Assert.Contains(defaultSystem.scales, s => s.name == "Open Triad");
        }

        [Fact]
        public void TwelveEdoHasMajorAndMinorBuiltIn() {
            var library = UTuningLibrary.CreateDefault();
            var twelveEdo = library.Find(UTuningLibrary.TwelveEdoSystemId);
            Assert.NotNull(twelveEdo);
            var major = twelveEdo!.scales.First(s => s.name == "Major");
            var minor = twelveEdo.scales.First(s => s.name == "Natural Minor");
            Assert.Equal(new[] { 0, 2, 4, 5, 7, 9, 11 }, major.degrees);
            Assert.Equal(new[] { 0, 2, 3, 5, 7, 8, 10 }, minor.degrees);
            Assert.Equal(3, major.defaultTonic);
            Assert.Equal(0, minor.defaultTonic);
        }

        [Fact]
        public void UserSystemsAndScalesCanBeCreatedAndDeleted() {
            var library = UTuningLibrary.CreateDefault();
            var system = library.AddUserSystem(new UTuningSystem {
                id = "user-17-edt",
                name = "My 17-EDT",
                config = UTuningConfig.CreateSeventeenEdt(),
            });
            Assert.False(system.builtin);
            var scale = library.AddScale(system.id, new UScale {
                id = "user-scale",
                name = "My Scale",
                divisions = 17,
                degrees = new[] { 0, 2, 5, 9 },
                defaultTonic = 0,
            });
            Assert.False(scale.builtin);
            Assert.True(library.DeleteScale(system.id, scale.id));
            Assert.True(library.DeleteUserSystem(system.id));
            Assert.Null(library.Find(system.id));
        }

        [Fact]
        public void BuiltInCoreCanBeEditedPersistedAndReset() {
            var library = UTuningLibrary.CreateDefault();
            var builtin = library.Find(UTuningLibrary.TwelveEdoSystemId)!;
            var copy = builtin.Clone();
            copy.name = "My 12-EDO";
            var updated = library.UpdateUserSystem(copy);

            Assert.True(updated.builtin);
            Assert.True(updated.overridden);
            Assert.Equal("My 12-EDO", library.Find(UTuningLibrary.TwelveEdoSystemId)!.name);

            var restored = UTuningLibrary.FromJson(library.ToJson());
            Assert.Equal("My 12-EDO", restored.Find(UTuningLibrary.TwelveEdoSystemId)!.name);
            Assert.True(restored.Find(UTuningLibrary.TwelveEdoSystemId)!.overridden);

            Assert.True(restored.ResetBuiltin(UTuningLibrary.TwelveEdoSystemId));
            Assert.Equal("12-EDO", restored.Find(UTuningLibrary.TwelveEdoSystemId)!.name);
            Assert.False(restored.Find(UTuningLibrary.TwelveEdoSystemId)!.overridden);
        }

        [Fact]
        public void JsonRoundTripKeepsUserSystemsAndUserScalesOnBuiltins() {
            var library = UTuningLibrary.CreateDefault();
            library.AddUserSystem(new UTuningSystem {
                id = "user-custom",
                name = "Custom",
                config = new UTuningConfig {
                    id = "tuning-custom",
                    name = "Custom",
                    divisions = 19,
                    mode = UTuningMode.Step,
                    periodRatio = null,
                    stepCents = 88.0,
                },
            });
            library.AddScale(UTuningLibrary.TwelveEdoSystemId, new UScale {
                id = "user-12-edo-scale",
                name = "User 12-EDO Scale",
                divisions = 12,
                degrees = new[] { 0, 3, 6, 9 },
            });

            string json = library.ToJson();
            var restored = UTuningLibrary.FromJson(json);

            var user = restored.Find("user-custom");
            Assert.NotNull(user);
            Assert.Equal(19, user!.config.divisions);
            Assert.Equal(88.0, user.config.StepCents(), 9);

            var twelveEdo = restored.Find(UTuningLibrary.TwelveEdoSystemId)!;
            Assert.Contains(twelveEdo.scales, s => s.id == "user-12-edo-scale");
            Assert.Contains(twelveEdo.scales, s => s.builtin && s.name == "Major");
        }

        [Fact]
        public void ExplicitDefaultScaleWinsOverNameHeuristicsAndRoundTrips() {
            var library = UTuningLibrary.CreateDefault();
            var system = library.Find(UTuningLibrary.DefaultSystemId)!;
            library.AddScale(system.id, new UScale {
                id = "user-math",
                name = "Math",
                divisions = 17,
                degrees = new[] { 0, 2, 4, 5, 7, 8, 9, 11, 13, 15 },
            });
            library.SetDefaultScale(system.id, "user-math");

            Assert.True(system.overridden);
            Assert.Equal("user-math", system.PreferredScale()!.id);

            var restored = UTuningLibrary.FromJson(library.ToJson());
            var restoredSystem = restored.Find(UTuningLibrary.DefaultSystemId)!;
            Assert.Equal("user-math", restoredSystem.defaultScaleId);
            Assert.Equal("user-math", restoredSystem.PreferredScale()!.id);

            // Deleting the default scale clears the pointer and falls back safely.
            restored.DeleteScale(restoredSystem.id, "user-math");
            Assert.Null(restoredSystem.defaultScaleId);
            Assert.NotNull(restoredSystem.PreferredScale());
        }

        [Fact]
        public void StampMatchesMathAndIgnoresName() {
            var system = UTuningLibrary.CreateDefault().DefaultSystem();
            var stamp = system.CreateStamp();
            Assert.True(stamp.Matches(system.config));
            var renamed = system.config.Clone();
            renamed.name = "Renamed";
            Assert.True(stamp.Matches(renamed));
            renamed.divisions = 19;
            Assert.False(stamp.Matches(renamed));
        }
    }
}
