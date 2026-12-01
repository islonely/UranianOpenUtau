namespace OpenUtau.Core.Melody {
    public enum MelodyTrackMode { Auto, Specific }
    public enum MelodyKeyMode { Auto, Fixed }
    public enum MelodyRoleLayer { DegreeOnly, DegreeAndFunction }
    public enum MelodyMappingStrategy { RoleFirst, DegreeFirst, Hybrid }
    public enum MelodyDirectionPolicy { Nearest, PreferUp, PreferDown, FollowContour, Off }
    public enum MelodyRegisterPolicy { NearestToSource, PeriodToPeriod, Clamped }
    public enum MelodyFallbackPolicy { Nearest, Chromatic, KeepFrequency, Skip, Flag }
    public enum MelodyReanchorPolicy { PerNote, PerPhrase, Never }

    /// <summary>
    /// Persisted defaults for the role-based melody import. Every policy has a
    /// sensible default so the import can run without prompting, and the user
    /// can change any of them later in Preferences or the import dialog.
    /// </summary>
    public sealed class MelodyImportSettings {
        public MelodyTrackMode TrackMode = MelodyTrackMode.Auto;
        public int TrackIndex = -1;

        public MelodyKeyMode KeyMode = MelodyKeyMode.Auto;
        public int FixedKeyTonic = 0;
        public bool FixedKeyMinor = false;

        public MelodyRoleLayer RoleLayer = MelodyRoleLayer.DegreeOnly;
        public MelodyMappingStrategy MappingStrategy = MelodyMappingStrategy.RoleFirst;
        public MelodyDirectionPolicy Direction = MelodyDirectionPolicy.Nearest;
        public MelodyRegisterPolicy Register = MelodyRegisterPolicy.NearestToSource;
        public MelodyFallbackPolicy UnmatchedRole = MelodyFallbackPolicy.Nearest;
        public MelodyFallbackPolicy Chromatic = MelodyFallbackPolicy.Nearest;
        public MelodyReanchorPolicy Reanchor = MelodyReanchorPolicy.PerNote;
        public int MaxLeapSteps = 0;

        public bool ImportAllTracks = false;
        public bool AvoidVoiceCrossing = true;
        public bool CarryLyrics = true;
        public bool CarryVelocity = true;
        public bool CarryDuration = true;
        public bool Preview = true;
        public int LowConfidenceThreshold = 60;
        public bool RememberOverrides = true;

        public MelodyImportSettings Clone() {
            return new MelodyImportSettings {
                TrackMode = TrackMode,
                TrackIndex = TrackIndex,
                KeyMode = KeyMode,
                FixedKeyTonic = FixedKeyTonic,
                FixedKeyMinor = FixedKeyMinor,
                RoleLayer = RoleLayer,
                MappingStrategy = MappingStrategy,
                Direction = Direction,
                Register = Register,
                UnmatchedRole = UnmatchedRole,
                Chromatic = Chromatic,
                Reanchor = Reanchor,
                MaxLeapSteps = MaxLeapSteps,
                ImportAllTracks = ImportAllTracks,
                AvoidVoiceCrossing = AvoidVoiceCrossing,
                CarryLyrics = CarryLyrics,
                CarryVelocity = CarryVelocity,
                CarryDuration = CarryDuration,
                Preview = Preview,
                LowConfidenceThreshold = LowConfidenceThreshold,
                RememberOverrides = RememberOverrides,
            };
        }
    }
}
