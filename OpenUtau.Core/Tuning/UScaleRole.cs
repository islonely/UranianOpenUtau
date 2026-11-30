using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenUtau.Core.Tuning {
    /// <summary>Stable ids for the roles used by the melody transfer lab.</summary>
    public static class UScaleRoleIds {
        public const string Tonic = "tonic";
        public const string Supertonic = "supertonic";
        public const string Mediant = "mediant";
        public const string Subdominant = "subdominant";
        public const string Dominant = "dominant";
        public const string Submediant = "submediant";
        public const string Leadingtone = "leadingtone";
        public const string Subtonic = "subtonic";

        // Coarser harmonic-function tags for a chord/segment.
        public const string FunctionTonic = "function-tonic";
        public const string FunctionPredominant = "function-predominant";
        public const string FunctionSubdominant = "function-subdominant";
        public const string FunctionDominant = "function-dominant";

        public const string Chromatic = "chromatic";
        public const string Custom = "custom";

        public static readonly string[] DegreeRoles = {
            Tonic, Supertonic, Mediant, Subdominant, Dominant, Submediant, Leadingtone,
        };

        public static readonly string[] FunctionRoles = {
            FunctionTonic, FunctionPredominant, FunctionSubdominant, FunctionDominant,
        };

        static readonly Dictionary<string, string> DisplayNames = new() {
            { Tonic, "Tonic" },
            { Supertonic, "Supertonic" },
            { Mediant, "Mediant" },
            { Subdominant, "Subdominant" },
            { Dominant, "Dominant" },
            { Submediant, "Submediant" },
            { Leadingtone, "Leading tone" },
            { Subtonic, "Subtonic" },
            { FunctionTonic, "Function: tonic" },
            { FunctionPredominant, "Function: predominant" },
            { FunctionSubdominant, "Function: subdominant" },
            { FunctionDominant, "Function: dominant" },
            { Chromatic, "Chromatic" },
            { Custom, "Custom" },
        };

        public static IReadOnlyList<string> All { get; } =
            DegreeRoles.Concat(FunctionRoles).Concat(new[] { Chromatic, Custom }).ToArray();

        public static string DisplayName(string? role) {
            if (string.IsNullOrEmpty(role)) {
                return string.Empty;
            }
            return DisplayNames.TryGetValue(role, out var name) ? name : role;
        }

        public static bool IsKnown(string? role) {
            return !string.IsNullOrEmpty(role) && DisplayNames.ContainsKey(role);
        }

        /// <summary>The degree role for a zero-based scale-degree ordinal.</summary>
        public static string ForOrdinal(int ordinal) {
            return ordinal >= 0 && ordinal < DegreeRoles.Length ? DegreeRoles[ordinal] : Custom;
        }

        /// <summary>The coarse harmonic function of a degree role.</summary>
        public static string FunctionForDegreeRole(string? role) {
            switch (role) {
                case Tonic:
                case Mediant:
                case Submediant:
                    return FunctionTonic;
                case Supertonic:
                case Subdominant:
                    return FunctionSubdominant;
                case Dominant:
                case Leadingtone:
                case Subtonic:
                    return FunctionDominant;
                default:
                    return FunctionTonic;
            }
        }

        /// <summary>The coarse harmonic function of a one-based scale degree.</summary>
        public static string FunctionForDegree(int degree) {
            return FunctionForDegreeRole(ForOrdinal(degree - 1));
        }

        /// <summary>The degree role for a one-based scale degree.</summary>
        public static string DegreeRoleForDegree(int degree) {
            return ForOrdinal(degree - 1);
        }
    }

    /// <summary>Optional role metadata attached to a scale degree.</summary>
    public sealed class UScaleRole {
        public int degree;
        public string role = UScaleRoleIds.Tonic;
        public string? label;
        public int? weight;

        public UScaleRole Clone() {
            return new UScaleRole {
                degree = degree,
                role = role,
                label = label,
                weight = weight,
            };
        }

        public override string ToString() {
            return $"{degree}:{role}";
        }
    }
}
