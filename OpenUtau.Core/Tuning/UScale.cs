using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace OpenUtau.Core.Tuning {
    /// <summary>
    /// A scale owned by one tuning system. Degrees are relative to the scale's
    /// tonic within a period, so transposition changes membership without
    /// changing the interval pattern.
    /// </summary>
    public sealed class UScale {
        public const int SchemaVersion = 1;

        public string id = string.Empty;
        public string name = string.Empty;
        public int divisions = 17;
        public int[] degrees = Array.Empty<int>();
        /// <summary>Optional role metadata (degree/function tags) used by the melody lab.</summary>
        public List<UScaleRole>? roles;
        public int defaultTonic = 0;
        public bool builtin = false;
        public int version = SchemaVersion;

        [JsonIgnore] public int NoteCount => degrees.Length;
        [JsonIgnore] public string DisplayName => name;

        public UScale Clone() {
            return new UScale {
                id = id,
                name = name,
                divisions = divisions,
                degrees = (int[])degrees.Clone(),
                roles = roles?.Select(role => role.Clone()).ToList(),
                defaultTonic = defaultTonic,
                builtin = builtin,
                version = version,
            };
        }

        public List<string> Validate() {
            var issues = new List<string>();
            if (string.IsNullOrWhiteSpace(id)) {
                issues.Add("Scale id is required.");
            }
            if (string.IsNullOrWhiteSpace(name)) {
                issues.Add("Scale name is required.");
            }
            if (divisions < UTuningConfig.MinDivisions || divisions > UTuningConfig.MaxDivisions) {
                issues.Add("Scale division count is outside the supported range.");
            }
            if (degrees == null || degrees.Length < 1 || degrees.Length > divisions) {
                issues.Add($"Select between 1 and {divisions} pitch degrees.");
            } else {
                if (degrees.Distinct().Count() != degrees.Length) {
                    issues.Add("Scale degrees must be distinct.");
                }
                if (degrees.Any(d => d < 0 || d >= divisions)) {
                    issues.Add($"Scale degrees must be between 0 and {divisions - 1}.");
                }
            }
            if (defaultTonic < 0 || defaultTonic >= divisions) {
                issues.Add("Default tonic must be a valid pitch index.");
            }
            if (roles != null) {
                foreach (var role in roles) {
                    if (role == null) {
                        issues.Add("Scale roles must not be null.");
                        continue;
                    }
                    if (role.degree < 0 || role.degree >= divisions) {
                        issues.Add($"Role degree {role.degree} is outside this scale.");
                    }
                    if (string.IsNullOrWhiteSpace(role.role)) {
                        issues.Add("A scale role must have a role id.");
                    }
                }
            }
            return issues;
        }

        [JsonIgnore] public bool IsValid => Validate().Count == 0;

        public UScale Normalized() {
            int[] normalizedDegrees = NormalizeDegrees(degrees, divisions);
            return new UScale {
                id = id,
                name = name.Trim(),
                divisions = divisions,
                degrees = normalizedDegrees,
                roles = roles?
                    .Where(role => normalizedDegrees.Contains(role.degree))
                    .Select(role => role.Clone())
                    .ToList(),
                defaultTonic = UTuningConfig.Mod(defaultTonic, divisions),
                builtin = builtin,
                version = version,
            };
        }

        public IEnumerable<UScaleRole> RolesForDegree(int degree) {
            return roles?.Where(role => role.degree == degree) ?? Enumerable.Empty<UScaleRole>();
        }

        public string? PrimaryRoleForDegree(int degree) {
            return RolesForDegree(degree).Select(role => role.role).FirstOrDefault();
        }

        public bool Contains(int absolutePitchIndex, int tonic) {
            int relative = RelativeDegree(absolutePitchIndex, tonic, divisions);
            return degrees.Contains(relative);
        }

        public int[] AbsoluteDegrees(int tonic) {
            return NormalizeDegrees(
                degrees.Select(d => UTuningConfig.Mod(d + tonic, divisions)),
                divisions);
        }

        /// <summary>Wrap-inclusive interval pattern, including the return to the tonic.</summary>
        public int[] ScaleIntervals() {
            return IntervalsFromDegrees(degrees, divisions);
        }

        public string IntervalPattern() {
            return string.Join(" ", ScaleIntervals());
        }

        public static int[] NormalizeDegrees(IEnumerable<int>? source, int divisions) {
            if (source == null) {
                return Array.Empty<int>();
            }
            return source
                .Where(d => d >= 0 && d < divisions)
                .Distinct()
                .OrderBy(d => d)
                .ToArray();
        }

        public static int RelativeDegree(int absolutePitchIndex, int tonic, int divisions) {
            return UTuningConfig.Mod(absolutePitchIndex - tonic, divisions);
        }

        public static int AbsoluteDegree(int relative, int tonic, int divisions) {
            return UTuningConfig.Mod(relative + tonic, divisions);
        }

        public static int[] IntervalsFromDegrees(int[] degrees, int divisions) {
            var sorted = NormalizeDegrees(degrees, divisions);
            if (sorted.Length == 0) {
                return Array.Empty<int>();
            }
            if (sorted.Length == 1) {
                return new[] { divisions };
            }
            var intervals = new int[sorted.Length];
            for (int i = 0; i < sorted.Length; i++) {
                int next = i == sorted.Length - 1 ? sorted[0] + divisions : sorted[i + 1];
                intervals[i] = next - sorted[i];
            }
            return intervals;
        }

        public static int IntervalTotal(int[] intervals) {
            return intervals.Sum();
        }

        public static string FormatIntervalPattern(int[] intervals) {
            return string.Join(" ", intervals);
        }

        /// <summary>
        /// Parse a user-entered interval pattern such as "2 2 1 2 2 2 1".
        /// The final interval wraps back to the tonic, so the total must equal
        /// the tuning's division count.
        /// </summary>
        public static UScalePatternResult ParseIntervalPattern(string? text, int divisions) {
            var issues = new List<string>();
            var tokens = (text ?? string.Empty)
                .Trim()
                .Split(new[] { ' ', '\t', ',', ';', '·' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) {
                issues.Add("Enter interval steps, for example 2 2 1 2 2 2 1.");
                return new UScalePatternResult(Array.Empty<int>(), Array.Empty<int>(), 0, issues);
            }
            if (tokens.Length > divisions) {
                issues.Add($"A scale can have at most {divisions} steps.");
            }
            var intervals = new List<int>();
            foreach (string token in tokens) {
                if (!int.TryParse(token, out int value) || value < 1) {
                    issues.Add($"“{token}” is not a positive whole number of steps.");
                    continue;
                }
                intervals.Add(value);
            }
            int total = IntervalTotal(intervals.ToArray());
            if (intervals.Count == tokens.Length && total != divisions) {
                issues.Add($"Intervals total {total}, but this tuning has {divisions} divisions per period.");
            }
            if (issues.Count > 0) {
                return new UScalePatternResult(Array.Empty<int>(), intervals.ToArray(), total, issues);
            }
            int[] degrees = DegreesFromIntervals(intervals.ToArray(), divisions);
            return new UScalePatternResult(degrees, intervals.ToArray(), total, issues);
        }

        public static int[] DegreesFromIntervals(int[] intervals, int divisions) {
            if (intervals.Length == 0) {
                return Array.Empty<int>();
            }
            if (intervals.Any(i => i < 1)) {
                return Array.Empty<int>();
            }
            if (IntervalTotal(intervals) != divisions) {
                return Array.Empty<int>();
            }
            var degrees = new List<int> { 0 };
            int position = 0;
            for (int i = 0; i < intervals.Length - 1; i++) {
                position += intervals[i];
                if (position >= divisions) {
                    return Array.Empty<int>();
                }
                degrees.Add(position);
            }
            return NormalizeDegrees(degrees, divisions);
        }

        public override string ToString() {
            return $"{name} ({degrees.Length} degrees, {divisions} divisions)";
        }
    }

    public sealed class UScalePatternResult {
        public readonly int[] Degrees;
        public readonly int[] Intervals;
        public readonly int Total;
        public readonly List<string> Issues;

        public UScalePatternResult(int[] degrees, int[] intervals, int total, List<string> issues) {
            Degrees = degrees;
            Intervals = intervals;
            Total = total;
            Issues = issues;
        }

        public bool IsValid => Issues.Count == 0;
    }
}
