using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using OpenUtau.Core;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Ustx;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace OpenUtau.App.ViewModels {
    public partial class TuningManagerViewModel : ViewModelBase {
        readonly UTuningLibraryManager manager;

        public ObservableCollection<UTuningSystem> Systems { get; } = new();
        public ObservableCollection<UScale> Scales { get; } = new();
        public IReadOnlyList<string> Modes { get; } = new[] { "Period ratio", "Cents per step" };

        private UTuningSystem? selectedSystem;
        private UScale? selectedScale;

        public UTuningSystem? SelectedSystem {
            get => selectedSystem;
            set {
                this.RaiseAndSetIfChanged(ref selectedSystem, value);
                LoadSelectedSystem();
            }
        }

        public UScale? SelectedScale {
            get => selectedScale;
            set {
                this.RaiseAndSetIfChanged(ref selectedScale, value);
                LoadSelectedScale();
            }
        }

        [Reactive] public partial string EditName { get; set; } = string.Empty;
        [Reactive] public partial int EditDivisions { get; set; } = 17;
        [Reactive] public partial int EditModeIndex { get; set; }
        [Reactive] public partial string EditPeriodRatio { get; set; } = "3";
        [Reactive] public partial string EditStepCents { get; set; } = string.Empty;
        [Reactive] public partial int EditReferencePitchIndex { get; set; }
        [Reactive] public partial int EditReferencePeriod { get; set; }
        [Reactive] public partial double EditReferenceFrequency { get; set; } = 440;
        [Reactive] public partial double EditColorSeed { get; set; } = 0.37;

        [Reactive] public partial string EditScaleName { get; set; } = string.Empty;
        private string editScalePattern = string.Empty;
        public string EditScalePattern {
            get => editScalePattern;
            set {
                this.RaiseAndSetIfChanged(ref editScalePattern, value);
                UpdateScalePreview();
            }
        }
        [Reactive] public partial string EditScalePatternInfo { get; set; } = string.Empty;
        private string editScaleRoles = string.Empty;
        public string EditScaleRoles {
            get => editScaleRoles;
            set {
                this.RaiseAndSetIfChanged(ref editScaleRoles, value);
                UpdateScalePreview();
            }
        }
        [Reactive] public partial int EditScaleTonic { get; set; }
        public ObservableCollection<ScaleDegreeChip> EditScaleDegrees { get; } = new();
        [Reactive] public partial string Error { get; set; } = string.Empty;
        [Reactive] public partial string ScaleError { get; set; } = string.Empty;

        public bool IsCoreEditable => SelectedSystem != null;
        public bool IsScaleEditable => SelectedScale != null;
        public bool CanDeleteSystem => SelectedSystem != null && !SelectedSystem.builtin;
        public bool CanDeleteScale => SelectedScale != null;
        public bool CanResetSystem => SelectedSystem != null && SelectedSystem.builtin;
        public bool CanSetDefaultScale => SelectedSystem != null && SelectedScale != null;
        public bool IsSelectedScaleDefault =>
            SelectedSystem?.defaultScaleId != null && SelectedSystem.defaultScaleId == SelectedScale?.id;

        public TuningManagerViewModel() : this(UTuningLibraryManager.Inst) { }

        public TuningManagerViewModel(UTuningLibraryManager manager) {
            this.manager = manager;
            RefreshSystems(manager.DefaultSystem().id);
        }

        public void UpdateScalePreview() {
            EditScaleDegrees.Clear();
            if (SelectedSystem == null) {
                EditScalePatternInfo = string.Empty;
                return;
            }
            int divisions = SelectedSystem.config.divisions;
            var result = UScale.ParseIntervalPattern(EditScalePattern, divisions);
            string[] roles = SplitRoles();
            for (int i = 0; i < result.Degrees.Length; i++) {
                string role = i < roles.Length && roles[i] != "-" ? roles[i] : string.Empty;
                EditScaleDegrees.Add(new ScaleDegreeChip(result.Degrees[i].ToString(), result.Degrees[i] == 0, role));
            }
            EditScalePatternInfo = result.IsValid
                ? $"{result.Degrees.Length} degrees · intervals total {result.Total}/{divisions}"
                : string.Join(" ", result.Issues);
        }

        string[] SplitRoles() {
            return string.IsNullOrWhiteSpace(EditScaleRoles)
                ? Array.Empty<string>()
                : EditScaleRoles.Split(new[] { ' ', '\t', ',', ';', '·' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public void UseDegreeRoles() {
            if (SelectedSystem == null) {
                return;
            }
            var result = UScale.ParseIntervalPattern(EditScalePattern, SelectedSystem.config.divisions);
            if (!result.IsValid) {
                ScaleError = string.Join(" ", result.Issues);
                return;
            }
            EditScaleRoles = string.Join(" ", result.Degrees.Select((degree, index) =>
                index < UScaleRoleIds.DegreeRoles.Length ? UScaleRoleIds.DegreeRoles[index] : "-"));
        }

        public void RefreshSystems(string? selectId = null) {
            string? keep = selectId ?? SelectedSystem?.id;
            Systems.Clear();
            foreach (var system in manager.Library.systems) {
                Systems.Add(system);
            }
            SelectedSystem = Systems.FirstOrDefault(system => system.id == keep)
                ?? Systems.FirstOrDefault();
        }

        void LoadSelectedSystem() {
            var system = SelectedSystem;
            if (system == null) {
                Scales.Clear();
                SelectedScale = null;
                return;
            }
            EditName = system.name;
            EditDivisions = system.config.divisions;
            EditModeIndex = system.config.mode == UTuningMode.Step ? 1 : 0;
            EditPeriodRatio = system.config.periodRatio?.ToString("R", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            EditStepCents = system.config.stepCents?.ToString("R", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            EditReferencePitchIndex = system.config.referencePitchIndex;
            EditReferencePeriod = system.config.referencePeriod;
            EditReferenceFrequency = system.config.referenceFrequency;
            EditColorSeed = system.config.colorSeed;
            Error = string.Empty;
            RefreshScales();
            this.RaisePropertyChanged(nameof(IsCoreEditable));
            this.RaisePropertyChanged(nameof(CanDeleteSystem));
            this.RaisePropertyChanged(nameof(CanResetSystem));
        }

        public void RefreshScales() {
            string? keep = SelectedScale?.id;
            Scales.Clear();
            if (SelectedSystem != null) {
                foreach (var scale in SelectedSystem.scales) {
                    Scales.Add(scale);
                }
            }
            SelectedScale = Scales.FirstOrDefault(scale => scale.id == keep)
                ?? SelectedSystem?.PreferredScale()
                ?? Scales.FirstOrDefault();
        }

        void LoadSelectedScale() {
            var scale = SelectedScale;
            if (scale == null) {
                EditScaleName = string.Empty;
                EditScalePattern = string.Empty;
                EditScaleRoles = string.Empty;
                EditScaleTonic = 0;
                EditScaleDegrees.Clear();
                EditScalePatternInfo = string.Empty;
                ScaleError = string.Empty;
                this.RaisePropertyChanged(nameof(CanSetDefaultScale));
                this.RaisePropertyChanged(nameof(IsSelectedScaleDefault));
                return;
            }
            EditScaleName = scale.name;
            EditScalePattern = scale.IntervalPattern();
            bool hasRoles = scale.roles != null && scale.roles.Count > 0;
            EditScaleRoles = hasRoles
                ? string.Join(" ", scale.degrees.Select(degree =>
                    scale.PrimaryRoleForDegree(degree) ?? "-"))
                : string.Join(" ", scale.degrees.Select((degree, index) =>
                    index < UScaleRoleIds.DegreeRoles.Length ? UScaleRoleIds.ForOrdinal(index) : "-"));
            EditScaleTonic = scale.defaultTonic;
            UpdateScalePreview();
            ScaleError = string.Empty;
            this.RaisePropertyChanged(nameof(IsScaleEditable));
            this.RaisePropertyChanged(nameof(CanDeleteScale));
            this.RaisePropertyChanged(nameof(CanSetDefaultScale));
            this.RaisePropertyChanged(nameof(IsSelectedScaleDefault));
        }

        public void SetDefaultScale() {
            if (SelectedSystem == null || SelectedScale == null) {
                return;
            }
            manager.SetDefaultScale(SelectedSystem.id, SelectedScale.id);
            this.RaisePropertyChanged(nameof(IsSelectedScaleDefault));
            Error = $"“{SelectedScale.name}” is now the default scale for {SelectedSystem.name}.";
        }

        public void NewSystem() {
            var system = manager.AddUserSystem(new UTuningSystem {
                id = $"user-tuning-{Guid.NewGuid():N}",
                name = "New Tuning",
                config = UTuningConfig.CreateSeventeenEdt(),
            });
            RefreshSystems(system.id);
        }

        public void DuplicateSystem() {
            if (SelectedSystem == null) {
                return;
            }
            var copy = SelectedSystem.Clone();
            copy.id = $"user-tuning-{Guid.NewGuid():N}";
            copy.name = SelectedSystem.name + " copy";
            copy.builtin = false;
            copy.createdAt = string.Empty;
            copy.updatedAt = string.Empty;
            foreach (var scale in copy.scales) {
                scale.id = $"user-scale-{Guid.NewGuid():N}";
                scale.builtin = false;
            }
            var added = manager.AddUserSystem(copy);
            RefreshSystems(added.id);
        }

        public void DeleteSystem() {
            if (SelectedSystem == null || SelectedSystem.builtin) {
                return;
            }
            manager.DeleteUserSystem(SelectedSystem.id);
            RefreshSystems();
        }

        public void ResetSystem() {
            if (SelectedSystem == null || !SelectedSystem.builtin) {
                return;
            }
            if (manager.ResetBuiltin(SelectedSystem.id)) {
                RefreshSystems(SelectedSystem.id);
                Error = "Restored the shipped default for this tuning preset.";
            }
        }

        public void SaveSystem() {
            if (SelectedSystem == null) {
                return;
            }
            var config = BuildConfigFromEdits(EditDivisions);
            if (config == null) {
                return;
            }
            var system = SelectedSystem.Clone();
            system.name = string.IsNullOrWhiteSpace(EditName) ? system.name : EditName.Trim();
            system.config = config;
            foreach (var scale in system.scales) {
                scale.divisions = config.divisions;
                scale.defaultTonic = UScale.NormalizeDegrees(scale.degrees, config.divisions).Length > 0
                    ? scale.defaultTonic % config.divisions
                    : 0;
                scale.degrees = UScale.NormalizeDegrees(scale.degrees, config.divisions);
            }
            try {
                var updated = manager.UpdateUserSystem(system);
                RefreshSystems(updated.id);
                Error = updated.builtin
                    ? $"Saved built-in preset “{updated.name}”. Use Reset to restore the shipped default."
                    : string.Empty;
            } catch (Exception e) {
                Error = e.Message;
            }
        }

        public void ApplySystem() {
            if (SelectedSystem == null) {
                return;
            }
            var system = SelectedSystem.Clone();
            var config = BuildConfigFromEdits(EditDivisions);
            if (config == null) {
                return;
            }
            system.config = config;
            system.name = string.IsNullOrWhiteSpace(EditName) ? system.name : EditName.Trim();
            foreach (var scale in system.scales) {
                scale.divisions = config.divisions;
                scale.degrees = UScale.NormalizeDegrees(scale.degrees, config.divisions);
                scale.roles = scale.roles?
                    .Where(role => scale.degrees.Contains(role.degree))
                    .ToList();
                scale.defaultTonic = scale.degrees.Length > 0
                    ? UTuningConfig.Mod(scale.defaultTonic, config.divisions)
                    : 0;
            }
            system.scales = system.scales.Where(scale => scale.degrees.Length > 0).ToList();
            string? scaleId = SelectedScale?.id;
            int? tonic = SelectedScale?.defaultTonic;
            DocManager.Inst.StartUndoGroup("command.project.tuning");
            DocManager.Inst.ExecuteCmd(new ChangeTuningCommand(DocManager.Inst.Project, system, scaleId, tonic));
            DocManager.Inst.EndUndoGroup();
            Error = $"Applied {system.name} to the project.";
        }

        public void RetuneForeignNotes() {
            var project = DocManager.Inst.Project;
            var notes = project.parts
                .OfType<UVoicePart>()
                .SelectMany(part => part.notes)
                .Where(note => note.IsForeign(project.Tuning) || note.PitchInvalidForTuning)
                .ToList();
            if (notes.Count == 0) {
                Error = "No foreign notes to retune.";
                return;
            }
            DocManager.Inst.StartUndoGroup("command.note.retune");
            DocManager.Inst.ExecuteCmd(new ResolveForeignNotesCommand(project, notes, adoptOnly: false));
            DocManager.Inst.EndUndoGroup();
            Error = $"Retuned {notes.Count} foreign note(s) to the current tuning.";
        }

        public void AdoptForeignNotes() {
            var project = DocManager.Inst.Project;
            var notes = project.parts
                .OfType<UVoicePart>()
                .SelectMany(part => part.notes)
                .Where(note => note.IsForeign(project.Tuning) && !note.PitchInvalidForTuning)
                .ToList();
            if (notes.Count == 0) {
                Error = "No in-range foreign notes to adopt.";
                return;
            }
            DocManager.Inst.StartUndoGroup("command.note.adopt");
            DocManager.Inst.ExecuteCmd(new ResolveForeignNotesCommand(project, notes, adoptOnly: true));
            DocManager.Inst.EndUndoGroup();
            Error = $"Adopted {notes.Count} foreign note(s).";
        }

        public void NewScale() {
            if (SelectedSystem == null) {
                return;
            }
            var scale = manager.AddScale(SelectedSystem.id, new UScale {
                id = $"user-scale-{Guid.NewGuid():N}",
                name = "New Scale",
                divisions = SelectedSystem.config.divisions,
                degrees = new[] { 0 },
                defaultTonic = 0,
            });
            RefreshScales();
            SelectedScale = Scales.FirstOrDefault(s => s.id == scale.id);
        }

        public void SaveScale() {
            if (SelectedSystem == null || SelectedScale == null) {
                return;
            }
            var result = UScale.ParseIntervalPattern(EditScalePattern, SelectedSystem.config.divisions);
            if (!result.IsValid) {
                ScaleError = string.Join(" ", result.Issues);
                return;
            }
            string[] roleTokens = SplitRoles()
                .Select(token => token == "-" ? "-" : token.Trim().ToLowerInvariant())
                .ToArray();
            if (roleTokens.Length > 0 && roleTokens.Length != result.Degrees.Length) {
                // The degree count changed, so the old role row no longer lines
                // up. Save the degrees without roles rather than blocking.
                roleTokens = Array.Empty<string>();
            }
            var scale = SelectedScale.Clone();
            scale.name = string.IsNullOrWhiteSpace(EditScaleName) ? scale.name : EditScaleName.Trim();
            scale.degrees = result.Degrees;
            scale.roles = roleTokens.Length == 0
                ? null
                : result.Degrees
                    .Select((degree, index) => (degree, role: roleTokens[index]))
                    .Where(pair => pair.role != "-" && !string.IsNullOrWhiteSpace(pair.role))
                    .Select(pair => new UScaleRole { degree = pair.degree, role = pair.role })
                    .ToList();
            scale.defaultTonic = EditScaleTonic;
            scale.divisions = SelectedSystem.config.divisions;
            try {
                var updated = manager.UpdateScale(SelectedSystem.id, scale);
                RefreshScales();
                SelectedScale = Scales.FirstOrDefault(s => s.id == updated.id);
                ScaleError = string.Empty;
            } catch (Exception e) {
                ScaleError = e.Message;
            }
        }

        public void DeleteScale() {
            if (SelectedSystem == null || SelectedScale == null) {
                return;
            }
            manager.DeleteScale(SelectedSystem.id, SelectedScale.id);
            RefreshScales();
        }

        public void DuplicateScale() {
            if (SelectedSystem == null || SelectedScale == null) {
                return;
            }
            var copy = SelectedScale.Clone();
            copy.id = $"user-scale-{Guid.NewGuid():N}";
            copy.name = SelectedScale.name + " copy";
            copy.builtin = false;
            try {
                var added = manager.AddScale(SelectedSystem.id, copy);
                RefreshScales();
                SelectedScale = Scales.FirstOrDefault(scale => scale.id == added.id);
                ScaleError = string.Empty;
            } catch (Exception e) {
                ScaleError = e.Message;
            }
        }

        UTuningConfig? BuildConfigFromEdits(int divisions) {
            if (divisions < UTuningConfig.MinDivisions || divisions > UTuningConfig.MaxDivisions) {
                Error = $"Divisions must be between {UTuningConfig.MinDivisions} and {UTuningConfig.MaxDivisions}.";
                return null;
            }
            var config = SelectedSystem!.config.Clone();
            config.divisions = divisions;
            config.mode = EditModeIndex == 1 ? UTuningMode.Step : UTuningMode.Period;
            if (config.mode == UTuningMode.Period) {
                if (!double.TryParse(EditPeriodRatio, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out double ratio) || ratio <= 1) {
                    Error = "Period ratio must be greater than 1.";
                    return null;
                }
                config.periodRatio = ratio;
                config.stepCents = null;
            } else {
                if (!double.TryParse(EditStepCents, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out double cents) || cents <= 0) {
                    Error = "Step size must be greater than 0 cents.";
                    return null;
                }
                config.stepCents = cents;
                config.periodRatio = null;
            }
            config.referencePitchIndex = Math.Clamp(EditReferencePitchIndex, 0, divisions - 1);
            config.referencePeriod = EditReferencePeriod;
            config.referenceFrequency = EditReferenceFrequency;
            config.colorSeed = EditColorSeed;
            var issues = config.Validate();
            if (issues.Count > 0) {
                Error = string.Join(" ", issues);
                return null;
            }
            Error = string.Empty;
            return config;
        }
    }

    public sealed class ScaleDegreeChip {
        public string Label { get; }
        public bool IsTonic { get; }
        public string Role { get; }
        public string Tooltip => string.IsNullOrEmpty(Role) ? Label : $"{Label} · {Role}";

        public ScaleDegreeChip(string label, bool isTonic, string role = "") {
            Label = label;
            IsTonic = isTonic;
            Role = role;
        }
    }
}
