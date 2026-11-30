using System;

namespace OpenUtau.Core.Tuning {
    /// <summary>
    /// Provenance record for a note: the tuning system it was placed in.
    /// It is metadata only; it does not influence the sounding pitch.
    /// </summary>
    public sealed class UTuningStamp {
        public string id = string.Empty;
        public string name = string.Empty;
        public int divisions;
        public string signature = string.Empty;

        public static UTuningStamp From(UTuningSystem system) {
            return new UTuningStamp {
                id = system.id,
                name = system.name,
                divisions = system.config.divisions,
                signature = system.config.Signature(),
            };
        }

        public static UTuningStamp From(UTuningConfig config) {
            return new UTuningStamp {
                id = config.id,
                name = config.name,
                divisions = config.divisions,
                signature = config.Signature(),
            };
        }

        public bool Matches(UTuningConfig config) {
            return signature == config.Signature();
        }

        public bool Matches(UTuningSystem system) {
            return signature == system.config.Signature();
        }

        public UTuningStamp Clone() {
            return new UTuningStamp {
                id = id,
                name = name,
                divisions = divisions,
                signature = signature,
            };
        }

        public override string ToString() {
            return $"{name} ({divisions} divisions)";
        }
    }
}
