using System;
using System.Collections.Generic;
using System.IO;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Core.Tuning {
    /// <summary>
    /// Owns the persisted tuning-system library. Built-in systems always come
    /// from code; the file stores user systems and user scales attached to
    /// built-in systems.
    /// </summary>
    public sealed class UTuningLibraryManager : SingletonBase<UTuningLibraryManager> {
        readonly string filePath;

        public UTuningLibrary Library { get; private set; } = UTuningLibrary.CreateDefault();

        public UTuningLibraryManager() : this(PathManager.Inst.TuningsFilePath) { }

        public UTuningLibraryManager(string filePath) {
            this.filePath = filePath;
            Load();
        }

        public string FilePath => filePath;

        public void Load() {
            try {
                if (File.Exists(filePath)) {
                    Library = UTuningLibrary.FromJson(File.ReadAllText(filePath));
                } else {
                    Library = UTuningLibrary.CreateDefault();
                }
            } catch (Exception e) {
                Log.Error(e, $"Failed to load tuning library: {filePath}");
                Library = UTuningLibrary.CreateDefault();
            }
        }

        public void Save() {
            try {
                string? directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory)) {
                    Directory.CreateDirectory(directory);
                }
                string temp = filePath + ".tmp";
                File.WriteAllText(temp, Library.ToJson());
                File.Move(temp, filePath, overwrite: true);
            } catch (Exception e) {
                Log.Error(e, $"Failed to save tuning library: {filePath}");
            }
        }

        public UTuningSystem AddUserSystem(UTuningSystem system) {
            var added = Library.AddUserSystem(system);
            Save();
            return added;
        }

        public UTuningSystem UpdateUserSystem(UTuningSystem system) {
            var updated = Library.UpdateUserSystem(system);
            Save();
            return updated;
        }

        public bool DeleteUserSystem(string id) {
            bool removed = Library.DeleteUserSystem(id);
            if (removed) {
                Save();
            }
            return removed;
        }

        public bool ResetBuiltin(string id) {
            bool reset = Library.ResetBuiltin(id);
            if (reset) {
                Save();
            }
            return reset;
        }

        public UScale AddScale(string systemId, UScale scale) {
            var added = Library.AddScale(systemId, scale);
            Save();
            return added;
        }

        public UScale UpdateScale(string systemId, UScale scale) {
            var updated = Library.UpdateScale(systemId, scale);
            Save();
            return updated;
        }

        public bool DeleteScale(string systemId, string scaleId) {
            bool removed = Library.DeleteScale(systemId, scaleId);
            if (removed) {
                Save();
            }
            return removed;
        }

        public UTuningSystem SetDefaultScale(string systemId, string? scaleId) {
            var system = Library.SetDefaultScale(systemId, scaleId);
            Save();
            return system;
        }

        public UTuningSystem DefaultSystem() {
            return Library.DefaultSystem();
        }

        public UTuningSystem? Find(string? id) {
            return Library.Find(id);
        }

        public IReadOnlyList<UTuningSystem> Builtins => Library.Builtins;

        public IReadOnlyList<UTuningSystem> UserSystems => Library.UserSystems;
    }
}
