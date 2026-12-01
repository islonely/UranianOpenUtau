using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using OpenUtau.Core;
using OpenUtau.Core.Melody;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace OpenUtau.App.ViewModels {
    public sealed class MelodyPartChoice {
        public UVoicePart Part = new UVoicePart();
        public string Label = string.Empty;
        public override string ToString() => Label;
    }

    public partial class MelodyImportViewModel : ViewModelBase {
        readonly List<UTuningSystem> systems = new();
        readonly List<UScale> scales = new();
        UProject? source;
        MelodyImportResult? result;
        readonly List<MelodyImportResult> allResults = new();
        readonly MelodyImportSettings settings;

        [Reactive] public partial string FilePath { get; set; } = string.Empty;
        [Reactive] public partial string Status { get; set; } = "Choose a MIDI or MusicXML file to begin.";
        [Reactive] public partial string PreviewText { get; set; } = string.Empty;
        [Reactive] public partial bool CanApply { get; set; }

        public ObservableCollection<MelodyPartChoice> SourceParts { get; } = new();
        [Reactive] public partial int SourcePartIndex { get; set; } = -1;
        [Reactive] public partial bool ImportAllTracks { get; set; }
        [Reactive] public partial bool AvoidVoiceCrossing { get; set; }

        public ObservableCollection<string> Systems { get; } = new();
        private int systemIndex = -1;
        public int SystemIndex {
            get => systemIndex;
            set {
                if (systemIndex == value) {
                    return;
                }
                this.RaiseAndSetIfChanged(ref systemIndex, value);
                RefreshScales();
            }
        }

        public ObservableCollection<string> Scales { get; } = new();
        private int scaleIndex = -1;
        public int ScaleIndex {
            get => scaleIndex;
            set {
                if (scaleIndex == value) {
                    return;
                }
                this.RaiseAndSetIfChanged(ref scaleIndex, value);
                RefreshTonics();
            }
        }

        public ObservableCollection<string> TonicLabels { get; } = new();
        [Reactive] public partial int TonicIndex { get; set; } = -1;

        [Reactive] public partial int KeyModeIndex { get; set; }
        public ObservableCollection<string> KeyTonics { get; } = new();
        [Reactive] public partial int KeyTonicIndex { get; set; }
        [Reactive] public partial bool KeyMinor { get; set; }

        [Reactive] public partial int MappingStrategyIndex { get; set; }
        [Reactive] public partial int RoleLayerIndex { get; set; }
        [Reactive] public partial int DirectionIndex { get; set; }
        [Reactive] public partial int RegisterIndex { get; set; }
        [Reactive] public partial int UnmatchedIndex { get; set; }
        [Reactive] public partial int ChromaticIndex { get; set; }
        [Reactive] public partial bool PreviewEnabled { get; set; }

        public MelodyImportViewModel() {
            settings = Preferences.Default.MelodyImport.Clone();
            foreach (string name in MelodyAnalyzer.PitchNames) {
                KeyTonics.Add(name);
            }
            ImportAllTracks = settings.ImportAllTracks;
            AvoidVoiceCrossing = settings.AvoidVoiceCrossing;
            MappingStrategyIndex = (int)settings.MappingStrategy;
            RoleLayerIndex = (int)settings.RoleLayer;
            DirectionIndex = (int)settings.Direction;
            RegisterIndex = (int)settings.Register;
            UnmatchedIndex = (int)settings.UnmatchedRole;
            ChromaticIndex = (int)settings.Chromatic;
            PreviewEnabled = settings.Preview;
            InitializeTargets();
        }

        public void InitializeTargets() {
            var project = DocManager.Inst.Project;
            systems.Clear();
            Systems.Clear();
            foreach (var system in UTuningLibraryManager.Inst.Library.systems) {
                systems.Add(system);
                Systems.Add(system.name);
            }
            int wanted = systems.FindIndex(system => system.id == project.tuningSystemId);
            if (wanted < 0) {
                wanted = systems.FindIndex(system => system.id == UTuningLibrary.DefaultSystemId);
            }
            systemIndex = wanted >= 0 ? wanted : 0;
            this.RaisePropertyChanged(nameof(SystemIndex));
            RefreshScales();
        }

        void RefreshScales() {
            var system = SelectedSystem;
            scales.Clear();
            Scales.Clear();
            scaleIndex = -1;
            if (system != null) {
                foreach (var scale in system.scales) {
                    scales.Add(scale);
                    Scales.Add(scale.name);
                }
                var project = DocManager.Inst.Project;
                int wanted = scales.FindIndex(scale => scale.id == project.activeScaleId);
                if (wanted < 0) {
                    var preferred = system.PreferredScale();
                    wanted = preferred != null ? scales.FindIndex(scale => scale.id == preferred.id) : -1;
                }
                scaleIndex = wanted >= 0 ? wanted : (scales.Count > 0 ? 0 : -1);
            }
            this.RaisePropertyChanged(nameof(ScaleIndex));
            RefreshTonics();
        }

        void RefreshTonics() {
            var system = SelectedSystem;
            TonicLabels.Clear();
            if (system == null) {
                TonicIndex = -1;
                return;
            }
            int divisions = system.config.divisions;
            for (int i = 0; i < divisions; i++) {
                TonicLabels.Add(system.config.LabelForPitchIndex(i));
            }
            int wanted = SelectedScale?.defaultTonic ?? DocManager.Inst.Project.EffectiveTonicPitchIndex;
            if (wanted < 0 || wanted >= divisions) {
                wanted = 0;
            }
            TonicIndex = wanted;
        }

        public UTuningSystem? SelectedSystem =>
            systemIndex >= 0 && systemIndex < systems.Count ? systems[systemIndex] : null;

        public UScale? SelectedScale =>
            scaleIndex >= 0 && scaleIndex < scales.Count ? scales[scaleIndex] : null;

        public UVoicePart? SelectedSourcePart =>
            SourcePartIndex >= 0 && SourcePartIndex < SourceParts.Count
                ? SourceParts[SourcePartIndex].Part
                : null;

        public void LoadFile(string file) {
            try {
                FilePath = file;
                source = MelodyImporter.LoadSource(file);
                SourceParts.Clear();
                var parts = MelodyImporter.GetPitchParts(source);
                foreach (var part in parts) {
                    int count = part.notes.Count(note => !string.Equals(note.lyric, "R", StringComparison.OrdinalIgnoreCase));
                    SourceParts.Add(new MelodyPartChoice {
                        Part = part,
                        Label = $"{part.name} ({Math.Max(1, count)} notes)",
                    });
                }
                var auto = MelodyImporter.ChoosePart(source, settings);
                SourcePartIndex = auto != null ? Math.Max(0, parts.IndexOf(auto)) : (parts.Count > 0 ? 0 : -1);
                Status = parts.Count == 0
                    ? "No pitched tracks were found in the file."
                    : $"Loaded {parts.Count} track(s).";
                Analyze();
            } catch (Exception e) {
                source = null;
                result = null;
                SourceParts.Clear();
                PreviewText = string.Empty;
                CanApply = false;
                Status = e.Message;
            }
        }

        public void Analyze() {
            if (source == null) {
                Status = "Choose a MIDI or MusicXML file first.";
                return;
            }
            var part = SelectedSourcePart;
            var system = SelectedSystem;
            var scale = SelectedScale;
            if (part == null || system == null || scale == null || TonicIndex < 0) {
                Status = "Choose a source track and a target scale.";
                return;
            }

            settings.TrackMode = MelodyTrackMode.Specific;
            settings.TrackIndex = SourcePartIndex;
            settings.KeyMode = KeyModeIndex == 1 ? MelodyKeyMode.Fixed : MelodyKeyMode.Auto;
            settings.FixedKeyTonic = KeyTonicIndex;
            settings.FixedKeyMinor = KeyMinor;
            settings.MappingStrategy = (MelodyMappingStrategy)MappingStrategyIndex;
            settings.RoleLayer = (MelodyRoleLayer)RoleLayerIndex;
            settings.Direction = (MelodyDirectionPolicy)DirectionIndex;
            settings.Register = (MelodyRegisterPolicy)RegisterIndex;
            settings.UnmatchedRole = (MelodyFallbackPolicy)UnmatchedIndex;
            settings.Chromatic = (MelodyFallbackPolicy)ChromaticIndex;
            settings.Preview = PreviewEnabled;
            settings.ImportAllTracks = ImportAllTracks;
            settings.AvoidVoiceCrossing = AvoidVoiceCrossing;

            try {
                allResults.Clear();
                if (ImportAllTracks) {
                    foreach (var choice in SourceParts) {
                        allResults.Add(MelodyImporter.Import(
                            source, choice.Part, FilePath, settings, system, scale, TonicIndex));
                    }
                    MelodyVoiceLeading.Apply(allResults.Select(item => item.Mapping),
                        system.config, settings.AvoidVoiceCrossing);
                    result = allResults.FirstOrDefault();
                    BuildPreviewAll();
                    int mapped = allResults.Sum(item => item.Mapping.Notes.Count(note => !note.Skipped));
                    CanApply = mapped > 0;
                    Status = CanApply
                        ? $"Ready: {mapped} note(s) across {allResults.Count} track(s)."
                        : "No notes could be mapped with the current settings.";
                } else {
                    result = MelodyImporter.Import(source, part, FilePath, settings, system, scale, TonicIndex);
                    MelodyVoiceLeading.Apply(new[] { result!.Mapping }, system.config, settings.AvoidVoiceCrossing);
                    BuildPreview();
                    CanApply = result.Mapping.Notes.Any(note => !note.Skipped);
                    Status = CanApply
                        ? $"Ready: {result.Mapping.Notes.Count(note => !note.Skipped)} note(s) mapped."
                        : "No notes could be mapped with the current settings.";
                }
            } catch (Exception e) {
                result = null;
                allResults.Clear();
                PreviewText = string.Empty;
                CanApply = false;
                Status = e.Message;
            }
            this.RaisePropertyChanged(nameof(CanApply));
        }

        void BuildPreview() {
            if (result == null) {
                PreviewText = string.Empty;
                return;
            }
            var lines = new List<string> {
                $"Source: {FilePath}",
                $"Target: {SelectedSystem?.name} · {SelectedScale?.name} · tonic {TonicLabels.ElementAtOrDefault(TonicIndex) ?? "?"}",
            };
            foreach (var section in result.Analysis.KeySections) {
                lines.Add($"Key: {section.Name} (confidence {section.Confidence:0.00})");
            }
            lines.Add($"Notes: {result.Analysis.AnalyzedNotes.Count}, skipped: {result.Mapping.SkippedCount}, flagged: {result.Mapping.FlaggedCount}");
            foreach (string warning in result.Mapping.Warnings.Concat(result.Analysis.Warnings)) {
                lines.Add("Warning: " + warning);
            }
            lines.Add(string.Empty);
            foreach (var note in result.Mapping.Notes.Take(300)) {
                lines.Add(NoteLine(note));
            }
            if (result.Mapping.Notes.Count > 300) {
                lines.Add($"… {result.Mapping.Notes.Count - 300} more note(s) not shown.");
            }
            PreviewText = string.Join(Environment.NewLine, lines);
        }

        string NoteLine(MappedMelodyNote note) {
            string sourceName = MelodyAnalyzer.PitchNames[UTuningConfig.Mod(note.Source.Midi, 12)] + (note.Source.Midi / 12 - 1);
            string target = note.Skipped
                ? "skipped"
                : $"{note.PitchIndex} (step {note.Step}, {note.Frequency:0.00} Hz)";
            string harmony = note.Analyzed.HasHarmony
                ? $"  [{note.Analyzed.RomanNumeral} {note.Analyzed.FunctionRole}]"
                : string.Empty;
            string flags = note.Flags.Count > 0 ? " [" + string.Join(", ", note.Flags) + "]" : string.Empty;
            return $"{sourceName}  {note.Analyzed.DegreeName} {note.Analyzed.DegreeRole}{harmony}  ->  {target}{flags}";
        }

        void BuildPreviewAll() {
            if (allResults.Count == 0) {
                PreviewText = string.Empty;
                return;
            }
            var lines = new List<string> {
                $"Source: {FilePath}",
                $"Target: {SelectedSystem?.name} · {SelectedScale?.name} · tonic {TonicLabels.ElementAtOrDefault(TonicIndex) ?? "?"}",
                $"Importing all {allResults.Count} track(s).",
            };
            foreach (var item in allResults) {
                lines.Add(string.Empty);
                lines.Add($"Track: {item.SourcePart.name}  ({item.Analysis.AnalyzedNotes.Count} notes, skipped {item.Mapping.SkippedCount}, flagged {item.Mapping.FlaggedCount})");
                foreach (var section in item.Analysis.KeySections) {
                    lines.Add($"  Key: {section.Name} (confidence {section.Confidence:0.00})");
                }
                foreach (string warning in item.Mapping.Warnings.Concat(item.Analysis.Warnings)) {
                    lines.Add("  Warning: " + warning);
                }
                foreach (var note in item.Mapping.Notes.Take(40)) {
                    lines.Add("  " + NoteLine(note));
                }
                if (item.Mapping.Notes.Count > 40) {
                    lines.Add($"  … {item.Mapping.Notes.Count - 40} more note(s)");
                }
            }
            PreviewText = string.Join(Environment.NewLine, lines);
        }

        public bool Apply() {
            if (result == null) {
                Analyze();
            }
            var system = SelectedSystem;
            var scale = SelectedScale;
            if (result == null || system == null || scale == null || !CanApply) {
                Status = "Analyze a melody with at least one mapped note first.";
                return false;
            }
            try {
                var project = DocManager.Inst.Project;
                DocManager.Inst.StartUndoGroup("command.import.melody");
                if (project.tuningSystemId != system.id
                        || project.activeScaleId != scale.id
                        || project.EffectiveTonicPitchIndex != TonicIndex
                        || !project.Tuning.Signature().Equals(system.config.Signature(), StringComparison.Ordinal)) {
                    DocManager.Inst.ExecuteCmd(new ChangeTuningCommand(project, system, scale.id, TonicIndex));
                }

                var imports = ImportAllTracks && allResults.Count > 0
                    ? allResults
                    : new List<MelodyImportResult> { result };
                var template = project.tracks.FirstOrDefault(candidate => candidate.Singer != null)
                    ?? project.tracks.FirstOrDefault();
                int total = 0;
                for (int i = 0; i < imports.Count; i++) {
                    var import = imports[i];
                    var part = MelodyImporter.BuildPart(project, import.Mapping, settings);
                    part.name = imports.Count == 1 ? "Melody" : $"Melody {i + 1}";
                    var track = new UTrack(project) { TrackNo = project.tracks.Count };
                    if (template?.Singer != null) {
                        track.Singer = template.Singer;
                    }
                    if (template != null) {
                        track.RendererSettings = template.RendererSettings.Clone();
                    }
                    track.TrackName = part.name;
                    part.trackNo = track.TrackNo;
                    part.AfterLoad(project, track);
                    DocManager.Inst.ExecuteCmd(new AddTrackCommand(project, track));
                    DocManager.Inst.ExecuteCmd(new AddPartCommand(project, part));
                    total += import.Mapping.Notes.Count(note => !note.Skipped);
                }
                DocManager.Inst.EndUndoGroup();

                if (settings.RememberOverrides) {
                    Preferences.Default.MelodyImport = settings.Clone();
                    Preferences.Save();
                }
                Status = $"Imported {total} note(s) across {imports.Count} track(s).";
                return true;
            } catch (Exception e) {
                DocManager.Inst.EndUndoGroup();
                Status = e.Message;
                return false;
            }
        }
    }
}
