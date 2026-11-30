using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace OpenUtau.Core.Tuning {
    /// <summary>
    /// A reusable tuning system: the tuning math plus the scales owned by it.
    /// Built-in systems have a read-only core configuration but can receive user
    /// scales; user systems are fully editable.
    /// </summary>
    public sealed class UTuningSystem {
        public const int SchemaVersion = 1;

        public string id = string.Empty;
        public string name = string.Empty;
        public UTuningConfig config = new UTuningConfig();
        public List<UScale> scales = new List<UScale>();
        /// <summary>
        /// Scale to use for new projects or a fresh application of this tuning.
        /// Null falls back to <see cref="PreferredScale"/>'s built-in ordering.
        /// </summary>
        public string? defaultScaleId;
        public bool builtin = false;
        /// <summary>True when a built-in system has been edited and must be persisted.</summary>
        public bool overridden = false;
        public string createdAt = string.Empty;
        public string updatedAt = string.Empty;
        public int version = SchemaVersion;

        public UTuningSystem Clone() {
            return new UTuningSystem {
                id = id,
                name = name,
                config = config.Clone(),
                scales = scales.Select(scale => scale.Clone()).ToList(),
                defaultScaleId = defaultScaleId,
                builtin = builtin,
                overridden = overridden,
                createdAt = createdAt,
                updatedAt = updatedAt,
                version = version,
            };
        }

        [JsonIgnore] public string DisplayName => name;
        [JsonIgnore] public int Divisions => config?.divisions ?? 0;

        /// <summary>
        /// The scale a new project or a fresh application of this tuning should
        /// use. An explicit <see cref="defaultScaleId"/> wins; otherwise
        /// Decatonic, then the Uranian diatonic reference, then a conventional
        /// major scale, then the first scale.
        /// </summary>
        public UScale? PreferredScale() {
            return FindScale(defaultScaleId)
                ?? scales.FirstOrDefault(scale => scale.name.Contains("Decatonic", StringComparison.OrdinalIgnoreCase))
                ?? scales.FirstOrDefault(scale => scale.name == "Uranian Diatonic")
                ?? scales.FirstOrDefault(scale => scale.name == "Major")
                ?? scales.FirstOrDefault();
        }

        public List<string> Validate() {
            var issues = new List<string>();
            if (string.IsNullOrWhiteSpace(id)) {
                issues.Add("Tuning system id is required.");
            }
            if (string.IsNullOrWhiteSpace(name)) {
                issues.Add("Tuning system name is required.");
            }
            foreach (string issue in config.Validate()) {
                issues.Add($"Tuning: {issue}");
            }
            var scaleIds = new HashSet<string>();
            foreach (var scale in scales) {
                foreach (string issue in scale.Validate()) {
                    issues.Add($"Scale {scale.id}: {issue}");
                }
                if (!string.IsNullOrWhiteSpace(scale.id) && !scaleIds.Add(scale.id)) {
                    issues.Add($"Duplicate scale id: {scale.id}");
                }
                if (scale.divisions != config.divisions) {
                    issues.Add($"Scale {scale.id} has {scale.divisions} divisions but the tuning has {config.divisions}.");
                }
            }
            return issues;
        }

        [JsonIgnore] public bool IsValid => Validate().Count == 0;

        public UScale? FindScale(string? scaleId) {
            if (string.IsNullOrWhiteSpace(scaleId)) {
                return null;
            }
            return scales.FirstOrDefault(scale => scale.id == scaleId);
        }

        public UScale? FindScaleByName(string? scaleName) {
            if (string.IsNullOrWhiteSpace(scaleName)) {
                return null;
            }
            return scales.FirstOrDefault(scale => scale.name == scaleName);
        }

        public UTuningStamp CreateStamp() {
            return UTuningStamp.From(this);
        }

        public string Signature() {
            return config.Signature();
        }

        public override string ToString() {
            return $"{name} ({config.divisions} divisions, {scales.Count} scales)";
        }
    }
}
