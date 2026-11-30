using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenUtau.Core.Tuning {
    /// <summary>
    /// Built-in and user tuning systems. Built-in systems ship with the app but
    /// can be edited; an edited built-in is persisted as an override and can be
    /// reset to its code-defined defaults. User systems and user scales attached
    /// to built-ins are also persisted.
    /// </summary>
    public sealed class UTuningLibrary {
        public const int FormatVersion = 1;
        public const string DefaultSystemId = "builtin-17-edt";
        public const string TwelveEdoSystemId = "builtin-12-edo";

        static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions {
            IncludeFields = true,
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
        };

        public List<UTuningSystem> systems = new List<UTuningSystem>();

        public UTuningLibrary() { }

        public static UTuningLibrary CreateDefault() {
            var library = new UTuningLibrary();
            library.AddBuiltins();
            return library;
        }

        public UTuningSystem? Find(string? id) {
            if (string.IsNullOrWhiteSpace(id)) {
                return null;
            }
            return systems.FirstOrDefault(system => system.id == id);
        }

        public UTuningSystem? FindByName(string? name) {
            if (string.IsNullOrWhiteSpace(name)) {
                return null;
            }
            return systems.FirstOrDefault(system => system.name == name);
        }

        public UTuningSystem DefaultSystem() {
            return Find(DefaultSystemId)
                ?? systems.FirstOrDefault()
                ?? throw new InvalidOperationException("The tuning library has no systems.");
        }

        public IReadOnlyList<UTuningSystem> Builtins =>
            systems.Where(system => system.builtin).ToList();

        public IReadOnlyList<UTuningSystem> UserSystems =>
            systems.Where(system => !system.builtin).ToList();

        public UTuningSystem AddUserSystem(UTuningSystem system) {
            var copy = system.Clone();
            copy.builtin = false;
            if (string.IsNullOrWhiteSpace(copy.id)) {
                copy.id = $"user-tuning-{Guid.NewGuid():N}";
            }
            if (!string.IsNullOrWhiteSpace(copy.name)) {
                copy.name = copy.name.Trim();
            }
            copy.createdAt = string.IsNullOrEmpty(copy.createdAt) ? NowIso() : copy.createdAt;
            copy.updatedAt = NowIso();
            foreach (var scale in copy.scales) {
                scale.builtin = false;
                scale.divisions = copy.config.divisions;
                if (scale.roles != null) {
                    scale.roles = scale.roles.Where(role => scale.degrees.Contains(role.degree)).ToList();
                }
            }
            if (copy.defaultScaleId != null && copy.FindScale(copy.defaultScaleId) == null) {
                copy.defaultScaleId = null;
            }
            EnsureUniqueId(copy.id);
            var issues = copy.Validate();
            if (issues.Count > 0) {
                throw new ArgumentException(string.Join(" ", issues));
            }
            systems.Add(copy);
            return copy;
        }

        public UTuningSystem UpdateUserSystem(UTuningSystem system) {
            var existing = Find(system.id)
                ?? throw new ArgumentException($"Unknown tuning system: {system.id}");
            var copy = system.Clone();
            copy.builtin = existing.builtin;
            copy.overridden = existing.builtin;
            copy.createdAt = existing.createdAt;
            copy.updatedAt = NowIso();
            foreach (var scale in copy.scales) {
                scale.divisions = copy.config.divisions;
                if (scale.roles != null) {
                    scale.roles = scale.roles.Where(role => scale.degrees.Contains(role.degree)).ToList();
                }
            }
            if (copy.defaultScaleId != null && copy.FindScale(copy.defaultScaleId) == null) {
                copy.defaultScaleId = null;
            }
            var issues = copy.Validate();
            if (issues.Count > 0) {
                throw new ArgumentException(string.Join(" ", issues));
            }
            int index = systems.IndexOf(existing);
            systems[index] = copy;
            return copy;
        }

        public bool DeleteUserSystem(string id) {
            var existing = Find(id);
            if (existing == null || existing.builtin) {
                return false;
            }
            return systems.Remove(existing);
        }

        public UScale AddScale(string systemId, UScale scale) {
            var system = Find(systemId)
                ?? throw new ArgumentException($"Unknown tuning system: {systemId}");
            var copy = scale.Clone();
            copy.builtin = false;
            copy.divisions = system.config.divisions;
            if (copy.roles != null) {
                copy.roles = copy.roles.Where(role => copy.degrees.Contains(role.degree)).ToList();
            }
            if (string.IsNullOrWhiteSpace(copy.id)) {
                copy.id = $"user-scale-{Guid.NewGuid():N}";
            }
            if (system.scales.Any(existing => existing.id == copy.id)) {
                throw new ArgumentException($"Duplicate scale id: {copy.id}");
            }
            var issues = copy.Validate();
            if (issues.Count > 0) {
                throw new ArgumentException(string.Join(" ", issues));
            }
            system.scales.Add(copy);
            system.updatedAt = NowIso();
            if (system.builtin) {
                system.overridden = true;
            }
            return copy;
        }

        public UScale UpdateScale(string systemId, UScale scale) {
            var system = Find(systemId)
                ?? throw new ArgumentException($"Unknown tuning system: {systemId}");
            var existing = system.FindScale(scale.id)
                ?? throw new ArgumentException($"Unknown scale: {scale.id}");
            var copy = scale.Clone();
            copy.builtin = existing.builtin;
            copy.divisions = system.config.divisions;
            if (copy.roles != null) {
                copy.roles = copy.roles.Where(role => copy.degrees.Contains(role.degree)).ToList();
            }
            var issues = copy.Validate();
            if (issues.Count > 0) {
                throw new ArgumentException(string.Join(" ", issues));
            }
            int index = system.scales.IndexOf(existing);
            system.scales[index] = copy;
            system.updatedAt = NowIso();
            if (system.builtin) {
                system.overridden = true;
            }
            return copy;
        }

        public bool DeleteScale(string systemId, string scaleId) {
            var system = Find(systemId);
            var scale = system?.FindScale(scaleId);
            if (system == null || scale == null) {
                return false;
            }
            bool removed = system.scales.Remove(scale);
            if (removed) {
                if (system.defaultScaleId == scaleId) {
                    system.defaultScaleId = null;
                }
                system.updatedAt = NowIso();
                if (system.builtin) {
                    system.overridden = true;
                }
            }
            return removed;
        }

        /// <summary>
        /// Mark a scale as the default for its tuning system. A freshly
        /// created/applied project uses this scale when none is chosen.
        /// </summary>
        public UTuningSystem SetDefaultScale(string systemId, string? scaleId) {
            var system = Find(systemId)
                ?? throw new ArgumentException($"Unknown tuning system: {systemId}");
            if (scaleId != null && system.FindScale(scaleId) == null) {
                throw new ArgumentException($"Unknown scale: {scaleId}");
            }
            system.defaultScaleId = scaleId;
            system.updatedAt = NowIso();
            if (system.builtin) {
                system.overridden = true;
            }
            return system;
        }

        /// <summary>Restore a built-in system to its code-defined defaults.</summary>
        public bool ResetBuiltin(string id) {
            var existing = Find(id);
            if (existing == null || !existing.builtin) {
                return false;
            }
            var reset = CreateBuiltin(id);
            if (reset == null) {
                return false;
            }
            reset.builtin = true;
            reset.overridden = false;
            reset.createdAt = existing.createdAt;
            reset.updatedAt = NowIso();
            int index = systems.IndexOf(existing);
            systems[index] = reset;
            return true;
        }

        public string ToJson() {
            return JsonSerializer.Serialize(ToData(), JsonOptions);
        }

        public static UTuningLibrary FromJson(string json) {
            var data = JsonSerializer.Deserialize<UTuningLibraryData>(json, JsonOptions)
                ?? throw new FormatException("Could not parse the tuning library.");
            if (data.version > FormatVersion) {
                throw new FormatException($"Tuning library version {data.version} is newer than supported ({FormatVersion}).");
            }
            var library = CreateDefault();
            foreach (var system in data.builtinOverrides ?? new List<UTuningSystem>()) {
                var existing = library.Find(system.id);
                if (existing == null || !existing.builtin) {
                    continue;
                }
                var copy = system.Clone();
                copy.builtin = true;
                copy.overridden = true;
                foreach (var scale in copy.scales) {
                    scale.divisions = copy.config.divisions;
                }
                int index = library.systems.IndexOf(existing);
                library.systems[index] = copy;
            }
            foreach (var system in data.userSystems ?? new List<UTuningSystem>()) {
                if (system.builtin) {
                    // Built-in core definitions are code-defined; ignore stale copies.
                    continue;
                }
                if (library.systems.Any(existing => existing.id == system.id)) {
                    continue;
                }
                var copy = system.Clone();
                copy.builtin = false;
                foreach (var scale in copy.scales) {
                    scale.builtin = false;
                    scale.divisions = copy.config.divisions;
                }
                library.systems.Add(copy);
            }
            if (data.userScales != null) {
                foreach (var pair in data.userScales) {
                    var system = library.Find(pair.Key);
                    if (system == null) {
                        continue;
                    }
                    foreach (var scale in pair.Value) {
                        if (system.scales.Any(existing => existing.id == scale.id)) {
                            continue;
                        }
                        var copy = scale.Clone();
                        copy.builtin = false;
                        copy.divisions = system.config.divisions;
                        system.scales.Add(copy);
                    }
                }
            }
            return library;
        }

        public UTuningLibraryData ToData() {
            var data = new UTuningLibraryData {
                version = FormatVersion,
                builtinOverrides = systems
                    .Where(system => system.builtin && system.overridden)
                    .Select(system => system.Clone())
                    .ToList(),
                userSystems = systems
                    .Where(system => !system.builtin)
                    .Select(system => system.Clone())
                    .ToList(),
                userScales = new Dictionary<string, List<UScale>>(),
            };
            foreach (var system in systems.Where(system => system.builtin && !system.overridden)) {
                var userScales = system.scales
                    .Where(scale => !scale.builtin)
                    .Select(scale => scale.Clone())
                    .ToList();
                if (userScales.Count > 0) {
                    data.userScales[system.id] = userScales;
                }
            }
            return data;
        }

        public UTuningLibrary Clone() {
            var clone = new UTuningLibrary {
                systems = systems.Select(system => system.Clone()).ToList(),
            };
            return clone;
        }

        void EnsureUniqueId(string id) {
            if (systems.Any(system => system.id == id)) {
                throw new ArgumentException($"Duplicate tuning system id: {id}");
            }
        }

        void AddBuiltins() {
            systems.Clear();
            AddBuiltin(CreateSeventeenEdt());
            AddBuiltin(CreateTwelveEdo());
            AddBuiltin(CreateSimple(
                "builtin-17-edo", "17-EDO", "tuning-17-edo", 17, UTuningMode.Period, 2.0, null));
            AddBuiltin(CreateSimple(
                "builtin-19-edt", "19-EDT", "tuning-19-edt", 19, UTuningMode.Period, 3.0, null));
            AddBuiltin(CreateSimple(
                "builtin-27-edt", "27-EDT", "tuning-27-edt", 27, UTuningMode.Period, 3.0, null));
            AddBuiltin(CreateSimple(
                "builtin-27-100c", "27 × 100¢", "tuning-27-100c", 27, UTuningMode.Step, null, 100.0));
            AddBuiltin(CreateSimple(
                "builtin-53-edo", "53-EDO", "tuning-53-edo", 53, UTuningMode.Period, 2.0, null));
        }

        static UTuningSystem? CreateBuiltin(string id) {
            switch (id) {
                case "builtin-17-edt":
                    return CreateSeventeenEdt();
                case "builtin-12-edo":
                    return CreateTwelveEdo();
                case "builtin-17-edo":
                    return CreateSimple("builtin-17-edo", "17-EDO", "tuning-17-edo", 17, UTuningMode.Period, 2.0, null);
                case "builtin-19-edt":
                    return CreateSimple("builtin-19-edt", "19-EDT", "tuning-19-edt", 19, UTuningMode.Period, 3.0, null);
                case "builtin-27-edt":
                    return CreateSimple("builtin-27-edt", "27-EDT", "tuning-27-edt", 27, UTuningMode.Period, 3.0, null);
                case "builtin-27-100c":
                    return CreateSimple("builtin-27-100c", "27 × 100¢", "tuning-27-100c", 27, UTuningMode.Step, null, 100.0);
                case "builtin-53-edo":
                    return CreateSimple("builtin-53-edo", "53-EDO", "tuning-53-edo", 53, UTuningMode.Period, 2.0, null);
                default:
                    return null;
            }
        }

        void AddBuiltin(UTuningSystem system) {
            system.builtin = true;
            system.createdAt = NowIso();
            system.updatedAt = system.createdAt;
            systems.Add(system);
        }

        static UTuningSystem CreateSeventeenEdt() {
            var system = CreateBase(
                "builtin-17-edt", "17-EDT", UTuningConfig.CreateSeventeenEdt());
            AddGenericScales(system);
            AddScale(system, "uranian-diatonic", "Uranian Diatonic", new[] { 0, 3, 5, 8, 10, 13, 15 },
                roleIds: new[] {
                    UScaleRoleIds.Tonic, UScaleRoleIds.Supertonic, UScaleRoleIds.Mediant,
                    UScaleRoleIds.Subdominant, UScaleRoleIds.Dominant,
                    UScaleRoleIds.Submediant, UScaleRoleIds.Leadingtone,
                });
            AddScale(system, "uranian-pentatonic", "Uranian Pentatonic", new[] { 0, 3, 5, 10, 13 });
            AddScale(system, "open-triad", "Open Triad", new[] { 0, 4, 7, 10, 13 });
            return system;
        }

        static UTuningSystem CreateTwelveEdo() {
            var system = CreateBase(
                "builtin-12-edo", "12-EDO", UTuningConfig.CreateStandardTwelveEdo());
            AddGenericScales(system);
            AddScale(system, "major", "Major", new[] { 0, 2, 4, 5, 7, 9, 11 }, defaultTonic: 3,
                roleIds: UScaleRoleIds.DegreeRoles);
            AddScale(system, "natural-minor", "Natural Minor", new[] { 0, 2, 3, 5, 7, 8, 10 }, defaultTonic: 0,
                roleIds: new[] {
                    UScaleRoleIds.Tonic, UScaleRoleIds.Supertonic, UScaleRoleIds.Mediant,
                    UScaleRoleIds.Subdominant, UScaleRoleIds.Dominant,
                    UScaleRoleIds.Submediant, UScaleRoleIds.Subtonic,
                });
            return system;
        }

        static UTuningSystem CreateSimple(
                string systemId, string name, string configId, int divisions,
                UTuningMode mode, double? periodRatio, double? stepCents) {
            var config = new UTuningConfig {
                id = configId,
                name = name,
                divisions = divisions,
                mode = mode,
                periodRatio = periodRatio,
                stepCents = stepCents,
                referencePitchIndex = 0,
                referencePeriod = 0,
                referenceFrequency = 440.0,
                labeling = "alpha",
                colorSeed = 0.37,
                version = UTuningConfig.SchemaVersion,
            };
            var system = CreateBase(systemId, name, config);
            AddGenericScales(system);
            return system;
        }

        static UTuningSystem CreateBase(string systemId, string name, UTuningConfig config) {
            return new UTuningSystem {
                id = systemId,
                name = name,
                config = config,
                scales = new List<UScale>(),
                builtin = true,
                version = UTuningSystem.SchemaVersion,
            };
        }

        static void AddGenericScales(UTuningSystem system) {
            int divisions = system.config.divisions;
            AddScale(system, "single", "Single Degree", new[] { 0 });
            AddScale(system, "all", $"All {divisions} Degrees", Enumerable.Range(0, divisions).ToArray());
            if (divisions >= 4) {
                AddScale(system, "even", "Even Steps", Enumerable.Range(0, divisions).Where(i => i % 2 == 0).ToArray());
            }
        }

        static void AddScale(UTuningSystem system, string slug, string name, int[] degrees,
                int defaultTonic = 0, string[]? roleIds = null) {
            system.scales.Add(new UScale {
                id = $"{system.id}-{slug}",
                name = name,
                divisions = system.config.divisions,
                degrees = degrees,
                roles = RoleList(degrees, roleIds),
                defaultTonic = defaultTonic,
                builtin = true,
                version = UScale.SchemaVersion,
            });
        }

        static List<UScaleRole>? RoleList(int[] degrees, string[]? roleIds) {
            if (roleIds == null || roleIds.Length != degrees.Length) {
                return null;
            }
            return degrees
                .Select((degree, index) => new UScaleRole { degree = degree, role = roleIds[index] })
                .ToList();
        }

        static string NowIso() {
            return DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        }
    }

    public sealed class UTuningLibraryData {
        public int version = UTuningLibrary.FormatVersion;
        public List<UTuningSystem>? builtinOverrides = new List<UTuningSystem>();
        public List<UTuningSystem>? userSystems = new List<UTuningSystem>();
        public Dictionary<string, List<UScale>>? userScales = new Dictionary<string, List<UScale>>();
    }
}
