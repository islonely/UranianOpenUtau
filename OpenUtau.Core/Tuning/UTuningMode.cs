namespace OpenUtau.Core.Tuning {
    /// <summary>
    /// How a tuning's authoritative parameters are stored.
    /// </summary>
    public enum UTuningMode {
        /// <summary>The period ratio is authoritative; cents per step is derived.</summary>
        Period,
        /// <summary>The cents per step is authoritative; the period ratio is derived.</summary>
        Step,
    }
}
