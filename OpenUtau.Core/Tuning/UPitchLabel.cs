using System;

namespace OpenUtau.Core.Tuning {
    /// <summary>
    /// Deterministic, bijective base-26 pitch labels:
    /// 1 -> A, 26 -> Z, 27 -> AA, 53 -> BA, 703 -> AAA.
    /// </summary>
    public static class UPitchLabel {
        const int A = 'A';

        /// <summary>Convert a 1-based pitch number to its label.</summary>
        public static string ForPitchNumber(int pitchNumber) {
            if (pitchNumber < 1) {
                throw new ArgumentOutOfRangeException(nameof(pitchNumber), "Pitch number must be positive.");
            }
            int n = pitchNumber;
            var label = string.Empty;
            while (n > 0) {
                int remainder = (n - 1) % 26;
                label = (char)(A + remainder) + label;
                n = (n - 1) / 26;
            }
            return label;
        }

        /// <summary>Convert a zero-based pitch index to its label.</summary>
        public static string ForPitchIndex(int pitchIndex) {
            return ForPitchNumber(pitchIndex + 1);
        }

        /// <summary>Parse a label back to a 1-based pitch number, or null.</summary>
        public static int? NumberFromLabel(string? label) {
            if (string.IsNullOrWhiteSpace(label)) {
                return null;
            }
            string upper = label.Trim().ToUpperInvariant();
            int value = 0;
            foreach (char c in upper) {
                if (c < 'A' || c > 'Z') {
                    return null;
                }
                value = value * 26 + (c - A + 1);
            }
            return value;
        }

        /// <summary>All labels for a tuning with the given division count.</summary>
        public static string[] Labels(int divisions) {
            if (divisions < 1) {
                throw new ArgumentOutOfRangeException(nameof(divisions));
            }
            var labels = new string[divisions];
            for (int i = 0; i < divisions; i++) {
                labels[i] = ForPitchIndex(i);
            }
            return labels;
        }
    }
}
