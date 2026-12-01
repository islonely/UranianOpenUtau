# Uranian Tuning and Piano Roll in OpenUtau — Integration Design

**Status:** Revised design (v2), incorporating project-owner decisions  
**Date:** 2026-11-28  
**Target:** This fork of OpenUtau (`UranianOpenUtau`)  
**Source of ideas:** `~/synthv-nonconformity` (the Uranian Piano Roll prototype)  
**Decision owner:** Adam Oates

> **Revision note (v2):** The previous draft used the phrase "project to 12-EDO
> semitones," which was understandably read as rounding to the nearest of the
> twelve notes. That is not the design. The sounding pitch is a continuous
> fractional semitone value; the integer MIDI note is only a nearest-sample
> selector. §2 makes this explicit with the 228 Hz example. This revision also
> incorporates the owner's decisions: true Uranian piano roll, 17-EDT default,
> saved tuning/scale systems, 12-EDO major/minor built-ins, all singers, and a
> role-based, function-preserving Melody Transfer Lab (§12).

---

## 1. Executive summary

The goal is to replace the Synthesizer V dependency with a native OpenUtau
workflow built around **configurable equal-division tuning systems**, with a
piano roll modelled on `~/synthv-nonconformity`. OpenUtau already contains the
expensive parts: a mature editor, a real-time render pipeline, voicebank and
model support, playback, mixing, project persistence, and undo/redo.

The integration should therefore:

1. **Overhaul the piano roll's pitch axis and note model** so rows are tuning
   steps, not 12-EDO semitones.
2. **Keep OpenUtau's backend largely intact**: voicebank loading, renderers,
   playback, mixing, phonemizers, lyrics, expressions, pitch curves, vibrato,
   portamento, parts/tracks, export, and undo/redo.
3. Add a **saved tuning-system library** and **saved scale library**.
4. Make **17-EDT the default** tuning for new projects.
5. Include **12-EDO as a built-in tuning system with major and minor scales**.
6. Support **all OpenUtau singer types**.
7. Add a **role-based Melody Transfer Lab** that imports MIDI/MusicXML and
   realizes the melody in the target 17-EDT scale by function, not absolute
   pitch (§12). Every mapping policy is a setting with a sensible default.

The single most important clarification is in §2: the app must never round a
note's sounding pitch to a 12-EDO semitone. OpenUtau's existing render pipeline
already accepts a continuous pitch curve, so a frequency such as 228 Hz can be
represented exactly (as 57.618... semitones) and rendered exactly. The integer
`tone` field is only a nearest-sample selector, not the pitch.

---

## 2. Critical clarification: continuous pitch, not 12-EDO quantization

The phrase "project to 12-EDO semitones" in the previous draft was misleading.
It does **not** mean rounding to the nearest of the twelve notes. The pipeline
uses a **continuous logarithmic pitch coordinate**, conventionally expressed in
fractional semitones relative to MIDI:

```
midiFloat = 69 + 12 * log2(frequency / 440)
frequency = 440 * 2^((midiFloat - 69) / 12)
```

`midiFloat` is a real number. It is not constrained to integers, and the app
must not round it when calculating the sounding pitch.

### 2.1 The 228 Hz example

| Pitch | Frequency | `midiFloat` | Nearest integer `tone` | Offset from that tone |
|---|---:|---:|---:|---:|
| A3 | 220.000 Hz | 57.000 | 57 | 0.000 cents |
| The note we want | **228.000 Hz** | **57.61836...** | **58** | **−38.164 cents** |
| A#3 | 233.082 Hz | 58.000 | 58 | 0.000 cents |

The renderer receives **5761.836 cents**, not 5800 cents. It converts that back
to 228 Hz. The integer `tone = 58` is passed to the resampler only so it can
choose the nearest recorded sample — the A#3 sample. The resampler is then told
to shift that sample down by 38.164 cents. The audible result is 228 Hz, not
233.082 Hz.

### 2.2 What `tone` actually is

`UNote.tone` has two jobs today:

1. **Sample/model selection:** which recorded pitch or which note name to feed
   to a voicebank/model. The nearest recorded sample is usually the best
   starting point.
2. **Legacy UI row index:** in 12-EDO mode, the row and the sample selector
   happen to be the same integer.

The Uranian design separates those jobs:

- **Sounding pitch** is `TuningTone + tuning / 100` (a `double`/`float` in
  fractional semitones). This is what goes into `RenderPhrase.pitches`.
- **`tone`** is a derived nearest-MIDI integer used only for sample selection,
  model note names, and legacy compatibility. It is not the pitch.

For a 17-EDT note, the tuning step itself may be an arbitrary frequency. Its
`TuningTone` is the exact fractional semitone; `tone` is just the nearest
sample. The app never forces the frequency onto a semitone grid.

### 2.3 What about external UTAU resamplers?

The external UTAU resampler protocol expresses pitch as **integer cents**
relative to the selected sample. That is a precision limit of the plugin
protocol, not a 12-EDO mapping:

- 228 Hz → relative pitch `−38.164` cents → rounded to `−38` cents.
- Result: approximately 228.02 Hz (about 0.164 cent error).
- A 17-EDT step is likewise represented as integer cents relative to the
  nearest sample, not as a 12-EDO note.

All singers remain usable. The app does not choose a 12-EDO pitch for them; it
chooses the nearest sample and a fine-grained cent offset. Internal renderers
(Worldline/Hifisampler) can be made effectively exact by passing a float pitch
array; model-based engines use continuous f0. The per-engine precision is in
§9.2–9.3, and Appendix E explains what resamplers do, how audible 0.5 cent is,
and the options for exact internal pitch.

### 2.4 Design rule

> The tuning step is the source of truth. The sounding pitch is computed from
> the tuning. The 12-EDO MIDI integer is only a sample-selection/label
> coordinate. No code path may round the sounding pitch to an integer MIDI
> note before rendering.

**Naming note:** internally this coordinate is often called "MIDI pitch"
because of its 69/440 reference, but it is a continuous log-frequency axis, not
a 12-tone scale. The UI and diagnostics can call it "pitch (fractional
semitones)" or "log-frequency pitch" to avoid the 12-EDO association.

---

## 3. Project-owner decisions

These decisions are now treated as requirements:

| Decision | Design consequence |
|---|---|
| True Uranian piano roll | Rows are tuning steps; dynamic row count; labels, colours, period boundaries, scales |
| All singers supported | Keep every OpenUtau renderer; feed continuous pitch; document engine precision |
| UI focus; backend mostly untouched | DSP, renderers, playback, mixing, phonemizers, lyrics, expressions, export remain; pitch model/commands/persistence are mandatory glue |
| Custom tuning systems can be created and saved | Global tuning-system library with CRUD, built-ins, versioning, project snapshots |
| Default tuning is 17-EDT | New projects start with 17-EDT; 12-EDO is a built-in alternative |
| Custom scales can be created and saved into a tuning system | Scales are owned by exactly one tuning system; interval-pattern editor; built-ins per system |
| 12-EDO has major and minor scales built in | 12-EDO built-in system ships Major and Natural Minor (plus optional extras) |
| 12-EDO uses conventional note names | In a 12-EDO tuning, C/C#/D… are the primary gutter labels; alpha identity remains available secondarily |
| Notes stay on tuning rows, with fine tuning | Rows are the compositional grid; the cents fine-tune field allows arbitrary offsets such as 228 Hz |
| Foreign notes are preserved and flagged | A note keeps the tuning identity and the tuning system it was placed in; if the project tuning changes, it is greyed, hazard-marked, and warned about |
| Foreign notes are muted by default | A foreign note does not sound until resolved; a preference can force foreign notes to play at the current tuning's interpretation |
| External resampler precision is accepted | Third-party UTAU plugins remain at integer-cent resolution; internal renderers can be made exact |
| Melody Transfer Lab is role-based and function-preserving | Import analyzes 12-EDO roles; source roles map to target scale roles; direction/register only disambiguate; every policy is a setting with a default |

---

## 4. What is preserved, what changes

### 4.1 Preserved from OpenUtau

Confirmed by code review; these do not depend on the pitch axis and should be
kept:

- Voicebank/model loading (`USinger`, Classic, Enunu, Vogen, DiffSinger,
  Voicevox).
- Renderer implementations and audio DSP (`ClassicRenderer`, `Worldline`,
  `HifiSampler`, `DiffSingerRenderer`, `EnunuRenderer`, `VogenRenderer`,
  `VoicevoxRenderer`, `SineRenderer`).
- Playback, pre-render, phrase cache, mixing, master output, export.
- Phonemizers and lyric editing.
- Expressions, expression graphs, pitch curves, vibrato, portamento.
- Parts/tracks, selection, copy/paste, undo/redo, autosave/recovery.
- MIDI/UST/VSQX/MusicXML import/export infrastructure.
- Cross-platform Avalonia UI and project YAML.

### 4.2 Mandatory backend changes

These are the minimum changes required to make custom frequencies play and to
support the new UI:

1. `UNote` gains a canonical tuning identity `(period, pitchIndex)`, an exact
   cached `TuningTone`, and a `placedTuning` provenance stamp.
2. `UNote.AdjustedTone` returns the exact fractional semitone, not the legacy
   `tone + tuning/100` only. For 12-EDO this is identical to today.
3. `UVoicePart.Validate`/`AfterLoad` synchronize the derived values.
4. Pitch-changing commands move by tuning steps and update the identity.
5. Tuning changes preserve identity/stamps and expose foreign/invalid notes.
6. `UProject` stores a tuning snapshot, scale snapshot, tonic, and
   highlighting flag.
7. `.ustx` schema and migration.
8. Optional: float pitch array for internal resamplers and cache fingerprints.
9. The piano-roll pitch axis, gutter, note geometry, and tuning/scale UI.

The renderers themselves stay untouched for basic functionality because
`RenderPhrase.pitches` is already continuous.

### 4.3 What the Uranian piano roll replaces

The vertical pitch axis and row metadata change. The rest of the piano roll's
tooling is retained. In particular:

- Existing note drawing/hit-testing, selection, marquee, resize handles,
  copy/paste, and undo remain.
- Existing pitch-curve, vibrato, expression, phoneme, waveform, and playback
  overlays remain; their pitch coordinates are converted through the tuning
  axis for drawing.
- The conventional black/white keyboard is replaced by a labelled, coloured
  Uranian pitch ladder. For a 12-EDO tuning, conventional note names (C, C#, D…)
  are the primary labels; for other tunings, alpha labels and pitch numbers are
  primary.

---

## 5. Architecture

### 5.1 Layering

```
┌──────────────────────────────────────────────────────────────┐
│ Avalonia UI                                                  │
│  Uranian piano roll (TrackBackground, NotesCanvas, PianoRoll)│
│  Tuning manager, Scale manager, Note properties, Preferences │
└──────────────────────────────┬───────────────────────────────┘
                               │ commands / view models
┌──────────────────────────────▼───────────────────────────────┐
│ App services                                                 │
│  UPitchAxis (row ↔ step ↔ frequency), audition, preferences   │
└──────────────────────────────┬───────────────────────────────┘
                               │
┌──────────────────────────────▼───────────────────────────────┐
│ OpenUtau.Core                                                │
│  UTuningSystem, UTuningConfig, UScale, UTuningLibrary        │
│  UPitchLabel, UPitchPalette                                  │
│  UProject.tuningSnapshot/scaleSnapshot/tonic                 │
│  UNote.period/pitchIndex/TuningTone                          │
│  Tuning/scale/pitch commands                                 │
└──────────────────────────────┬───────────────────────────────┘
                               │ immutable snapshot
┌──────────────────────────────▼───────────────────────────────┐
│ Existing render pipeline                                     │
│  PhraseSource → RenderPhrase.pitches (continuous cents)      │
│  → existing singer renderer → audio                          │
└──────────────────────────────────────────────────────────────┘
```

### 5.2 Two coordinates

1. **Tuning coordinate (`step`)**
   - Continuous index into the equal-division grid.
   - Integer step = a pitch row and a `(period, pitchIndex)` identity.
   - `step = period * divisions + pitchIndex`.
   - Used for rows, labels, colours, scales, and transposition.

2. **Pitch coordinate (`TuningTone`, fractional semitones)**
   - `TuningTone = 69 + 12 * log2(f(step) / 440)`.
   - `AdjustedTone = TuningTone + tuning / 100`.
   - Continuous real number; not rounded.
   - Used by the existing render pipeline, pitch curves, vibrato, and
     expression graphs.

The conversion is linear in log-frequency:

```
step = referenceStep + (semitone - referenceSemitone) * divisions / periodSemitones
```

### 5.3 Playback data flow

```
(period, pitchIndex)
        │
        ▼
      step ──────────────► frequency f(step) = f_ref · R^((step−step_ref)/N)
        │                                      or 2^((step−step_ref)·c/1200)
        │
        ▼
  TuningTone = 69 + 12·log2(f/440)          (continuous fractional semitones)
        │
        ▼
  AdjustedTone = TuningTone + tuning/100
        │
        ▼
  RenderPhrase.pitches (continuous cents) ──► renderer ──► audio
```

`tone = round(TuningTone)` is computed alongside, only for sample/model
selection. It is not used to calculate the audio pitch.

---

## 6. Core tuning engine

Add a new namespace `OpenUtau.Core.Tuning`:

```
OpenUtau.Core/Tuning/UTuningConfig.cs
OpenUtau.Core/Tuning/UTuningSystem.cs
OpenUtau.Core/Tuning/UTuningLibrary.cs
OpenUtau.Core/Tuning/UScale.cs
OpenUtau.Core/Tuning/UScalePreset.cs
OpenUtau.Core/Tuning/UPitchLabel.cs
OpenUtau.Core/Tuning/UPitchPalette.cs
OpenUtau.Core/Tuning/UPitchAxis.cs
OpenUtau.Core/Tuning/UPitchMath.cs
```

### 6.1 `UTuningConfig`

The mathematical definition:

```csharp
public enum UTuningMode { Period, Step }

public sealed class UTuningConfig {
    public string id;
    public string name;
    public int divisions;          // 2..128
    public UTuningMode mode;       // Period or Step
    public double? periodRatio;    // authoritative in Period mode
    public double? stepCents;      // authoritative in Step mode
    public int referencePitchIndex; // A = 0
    public int referencePeriod;
    public double referenceFrequency;
    public string labeling = "alpha";
    public double colorSeed = 0.37;
    public int version = 1;
}
```

Methods:

```csharp
double StepCents();
double PeriodRatio();
double PeriodCents();
int    ReferenceStepIndex();
double FrequencyForStep(double step);
double FrequencyForPitch(int period, int pitchIndex);
double SemitoneForStep(double step);       // 69 + 12*log2(f/440)
double StepForSemitone(double semitone);   // inverse
int    NearestStepForSemitone(double semitone);
int    MidiForStep(double step);           // rounded, sample-selection only
double DetuneCentsForStep(double step);    // (semitone - midi) * 100
(int period, int pitchIndex) SplitStep(int step);
int    CombineStep(int period, int pitchIndex);
string LabelForPitchIndex(int pitchIndex);
string LabelForStep(int step);
```

Authoritative parameter rule: store only the parameter selected by `mode`.
Preserve the exact `double` ratio; never rebuild from a rounded cents display.

### 6.2 Formulas

Period mode:

```
c = 1200 * log2(R) / N
f(n) = f_ref * R^((n - n_ref) / N)
```

Step mode:

```
c = stepCents
R = 2^(N * c / 1200)
f(n) = f_ref * 2^((n - n_ref) * c / 1200)
```

`n_ref = referencePeriod * divisions + referencePitchIndex`.

### 6.3 Labels

Port the prototype's bijective base-26 algorithm:

```
1 → A, 26 → Z, 27 → AA, 53 → BA, 703 → AAA
```

`pitchIndex` is zero-based; the absolute letter identity is
`pitchNumber = pitchIndex + 1`. The identity repeats every period; the
period/register is displayed separately.

The **number shown in the gutter is a scale-degree number relative to the
project tonic**, not the absolute pitch number: the tonic row is 1, the next
step is 2, and so on. Letters remain absolute pitch identities. Changing the
project key/tonic therefore shifts the numbers while the letters stay fixed.

### 6.4 Colours

Port OKLCH → sRGB:

- Hue evenly distributed across `divisions`, offset by `colorSeed`.
- Dense tunings (>20) alternate lightness/chroma bands.
- Deterministic per `(divisions, colorSeed, pitchIndex)`.
- WCAG-AA text contrast with deterministic lightness adjustment.
- Cache by `(divisions, colorSeed)`.
- Keep the core generator UI-free; return sRGB bytes or a small struct.

Labels and numbers remain the primary identity; colour is secondary.

### 6.5 Scales

```csharp
public sealed class UScale {
    public string id;
    public string tuningSystemId;
    public int divisions;
    public string name;
    public int[] degrees;      // relative to tonic, sorted/unique
    public int defaultTonic;   // pitch index in the period
    public bool builtin;
    public int version = 1;
}
```

- Interval pattern parse/format with wrap-inclusive steps totaling `divisions`.
- Membership per pitch class, applied in every period.
- Transposition by changing the tonic; the interval pattern is unchanged.
- Scales are **owned by a tuning system** (the user's requested model), but the
  active snapshot is stored in the project.
- Built-in scales for each built-in tuning system. 12-EDO gets Major and
  Natural Minor at minimum; 17-EDT gets the Uranian reference scales.
- User scales are editable and persisted in the tuning-system library.

### 6.6 Pitch axis

`UPitchAxis` converts rows ↔ steps ↔ fractional semitones:

```csharp
public sealed class UPitchAxis {
    public UTuningConfig Tuning { get; }
    public int RowCount { get; }
    public int TopStep { get; }
    public int StepForRow(int row);              // row 0 = top
    public int RowForStep(int step);
    public double RowForSemitone(double semitone); // continuous
    public double SemitoneForRow(double row);
    public string LabelForRow(int row);
    public PitchColor ColorForRow(int row);
}
```

Row count:

- For a Uranian project: `divisions * registerCount`, default 9 periods
  (`registerCount = 9`), centred on the reference period. 17-EDT → 153 rows;
  53-EDO → 477 rows.
- For a conventional 12-EDO display option: retain 132 rows and the familiar
  C-based note names, but the underlying model is still the 12-EDO tuning
  system. The Uranian grid remains the default presentation for all tunings.

---

## 7. Tuning-system and scale libraries

This is the new persistence layer requested by the project owner.

### 7.1 `UTuningSystem`

A tuning system is a complete, reusable definition:

```csharp
public sealed class UTuningSystem {
    public string id;
    public string name;
    public UTuningConfig config;
    public List<UScale> scales;
    public bool builtin;
    public DateTime createdAt;
    public DateTime updatedAt;
    public int version = 1;
}
```

### 7.2 Built-in systems

Ship these as read-only built-ins:

| id | Name | Divisions | Period / step | Built-in scales |
|---|---|---:|---|---|
| `17-edt` | **17-EDT (default)** | 17 | Tritave 3:1 | Uranian Diatonic, Uranian Pentatonic, Open Triad |
| `12-edo` | 12-EDO | 12 | Octave 2:1 | Major, Natural Minor (and optional extras) |
| `17-edo` | 17-EDO | 17 | Octave 2:1 | Generic examples |
| `19-edt` | 19-EDT | 19 | Tritave 3:1 | Generic examples |
| `27-edt` | 27-EDT | 27 | Tritave 3:1 | Generic examples |
| `27-100c` | 27 × 100¢ | 27 | Step 100¢ | Generic examples |
| `53-edo` | 53-EDO | 53 | Octave 2:1 | Generic examples |

The 12-EDO major/minor degree sets (relative to tonic):

```
Major:         0, 2, 4, 5, 7, 9, 11     pattern: 2 2 1 2 2 2 1
Natural minor: 0, 2, 3, 5, 7, 8, 10     pattern: 2 1 2 2 1 2 2
```

With the 12-EDO system's A = 0 reference, the Major preset defaults to tonic
pitch index 3 (C) and Natural Minor to index 0 (A), giving the familiar
C-major/A-minor pair. The project can choose any tonic; the scale pattern is
unchanged by transposition.

Optional extras can include harmonic minor (`0,2,3,5,7,8,11`), melodic minor,
and pentatonic. The first release only requires Major and Natural Minor.

### 7.3 User-created tuning systems

Users can:

- Create a tuning system from scratch.
- Duplicate a built-in or user system and edit it.
- Rename, update, delete.
- Define divisions, period mode/ratio or cents-per-step, reference pitch,
  reference frequency, colour seed, and register range.
- Add, edit, duplicate, and delete scales owned by that system.

Built-in tuning presets are **editable**. A modified built-in is persisted as
an override; a **Reset to built-in** action restores the shipped definition.
Users can also attach their own scales to a built-in system (for example, add
a custom scale to 12-EDO) without duplicating the core tuning. User systems and
overrides are stored in the app profile under OpenUtau's application-data
directory (not `localStorage`).

### 7.4 Library format

A versioned JSON file, for example:

```json
{
  "format": "openutau-uranian/tunings",
  "version": 1,
  "systems": [
    {
      "id": "user-17-edt-custom",
      "name": "My 17-EDT",
      "builtin": false,
      "config": {
        "divisions": 17,
        "mode": "Period",
        "periodRatio": 3.0,
        "stepCents": null,
        "referencePitchIndex": 0,
        "referencePeriod": 0,
        "referenceFrequency": 440.0,
        "labeling": "alpha",
        "colorSeed": 0.37
      },
      "scales": [
        {
          "id": "user-scale-1",
          "name": "My Scale",
          "divisions": 17,
          "degrees": [0, 3, 5, 8, 10, 13, 15],
          "defaultTonic": 0,
          "builtin": false
        }
      ]
    }
  ]
}
```

- Validate on load; reject unsupported versions with a clear message.
- Keep unknown/future fields out of the first release to avoid silent data loss.
- Built-in defaults are code-defined. Edited built-ins are written as
  `builtinOverrides`; unmodified built-ins are not written. User scales
  attached to unmodified built-ins are stored in `userScales`.
- Optional later: import/export a single tuning system as JSON for sharing.

### 7.5 Project binding

The project stores **snapshots**, not live library references:

```csharp
public UTuningConfig tuningSnapshot;
public List<UScale> scaleSnapshots;  // or the subset used by the project
public string activeScaleId;
public int tonicPitchIndex;
public bool scaleHighlighting;
```

Why snapshots:

- Reopening a project restores exactly what was saved even if the library
  system was later edited or deleted.
- Projects remain portable between machines.
- The library is a convenience/preset store, not the source of truth for an
  existing project.

The project may also store `tuningSystemId` for display ("based on My 17-EDT"),
but the snapshot is authoritative.

The tuning system is **project-wide**, matching the prototype. Per-track tuning
systems are not part of the first release; they can be added later without
changing the note model if each track carries its own snapshot.

On opening a project whose tuning is not standard 12-EDO, the piano roll uses
the Uranian grid automatically.

---

## 8. Note and project model

### 8.1 New `UNote` fields

```csharp
// Canonical tuning identity. Null means "not yet migrated".
public int? period;
public int? pitchIndex;

// Which tuning system the note was placed in. Never rewritten by a tuning change.
public UTuningStamp? placedTuning;

// Derived, not serialized.
[YamlIgnore] public double TuningTone = double.NaN; // exact fractional semitone
[YamlIgnore] public bool PitchInvalidForTuning;     // foreign index outside current divisions
```

`UTuningStamp` is a compact, serializable record:

```csharp
public sealed class UTuningStamp {
    public string id;        // e.g. tuning-17-edt
    public string name;      // e.g. 17-EDT, for the warning text
    public int divisions;
    public string signature; // stable hash/fingerprint of the tuning config
}
```

The stamp is metadata for provenance and warnings. It does not influence the
sounding pitch by itself; the current project tuning does that. The `signature`
is a stable fingerprint of the tuning math: divisions, mode, period ratio or
step cents, reference pitch/period/frequency, and version. Name and colour seed
are excluded, so renaming or recolouring a tuning does not make notes foreign.

Keep `tone` and `tuning`:

| Field | Role |
|---|---|
| `period`, `pitchIndex` | Canonical tuning identity |
| `tone` | Derived nearest-MIDI integer; sample/model selection only |
| `tuning` | Per-note fine offset in integer cents |
| `TuningTone` | Exact fractional semitone for the tuning step |
| `AdjustedTone` | `TuningTone + tuning / 100.0`; the sounding pitch |

`AdjustedTone` falls back to the legacy `tone + tuning/100f` while `TuningTone`
is `NaN` **and** `PitchInvalidForTuning` is false (the note simply has not been
synced yet). An invalid foreign note is never rendered; see §8.6. For the UI, an
invalid note can expose a `DisplayTone` at the nearest valid row (clamped
`pitchIndex`) so it remains visible without changing its stored identity.

For standard 12-EDO, the built-in system uses A = 0 / 440 Hz so that
`step = tone − 69` and `TuningTone = tone`. Existing 12-EDO projects therefore
behave exactly as before.

### 8.2 Synchronization

```csharp
public int GetStep(UTuningConfig tuning) =>
    (period ?? 0) * tuning.divisions + (pitchIndex ?? 0);

public void SetStep(UTuningConfig tuning, int step) {
    var (p, i) = tuning.SplitStep(step);
    period = p;
    pitchIndex = i;
}

public void SyncTuning(UTuningConfig tuning) {
    if (period == null || pitchIndex == null) {
        SetStep(tuning, tuning.NearestStepForSemitone(tone));
    }
    if (pitchIndex < 0) {
        SetStep(tuning, GetStep(tuning)); // repair corrupt negative index
    }
    PitchInvalidForTuning = pitchIndex >= tuning.divisions;
    if (PitchInvalidForTuning) {
        // Preserve the identity; the UI flags it and the renderer skips it.
        TuningTone = double.NaN;
        return;
    }
    TuningTone = tuning.SemitoneForStep(GetStep(tuning));
    tone = Math.Clamp((int)Math.Round(TuningTone), 0, 131);
}
```

`SplitStep` uses floor division and positive modulo:

```csharp
var period = (int)Math.Floor(step / (double)divisions);
var pitchIndex = ((step % divisions) + divisions) % divisions;
```

Call `SyncTuning` from:

- `UNote.Validate(options, project, track, part)` at the very start (even when
  phoneme/phonemizer validation is skipped),
- `UVoicePart.AfterLoad(project, track)`,
- tuning-change commands,
- every pitch-changing command.

Audit the direct `note.tone = ...` assignments in `Ust.cs`, `VSQx.cs`,
`UProject.CreateNote`, and the synthetic-note paths so they set the tuning
identity as well.

### 8.3 Tuning changes

When the project's tuning system changes (different divisions or period):

- **Preserve every note's `(period, pitchIndex)` exactly.** Do not silently clamp
  or rewrite the identity.
- Do not rewrite `placedTuning`; the note keeps the stamp of the tuning system
  it was placed in.
- Mark notes whose stamp does not match the current tuning as **foreign**:
  greyed fill, hazard icon, tooltip, and a project-level warning.
- If a foreign note's `pitchIndex` is out of range for the new divisions, mark
  it **invalid** as well; it is not rendered until the user resolves it.
- A foreign but in-range note is **muted by default**; it does not sound until
  resolved. A preference (“Play foreign notes”) can force it to render at the
  new tuning's interpretation while keeping the grey/hazard state. Invalid
  out-of-range notes never render.
- Snapshot every note's pitch fields and stamp for undo, and restore them
  exactly.
- Mark scales authored for a different division count inactive; do not silently
  rewrite the scale.
- Invalidate all phrases/render caches.

The alternative — preserving absolute frequency by mapping to the nearest new
step — is an explicit user action ("Retune to current tuning"), not an automatic
side effect. See §8.6.

### 8.4 Transposition and editing

- Vertical drag moves by **steps** (rows), not 12-EDO semitones.
- Keyboard transpose defaults to one step; a modifier can transpose by a
  12-EDO semitone if desired.
- Note creation at a row sets the identity directly.
- Copy/paste, split, duplicate, and batch edits must copy the identity, not
  re-derive it from `tone`.
- Fine tuning (`tuning` cents) remains editable and moves the sounding pitch
  within/around the step. This is how a note can sit at an arbitrary frequency
  between two tuning rows if the user wants that.

### 8.5 Commands

New/changed commands:

- `ChangeTuningCommand` (project-level; snapshots tuning, scale, and note
  pitches; undo restores exactly).
- `SetTuningSystemCommand`, `SetScaleCommand`, `SetTonicCommand`,
  `SetScaleHighlightingCommand`.
- `TransposeNotesCommand` (delta steps; snapshots identity/tone).
- `ChangeNotePitchCommand` (absolute step/identity).
- `ChangeNoteTuningCommand` (fine cents; syncs `TuningTone`).

All commands must return an `ImpactSet` that invalidates affected phrases and
the render cache. Tuning changes affect the whole project.

### 8.6 Foreign notes and tuning provenance

The project owner explicitly wants notes that no longer belong to the current
tuning to remain visible, but be unmistakable.

**Placement stamp.** Every note stores `placedTuning` (id, name, divisions, and a
stable signature/hash of the tuning config) at the time it was created, pasted,
imported, or explicitly adopted.

**Native vs foreign.**

- A note is **native** when `placedTuning.signature == project.Tuning.Signature`.
  It renders normally with its pitch colour.
- A note is **foreign** when the signatures differ (for example, it was placed
  in 17-EDT and the project is now 12-EDO). It keeps its `(period, pitchIndex)`
  and its stamp; the project tuning determines how it currently sounds.
- A foreign note whose `pitchIndex` is outside the current divisions is also
  **invalid**: it cannot be mapped to a current pitch. It is shown with a
  stronger hazard state and is not rendered until resolved.

**Visual treatment.**

- Grey/desaturated note fill instead of the pitch colour.
- A triangle hazard badge on the note (or in its corner).
- Tooltip/status text: “This note was placed in 17-EDT; you are now in 12-EDO.”
  If the stamped system is still available in the library, the tooltip can also
  show the note's old frequency; otherwise it shows the name and division count
  from the stamp.
- A project-level banner/status count: “N notes were placed in a different
  tuning system.”
- Selection, editing, and undo still work; the note is not hidden or deleted.

**Resolution actions.**

- **Retune to current tuning:** map the note's pitch to the nearest step in the
  current tuning (or the nearest valid step if the old index is out of range),
  update `placedTuning`, and keep rhythm/lyrics. This is one undoable command.
- **Adopt current tuning without moving:** update only `placedTuning` to the
  current tuning, accepting the current interpretation of the existing
  `(period, pitchIndex)`. Available only when the pitch index is valid in the
  current tuning; an invalid note must be retuned or the project reverted.
- **Revert project tuning:** switch the project back to the note's stamped
  tuning (if it still exists or can be reconstructed from the stamp/snapshot).
- **Leave it:** the note remains flagged; the warning persists.

**Project behavior.**

- Changing the project tuning never silently clears stamps or rewrites notes.
- Copy/paste, duplicate, and split preserve the stamp.
- New notes and imported MIDI notes get the current project tuning's stamp.
- A note transferred from the future Lab gets the current tuning's stamp after
  explicit transfer.
- The stamp travels in `.ustx`; old projects migrate by stamping all notes with
  the project's loaded tuning.

**Why not just clamp?**

Clamping hides the fact that the note's identity belongs to another system. The
owner wants the mismatch to be visible and explainable. Keeping the original
identity and stamp, plus a hazard state, gives the user a chance to decide what
to do instead of silently changing their composition.

---

## 9. Rendering and playback

### 9.1 Pipeline

The render path changes minimally:

1. `PhraseSource.NoteSource` copies `AdjustedTone` (already does).
2. `RenderPhrase` writes `AdjustedTone * 100` into `pitches` (already does).
3. The renderer converts continuous cents to Hz or f0 as it already does.
4. No renderer is given a 12-EDO-quantized pitch.

Optionally add `Step`, `TuningTone`, and `Frequency` to `NoteSource` for
diagnostics and expression graphs.

The critical requirement is that `SyncTuning` has run before the phrase
snapshot, so `AdjustedTone` is the exact fractional semitone.

Notes with `PitchInvalidForTuning == true` (a foreign note whose pitch index
does not exist in the current tuning) are excluded from the phrase snapshot and
are not rendered until the user resolves them. In-range foreign notes are also
excluded from rendering by default; the “Play foreign notes” preference can
include them at the current tuning's interpretation while keeping the hazard
state.

### 9.2 All singers: what receives the pitch

| Renderer | Pitch input | Behavior with a Uranian pitch |
|---|---|---|
| Classic renderer + any resampler (including internal Worldline/Hifisampler) | `tone` (nearest sample) + integer cents | Continuous shift relative to the sample; ±0.5 cent rounding. Not 12-EDO mapping. An optional float pitch array can remove the rounding for internal resamplers. |
| Worldline R/R1.1 renderer | continuous f0 from `phrase.pitches` | Exact within float. |
| SineRenderer | continuous `phrase.pitches` | Exact within float; used when no usable singer. |
| DiffSinger | `note_seq` (nearest names) + continuous `f0_seq` | Exact if the model accepts f0. Some models may internally quantize note selection; document per model. |
| Enunu | continuous f0 | Exact within model. |
| Vogen | continuous f0 | Exact within model. |
| Voicevox | continuous f0 | Exact within model; verify frame conversion. |

No engine is excluded: every OpenUtau singer type remains supported. The table
describes how each consumes the continuous pitch and where precision is lost,
not whether it is allowed. The app never forces any of them onto 12-EDO;
`tone` is the nearest sample or model note name, not the sounding pitch.

### 9.3 Precision

- Tuning math: `double`.
- `AdjustedTone`/`pitches`: `float` (fractional semitones/cents), giving far
  more precision than an audible cent.
- Internal renderers: float f0, effectively exact.
- External UTAU resamplers: integer cents, ±0.5 cent rounding.
- Model-based engines: model-dependent, but the input is continuous.

If the project owner requires sub-cent precision for external resamplers, that
is a plugin-protocol limitation. The correct response is to document it and
prefer internal renderers for precision-critical work, not to quantize the
app's pitch. Appendix E explains the audibility (0.5 cent is well below the
practical just-noticeable difference) and the exact-path options.

### 9.4 Cache invalidation

`RenderPhrase.hash` already includes `pitches`, so the final phrase cache
invalidates when the exact pitch changes. However, `preEffectHash` excludes
pitches and is used by Enunu/Voicevox model caches. Include a tuning/pitch
fingerprint in `RenderPhrase.Hash(false)` (or the renderer-specific hash):

- tuning config values,
- exact `AdjustedTone` values or the `pitches` array.

This prevents stale model renders when only the tuning changes.

### 9.5 Audition

Replace audition calls that use `MusicMath.ToneToFreq(note.tone)` with the
tuning-aware frequency:

```
frequency = tuning.FrequencyForStep(axis.StepForRow(row))
```

Affected locations include `NoteEditStates.cs` and `PianoRoll.axaml.cs`
(keyboard/gutter audition). `PlaybackManager.PlayTone(double)` already accepts a
double.

---

## 10. Piano-roll UI overhaul

### 10.1 Goal

Make the vertical pitch axis behave like the Uranian prototype:

- One row per tuning step.
- Dynamic row count.
- Alpha label + pitch number + register per row.
- Deterministic pitch colours.
- Period boundaries.
- Scale highlighting.
- Exact-frequency audition.
- Note creation/move/resize on rows.

Keep OpenUtau's existing editing and overlays around that axis. This is a
pitch-axis and tuning-workflow port, not a reskin of OpenUtau's entire
application shell; the window layout, panels, and existing tools remain.

### 10.2 Row rendering

`TrackBackground` becomes tuning-aware:

- Uranian mode: equal-height rows; no black/white key assumption.
- Gutter text: compact `A 1 · R−1` style, configurable. The number is the
  scale-degree number relative to the project key/tonic, so it shifts when the
  key changes; the letter is the absolute pitch identity.
- Row tint: subtle pitch colour; stronger reference/period boundaries.
- Scale members highlighted; out-of-scale rows dimmed when enabled.
- 12-EDO system: conventional note names (C, C#, D, …) are the **primary**
  gutter labels, per the owner's decision. Alpha labels (A–L) remain available
  as a secondary identity/tooltip, but they do not replace the familiar names.
- Non-12-EDO systems: alpha label + number + register are primary.

Illustrative gutter (17-EDT, A = 0 at A4 = 440 Hz):

```
┌───────────────┐
│ Q  17 · R0    │  ← pitch letter, number, register
│ P  16 · R0    │
│ O  15 · R0    │
│ ...           │
│ A   1 · R0    │
├───────────────┤  ← period boundary (thicker line)
│ Q  17 · R−1   │
│ P  16 · R−1   │
│ ...           │
└───────────────┘
```

The exact frequency of each row is `f(step)`; the row is the tuning identity,
not a 12-EDO note.

### 10.3 Notes

- Note body y is `axis.RowForSemitone(note.AdjustedTone)`; it sits at the exact
  pitch, including fine tuning.
- Note fill can use the pitch colour (preference), blended with selection,
  error, hover, and playback states.
- Foreign notes override the pitch colour with a grey/desaturated fill and a
  hazard badge; invalid foreign notes use a stronger hazard style.
- Lyric remains the note text; pitch identity appears in the gutter, tooltip,
  and note properties.
- Period boundaries remain visible behind notes.

### 10.4 Editing

The pitch-axis mapping is split into two groups:

- **Note geometry**: body position, hit testing, selection box, drag delta,
  scroll/focus → row/step.
- **Pitch geometry**: pitch curves, vibrato overlay, PITD, expression graph
  pitch → fractional semitone, converted to row for drawing.

Files:

| File | Change |
|---|---|
| `NotesViewModel.cs` | `TrackCount` from `PitchAxis.RowCount`; add `PointToRow`/`PointToStep`, `TickRowToPoint`; keep semitone-based `TickToneToPoint` for overlays; adapt `FocusNote`, `ScrollIntoView`, `MaybeAddNote`, `InsertNote` |
| `NotesViewModelHitTest.cs` | note hit testing in row coordinates; pitch/vibrato in semitone coordinates |
| `NotePropertiesViewModel.cs` | display label/number/register/step/frequency; keep cents fine tune |
| `NotesCanvas.cs` | note body y via axis; pitch colours; keep overlays |
| `NoteEditStates.cs` | drag by steps; `MaxTone` → `RowCount`; exact audition; pitch tools convert semitones |
| `PianoRoll.axaml(.cs)` | bind axis/row count; replace `MaxTone` uses; audition exact |
| `ViewConstants.cs` | keep `MaxTone` for 12-EDO compatibility or alias it |

The ~102 `TickToneToPoint` calls are mostly x-only and can remain; the
pitch-dependent sites are concentrated in the files above.

### 10.5 Tuning manager UI

A new `UranianTuningDialog` / `TuningManagerDialog`:

- List built-in and user tuning systems.
- Create, duplicate, rename, edit, delete.
- Edit divisions, mode A (period ratio: octave, tritave, custom fraction, or
  decimal) / mode B (cents per step), reference pitch, register, frequency,
  colour seed, register range.
- Show derived cents/ratio and which parameters are authoritative.
- Manage the system's scales.
- Apply to the project (via `ChangeTuningCommand`), with warnings for foreign
  notes, invalid pitch indices, or inactive scales.
- Preview the pitch ladder/palette.

Entry points: project menu, piano-roll toolbar, and a "Tuning" menu.

### 10.6 Scale manager UI

- List scales for the selected tuning system.
- Built-in scales are editable as part of the built-in preset; Reset restores
  the shipped definitions.
- Users can add custom scales to built-in or user tuning systems.
- Create/edit/delete scales.
- Interval-pattern editor with live total validation.
- Degree chips synchronized with the pattern.
- Default tonic; the project chooses the active tonic.
- Save scales into the tuning system.
- Apply/highlight.

### 10.7 Note properties

Show:

- Pitch identity: label, number, period/register.
- Step index.
- Exact frequency (Hz).
- Continuous MIDI-float and nearest `tone` + detune (diagnostic).
- Fine tuning (cents).
- Optional direct entry by label/number/step/frequency.

Keep lyric, vibrato, portamento, and expression controls.

### 10.8 Preferences

- Default tuning system for new projects: **17-EDT** (per owner decision) with a
  choice of any built-in/user system.
- Uranian pitch colours on/off.
- Gutter label style.
- Register count.
- Show alpha secondary labels in 12-EDO (conventional names are primary).
- Play foreign notes (off by default; when on, in-range foreign notes sound at
  the current tuning's interpretation while remaining grey/hazard-marked).
- Audition exactness (always on).
- Melody import (role-based), see §12.7: auto melody track, MusicXML key or
  auto-detect, degree-first role mapping, nearest direction, register
  nearest-to-source, nearest+flag fallback for unmatched/chromatic notes,
  preview on. Every mapping policy is changeable here and in the import
  dialog, and the import runs with these defaults without prompting.

---

## 11. Persistence and interchange

### 11.1 `.ustx` schema

Bump `Ustx.kUstxVersion` from 0.10 to 0.11 (or 1.0). Add:

```yaml
tuningSystemId: user-17-edt-custom
tuning:
  id: tuning-17-edt
  name: 17-EDT
  divisions: 17
  mode: Period
  periodRatio: 3.0
  stepCents: null
  referencePitchIndex: 0
  referencePeriod: 0
  referenceFrequency: 440.0
  labeling: alpha
  colorSeed: 0.37
  version: 1

scales:
  - id: builtin-17-uranian-diatonic
    name: Uranian Diatonic
    divisions: 17
    degrees: [0, 3, 5, 8, 10, 13, 15]
    defaultTonic: 0
    builtin: true
activeScaleId: builtin-17-uranian-diatonic
tonicPitchIndex: 0
scaleHighlighting: true

notes:
  - position: 0
    duration: 480
    tone: 69          # nearest sample/model note only
    tuning: 0         # fine cents
    period: 0
    pitchIndex: 0
    placedTuning:
      id: tuning-17-edt
      name: 17-EDT
      divisions: 17
      signature: 9f2c...   # stable fingerprint of the tuning config
    lyric: la
```

`period`/`pitchIndex` are authoritative for the sounding pitch. `tone` remains
for compatibility and sample selection. `placedTuning` is provenance only: it
lets the app warn that a note was composed in another tuning system. A tuning
change never rewrites it.

### 11.2 Migration

- Missing `tuning`/scales → standard 12-EDO project.
- Missing `period`/`pitchIndex` → `NearestStepForSemitone(tone)`; for standard
  12-EDO this is `tone − 69`.
- Missing `placedTuning` → stamp the note with the project's loaded tuning (old
  projects are treated as native to their own tuning).
- Existing `tone`/`tuning` remain meaningful; old projects render identically.
- Missing tuning library file → built-ins only; project snapshots still load.
- Validate tuning/scales. Do not clamp a note's identity on load; leave
  out-of-range identities intact and mark them invalid/foreign with a clear
  warning.
- Autosave/recovery uses the same serializer.

### 11.3 Tuning-library persistence

- App-data JSON (`tunings.json`) with a version.
- Built-in defaults are code-defined and always available; edited built-ins,
  user systems, and user scales are loaded from the file.
- If the file is corrupt, keep the shipped defaults and report the error; do
  not lose the project.
- Optional later: import/export a tuning system as a shareable JSON file.

### 11.4 MIDI, UST, VSQX, MusicXML

- **Internal playback/export** uses the exact continuous pitch; no 12-EDO
  quantization.
- **MIDI export** currently writes integer note numbers only. For Uranian
  projects, emit a clear warning that MIDI is a 12-EDO interchange format.
  A later option can write pitch-bend events per note/channel to preserve
  microtones, or a sidecar JSON. This is a format limitation, not the app's
  playback path.
- **Import into a Uranian project:** the basic import maps each MIDI note to
  the nearest tuning step and stores the identity (chromatic-nearest). The
  **Melody Transfer Lab** (§12) is the structural, function-preserving import
  and is preferred when the goal is a musical realization in the target scale.
- **UST/VSQX/MusicXML export:** same nearest-semitone warning.
- **Round-trip fidelity** is guaranteed by `.ustx` and the tuning library, not
  by MIDI.
- Optional: one-time `.uranian.json` importer for existing prototype projects
  (map tuning/scales/notes; convert 960 PPQ to 480).

---

## 12. Melody Transfer Lab (role-based import)

**Owner decision:** import is **function-preserving**, not pitch-preserving.
The imported melody is realized in the target 17-EDT scale by matching the role
each source note plays, not by chasing its original 12-EDO frequency. Exact
pitch, tuning identity, and provenance remain the note model's canonical
values; the Lab only chooses *which* tuning step each source note becomes.

This is the previously deferred Lab, now specified. The first release covers a
monophonic melody; polyphony and full chord/voice-leading work are phased.

**Status:** Phase A, chord/roman-numeral analysis, modulation-aware MusicXML key
sections, multi-track (one target track per source part) import, and a
no-voice-crossing guard are implemented in this fork (see §20). Velocity carry,
sidecar analysis, and richer voice-leading constraints remain.

### 12.1 Scope and objective

- Input: MIDI or MusicXML.
- Analyze a source melody in 12-EDO: key/tonic, per-note scale degree, chromatic
  alterations, and (optionally) chord/functional roles.
- Target: a chosen tuning system (default 17-EDT), scale, and tonic.
- Output: normal OpenUtau notes on the target's tuning rows, with preserved
  rhythm, lyric/velocity/duration where available, `placedTuning`, and the
  exact continuous pitch. One undoable apply.
- Non-goals for the first release: absolute-pitch preservation, automatic
  polyphonic voice separation, and changing the source file.

### 12.2 Two role layers

Keep these separate; conflating them is the main source of ambiguity.

1. **Degree role** (per note): the scale degree/pitch class relative to the
   local key, e.g. `1`/tonic, `2`/supertonic, `5`/dominant, with chromatic
   alterations. This is well-defined for a single note and is the MVP layer.
2. **Function role** (per chord/segment): harmonic function such as tonic,
   subdominant, dominant, predominant, derived from chord/roman-numeral
   analysis. A note inherits the function of its segment. This is phase B.

Role ids are canonical and stable (`tonic`, `supertonic`, `mediant`,
`subdominant`, `dominant`, `submediant`, `leadingtone`, `chromatic-*`,
`custom-*`), with editable display labels. The UI may show familiar names
(T/S/D, roman numerals) while the stored identity stays stable.

### 12.3 Source analysis

- Parse to immutable source notes (onset, duration, pitch, velocity, track).
- Melody track: auto-select (highest average pitch) with a manual override;
  ignore percussion. A single melodic line is expected in the first release.
- Key/tonic: prefer a MusicXML key signature; otherwise detect per section
  (windowed key-finding or chord-based) with confidence and manual overrides.
  Sections follow key changes and phrase boundaries.
- Degree assignment: map each pitch class to a degree in the local key and
  record chromatic alterations (raised/lowered degree, borrowed note).
- Optional function analysis (phase B): segment by onset windows, detect chords,
  roman numerals, cadences, and T/S/D; assign functions to segments and let
  notes inherit them.
- Confidence is recorded per key section, degree, and function. Nothing is
  blocked on it; low-confidence items are flagged for review.

### 12.4 Roles on scales

Extend `UScale` with optional role metadata (persisted with the scale):

```csharp
public sealed class UScaleRole {
    public int degree;      // relative to the scale tonic, same as UScale.degrees
    public string role;     // canonical role id
    public string? label;   // display override
    public int? weight;     // ranking weight; null = default
}
// UScale gains: public List<UScaleRole>? roles;
```

- Built-in 12-EDO Major/Natural Minor ship degree roles (and optional function
  roles). The 17-EDT built-ins ship roles for Uranian Diatonic/Pentatonic/Open
  Triad where they have a conventional function.
- **Any scale can be edited** to add/change roles in the Scale manager (role
  dropdown on each degree chip), including the user's 10-degree “Math” scale.
  Roles are metadata only; the tuning math is unchanged.
- A role may map to 0..n target degrees. Missing roles are explicit: the
  importer has a fallback rather than silently inventing one.
- A **source→target role map** is derived by matching role ids; users can
  override it per tuning system (for example map source `dominant` to Math's
  degree 8). This map is a mapping preset, not a change to the scale.

### 12.5 Function-preserving mapping

For each source note, with its source role/degree and the target scale + tonic:

1. **Anchor** the source tonic to a target step (default: the target scale's
   default tonic; configurable).
2. **Candidates:** collect target degrees whose role/degree matches the source
   role (role map first, then degree-number match, then the configured
   fallback). Each candidate expands to steps in adjacent periods.
3. **Rank:**
   - primary: role/degree match;
   - secondary (default): absolute closeness to the source frequency
     (`nearest-to-source` register policy), which prevents drift;
   - tertiary: melodic direction relative to the previous target note
     (`follow contour`/`prefer up`/`prefer down`), used only to break ties;
   - constraints: maximum leap, register change allowed, no duplicate onset.
4. **Direction is a tie-breaker, not the rule.** “Up or down from the previous
   note” alone accumulates error and walks out of the intended role. The
   default is nearest-to-source with a direction tie-break; the strategy is a
   setting.
5. **Unmatched roles / chromatics:** use the configured fallback (nearest
   degree, chromatic neighbour, keep source frequency, skip with a report, or
   flag). Default: nearest degree + visible flag; never silently drop.
6. **Emit** notes with target `(period,pitchIndex)`, `placedTuning`, preserved
   positions/durations/lyrics (policy-driven), and exact `AdjustedTone`.
7. **Preview** every note with source vs target, role, chosen candidate, and
   confidence; allow per-note overrides and a re-run without re-importing.
8. **Apply** as one undo group. Re-running replaces only the notes created by
   the Lab (tagged in memory), so it does not disturb unrelated notes.

### 12.6 Register, period and drift

A 12-EDO octave (2:1) is not a 17-EDT period (3:1, about 19 semitones), so
register must be a policy, not an assumption:

- `RegisterPolicy`:
  - `nearest-to-source` (**default**): role picks the degree; the period is the
    one nearest the source frequency. Stable registers, function preserved.
  - `period-to-period`: map source octaves to target periods (pure function,
    but registers drift).
  - `clamped`: keep the source octave and clamp to the target range; flag notes
    that do not fit.
- `MaxLeapSteps` / `MaxLeapSemitones`: optional guard against wild jumps.
- `Reanchor`: per note (default), per phrase, or never; with
  `nearest-to-source` the default is effectively anchored.
- Out-of-range or impossible results are flagged, never clamped silently.

### 12.7 Settings, defaults and the “no prompt” rule

Every policy is a persisted setting with a sensible default, so the import can
run end-to-end without asking the user anything. The same controls are exposed
in Preferences and in the import dialog's advanced section, and a settings link
is shown even when the import did not prompt.

**Preferences → Melody import** (defaults in parentheses):

| Setting | Values | Default |
|---|---|---|
| Melody track | auto / ask / specific | auto (highest mean pitch) |
| Import all source tracks | on / off | off (one melodic line) |
| Avoid voice crossing | on / off | on |
| Key/tonic | MusicXML / auto-detect / fixed | all MusicXML key changes, else auto |
| Role layer | degree only / degree + function | degree only |
| Mapping strategy | role-first / degree-first / hybrid | role-first with degree fallback |
| Direction | nearest / prefer up / prefer down / follow contour / off | nearest |
| Register policy | nearest-to-source / period-to-period / clamped | nearest-to-source |
| Unmatched role | nearest / chromatic / keep frequency / skip / flag | nearest + flag |
| Chromatic notes | nearest degree / altered degree / skip / flag | nearest degree |
| Re-anchor | per note / phrase / never | per note |
| Max leap | steps or semitones, off | off |
| Carry lyrics/velocity/duration | on/off | on |
| Preview before apply | on/off | on |
| Low-confidence threshold | % | 60 |
| Remember per-import overrides | on/off | on |

- Defaults are documented and discoverable; no hidden magic.
- Per-import overrides are remembered optionally but never rewrite global
  preferences silently.
- Low-confidence notes are flagged; apply is allowed unless the user chooses to
  block on confidence.
- The target tuning/scale/tonic defaults to the project's current tuning (or
  the new-project default, 17-EDT), and is always visible and changeable.

### 12.8 UI/workflow

- Entry point: File → Import → **Melody (role-based)** and/or a resizable
  **Melody Transfer** window (the original Lab).
- Steps: file + melody track → analysis summary (key sections, degrees, roles,
  confidence) → target (tuning/scale/tonic) → mapping preview (candidates,
  direction, register, warnings) → apply.
- The settings gear opens the same options as Preferences; the flow never
  blocks on a decision it has a default for.
- Side-by-side audition of the source and target; per-note override and re-run.
- One undo group; the source file is never modified.

### 12.9 Persistence

- Role metadata persists on `UScale` in the tuning library and project
  snapshots, so reopened projects keep their role assignments.
- Mapping presets (source role → target degree candidates + settings) are
  optional named entries stored with the tuning library; built-in defaults are
  derived from role ids.
- Imported notes are ordinary notes; no Lab-only data is required in `.ustx`
  beyond `placedTuning`. In-memory analysis and any re-run tags are session
  state; an optional sidecar analysis JSON may be added later.
- `.ustx` remains the authoritative round-trip; MIDI/MusicXML remain lossy
  interchange, with the existing warnings.

### 12.10 Edge cases

Pickup/grace notes, ties, overlapping notes, polyphony (melody-only or a chosen
lane, with a warning), drums/percussion (ignored), tempo/meter changes, key
changes/modulations (per-section tonics), borrowed/chromatic notes, notes
outside the target range, and duplicate onsets. The rule is: **preview and
flag, never silently drop or quantize**.

### 12.11 Phasing

- **Phase A (MVP):** MIDI/MusicXML import, key/tonic + degrees, role metadata
  on scales, degree→degree mapping with direction tie-break and
  nearest-to-source register, preview/apply, all settings with defaults.
- **Phase B:** chord/roman-numeral/function analysis (T/S/D), modulation-aware
  per-section tonic mapping, editable mapping presets.
- **Phase C:** polyphony/voice-leading, contour constraints, sidecar analysis,
  richer candidate ranking.

### 12.12 Tests

- Golden MIDI/MusicXML fixtures: major/minor, chromatics, modulations, octave
  leaps, pickup/grace notes, monophonic and polyphonic.
- Key detection and override; role-assignment round-trip in the library and
  project snapshots.
- Mapping: function preserved, no unintended role changes, no long-melody
  drift, register policy, max-leap guard, direction tie-break.
- Unmatched roles/chromatics fallback; no note dropped; flags surfaced.
- Undo/redo and re-run without disturbing unrelated notes.
- UI: preview, settings defaults, apply, per-note override.

### 12.13 Open questions (with defaults)

- Exact role vocabulary for non-diatonic scales → custom `custom-*` ids plus
  labels; no blocking.
- Function roles before Phase B → degree roles are used; the scale editor can
  already store function roles for later.
- Whether missing roles should be an error → no; default nearest + flag.
- Register policy → nearest-to-source by default.

---

## 13. Testing strategy

### 13.1 Tuning and library

- 12-EDO = 100 cents/step; 17-EDT = 3:1 after 17 steps; 17-EDO ~70.59;
  19-EDT; 27-EDT; 27 × 100¢ = 2700 cents; 53-EDO.
- Exact 3:1 over 17 steps; adjacent ratio `3^(1/17)`.
- Custom ratios and step-mode tunings.
- Labels: 17 → A–Q; 27 → A–Z, AA; 53 → A–Z, AA–AZ, BA; 703 → AAA.
- Colour determinism and contrast.
- Scale patterns, wrap totals, transposition, membership.
- Tuning-system CRUD, built-in protection, library round-trip, version
  rejection, corrupt-file handling.

### 13.2 Note model and persistence

- Legacy `.ustx` loads and renders identically.
- Migration from `tone` to identity and a `placedTuning` stamp.
- `SyncTuning` consistency.
- Tuning change preserves identity and stamps; undo restores exactly.
- Foreign-note detection: stamp mismatch, out-of-range invalidity, warning text.
- Foreign-note resolution commands (retune/adopt/revert) are undoable.
- Clone/copy/paste/split preserve identity and stamp.
- YAML round-trip with tuning/scales/identity/placement.
- Project snapshot survives library edit/delete.
- 12-EDO conventional labels and alpha secondary labels.

### 13.3 The 228 Hz regression test

A dedicated test:

1. Create a tuning system whose step frequency is 228 Hz (or use a fine-tuned
   note).
2. Build the phrase.
3. Assert `RenderPhrase.pitches` corresponds to 228 Hz (within float
   tolerance), not 233.082 Hz.
4. Assert `note.tone` is the nearest MIDI integer (58) and the relative cents
   offset is about −38.164.
5. For a fake external resampler, assert it receives the rounded integer cents
   (−38), not a 12-EDO note change.

This test protects the core promise.

### 13.4 Rendering and all singers

- Build a phrase per preset and assert continuous pitch values.
- Assert 12-EDO output is unchanged from baseline.
- Assert `RenderPhrase.hash` changes when tuning changes.
- Assert `preEffectHash`/model cache fingerprint changes.
- Classic `ResamplerItem`: nearest sample + expected cent offset; assert the
  optional exact float path reproduces 228 Hz for internal resamplers.
- Optional: measure F0 from `SineRenderer` (zero-crossing/FFT).
- Manual engine matrix for Classic, Worldline, DiffSinger, Enunu, Vogen,
  Voicevox; record voicebank/model and measured pitch.

### 13.5 UI

- Row count, labels, colours, period boundaries.
- Create/move/resize/delete on Uranian rows.
- Vertical drag by steps; fine tuning preserved.
- Exact audition frequency.
- Tuning manager CRUD/apply/undo.
- Scale manager pattern/scale CRUD/highlighting.
- Note properties identity/frequency.
- 12-EDO layout and conventional labels.
- Foreign note grey/hazard state, tooltip, and project warning.
- Foreign-note resolution actions and undo.
- Existing OpenUtau features still work (lyrics, expressions, vibrato,
  pitch curves, phonemes).

---

## 14. Phased plan

| Phase | Work | Estimate | Depends on |
|---|---|---|---|
| 0 | Baseline: build, tests, golden 12-EDO values, audit `tone` uses | 1–2 days | — |
| 1 | Core tuning math, labels, colours, scales, pitch axis + tests | 2–3 days | 0 |
| 2 | Tuning-system/scale library + persistence + CRUD tests | 2–4 days | 1 |
| 3 | Note/project model, `SyncTuning`, placement stamps, migration, commands, `.ustx` | 3–5 days | 1, 2 |
| 4 | Render/playback/audition, cache fingerprint, 228 Hz test, exact internal resampler path, all-singer verification | 3–5 days | 3 |
| 5 | Uranian piano-roll UI: axis, gutter, notes, drag/hit-test, foreign-note styling | 5–8 days | 3, 4 |
| 6 | Tuning manager, scale manager, note properties, preferences | 3–5 days | 5 |
| 7 | Import/export warnings, copy/paste, docs, polish | 2–4 days | 4, 6 |
| 8 | Performance/cross-platform/packaging | 2–4 days | 7 |

The UI phase is the critical path. Phases 1–4 can be tested without touching
the piano roll.

**First milestone:** a native 17-EDT project that loads, shows a Uranian gutter,
creates/drags notes, saves/reopens, and plays exact frequencies through one real
singer. Then add the tuning/scale managers and verify every singer type.

---

## 15. Risks and mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Piano-roll pitch-axis refactor touches many call sites | High | `UPitchAxis`; keep x-only calls; migrate note geometry before pitch overlays; headless tests |
| External resampler integer-cent precision | Low–medium | Document ±0.5 cent; add float pitch for internal renderers; never quantize to 12-EDO |
| Some models internally quantize to note names | Medium | Feed continuous f0; verify per model; document model limits; all singers still usable |
| Cache reuse after tuning change | High | Include tuning/pitch fingerprint in `preEffectHash` |
| Tuning change is lossy | Medium | Preserve identity/stamp; grey/hazard foreign notes; explicit retune/adopt/revert; undo |
| Foreign notes overwhelm the composition | Medium | Banner count, per-note hazard, bulk retune; optionally mute invalid notes |
| Large division counts / tall grids | Medium | Register count cap; visible-row rendering; colour cache |
| MIDI export is lossy | Medium | Explicit warning; optional pitch-bend/sidecar later |
| 12-EDO regression | High | Compatibility contract; golden tests; keep `tone`/`tuning` |
| User expects 12-EDO conventional names | Medium | Conventional names are primary for 12-EDO; alpha labels remain secondary; other tunings use alpha |
| Library version/migration | Medium | Versioned JSON; built-ins always available; project snapshots authoritative |

---

## 16. File-by-file implementation map

### New core files

```
OpenUtau.Core/Tuning/UTuningConfig.cs
OpenUtau.Core/Tuning/UTuningSystem.cs
OpenUtau.Core/Tuning/UTuningLibrary.cs
OpenUtau.Core/Tuning/UTuningPresets.cs
OpenUtau.Core/Tuning/UScale.cs
OpenUtau.Core/Tuning/UScalePreset.cs
OpenUtau.Core/Tuning/UPitchLabel.cs
OpenUtau.Core/Tuning/UPitchPalette.cs
OpenUtau.Core/Tuning/UPitchAxis.cs
OpenUtau.Core/Tuning/UPitchMath.cs
OpenUtau.Core/Commands/TuningCommands.cs
OpenUtau.Core/Commands/ScaleCommands.cs
```

### New UI files

```
OpenUtau/ViewModels/UranianTuningViewModel.cs
OpenUtau/Views/UranianTuningDialog.axaml(.cs)
OpenUtau/ViewModels/TuningManagerViewModel.cs
OpenUtau/Views/TuningManagerDialog.axaml(.cs)
OpenUtau/ViewModels/ScaleManagerViewModel.cs
OpenUtau/Views/ScaleManagerDialog.axaml(.cs)
```

### Modified files

| File | Change |
|---|---|
| `OpenUtau.Core/Ustx/UProject.cs` | tuning/scale snapshots, tonic, highlighting; tuning-aware `CreateNote`; template clone |
| `OpenUtau.Core/Ustx/UNote.cs` | identity fields, `TuningTone`, `placedTuning`, `SyncTuning`, `AdjustedTone`, clone |
| `OpenUtau.Core/Ustx/UPart.cs` | sync tuning in validate/after-load |
| `OpenUtau.Core/Pipeline/PhraseSource.cs` | copy exact tone/step/frequency for diagnostics |
| `OpenUtau.Core/Render/RenderPhrase.cs` | cache fingerprint; no DSP change |
| `OpenUtau.Core/Classic/ResamplerItem.cs` | optional float exact pitch for internal renderers |
| `OpenUtau.Core/Classic/WorldlineRenderer.cs`, `Render/Worldline.cs` | use exact pitch if added |
| `OpenUtau.Core/Commands/NoteCommands.cs`, `ProjectCommands.cs` | step transpose, tuning/scale commands, foreign-note resolution |
| `OpenUtau.Core/Commands/ScaleCommands.cs` | scale CRUD and application |
| `OpenUtau.Core/Format/USTx.cs` | schema version, fields, migration |
| `OpenUtau.Core/Format/MidiWriter.cs` | nearest-step import, export warning |
| `OpenUtau.Core/Format/Ust.cs`, `VSQx.cs`, `MusicXML.cs`, `Commonnote.cs`, `SVP.cs`, `Ufdata.cs` | identity-aware create/import |
| `OpenUtau/ViewModels/NotesViewModel.cs` | pitch axis, row mapping, focus/scroll, creation |
| `OpenUtau/ViewModels/NotesViewModelHitTest.cs` | row vs semitone hit testing |
| `OpenUtau/ViewModels/NotePropertiesViewModel.cs` | Uranian identity/frequency/step |
| `OpenUtau/ViewModels/PianoRollViewModel.cs` | tuning/scale menu entries |
| `OpenUtau/Controls/TrackBackground.cs` | Uranian rows/labels/colours/periods |
| `OpenUtau/Controls/NotesCanvas.cs` | exact note placement, pitch colours |
| `OpenUtau/Controls/PianoRoll.axaml(.cs)` | binds, toolbar, audition |
| `OpenUtau/Views/NoteEditStates.cs` | step drag, exact audition, pitch conversion |
| `OpenUtau/Views/MainWindow.axaml(.cs)` | tuning/scale menu entries/dialogs |
| `OpenUtau/ViewConstants.cs` | row-count aliases |
| `OpenUtau/ViewModels/PreferencesViewModel.cs`, `OpenUtau.Core/Util/Preferences.cs` | default tuning, colours, labels, register count |
| `OpenUtau.Core/Util/PathManager.cs` | tuning-library path |

### Tests

```
OpenUtau.Test/Core/Tuning/UTuningConfigTest.cs
OpenUtau.Test/Core/Tuning/UTuningLibraryTest.cs
OpenUtau.Test/Core/Tuning/UScaleTest.cs
OpenUtau.Test/Core/Tuning/UPitchAxisTest.cs
OpenUtau.Test/Core/Tuning/UNoteTuningTest.cs
OpenUtau.Test/Core/Tuning/ForeignNoteTest.cs
OpenUtau.Test/Core/Tuning/TuningRenderTest.cs
OpenUtau.Test/Core/Tuning/ExactFrequency228HzTest.cs
OpenUtau.UiTest/UranianPianoRollTest.cs
OpenUtau.UiTest/ForeignNoteUiTest.cs
OpenUtau.UiTest/TuningManagerTest.cs
```

---

## 17. Remaining questions

Resolved by the owner and now in the design:

- 12-EDO uses conventional note names as primary labels.
- Notes stay on tuning rows, with fine tuning for arbitrary offsets.
- Tuning changes preserve pitch identity; foreign notes are greyed, hazard-marked,
  and warned about, with the original tuning system recorded per note.
- Foreign notes are muted by default; a preference can force them to play.
- Scales are owned by exactly one tuning system.
- Third-party resampler integer-cent precision is accepted; internal renderers
  can be exact.
- Melody Transfer Lab is specified in §12 as role-based, function-preserving
  import (MIDI/MusicXML → target tuning), with every policy a setting.

Still open, with sensible defaults that do not block implementation:

1. **12-EDO scale extras.** Major and Natural Minor are required and will ship
   first. Should Harmonic Minor, Melodic Minor, and pentatonic also be built in?
   *Default: add them only when requested.*

2. **Tuning-system export/import.** Should a tuning system be exportable as a
   shareable JSON file, or is the local library enough? *Default: local library
   first; add export later.*

3. **Pitch colours on notes.** Always colour notes by pitch identity, or only
   the gutter/rows with an optional note-fill preference? *Default: gutter/rows
   always; note fill optional; foreign notes always grey.*

---

## 18. Requirements traceability

| Requirement | Where covered |
|---|---|
| True Uranian piano roll (rows = steps) | §5, §10 |
| Dynamic rows/labels/colours/period boundaries | §6, §10 |
| Default 17-EDT | §7.2, §10.8 |
| 12-EDO with major/minor built in | §7.2 |
| 12-EDO conventional names primary | §10.2 |
| Notes on tuning rows + fine tune | §8.4 |
| Foreign notes preserve identity and are flagged | §8.3, §8.6 |
| Note placement tuning provenance | §8.1, §8.6, §11.1 |
| Resampler precision options | §2.3, §9.2–9.3, Appendix E |
| Custom tuning systems saved | §7 |
| Custom scales saved to tuning systems | §7.5 |
| All singers supported | §9.2 |
| Backend mostly untouched | §4.1–4.2 |
| No 12-EDO quantization of sounding pitch | §2, §13.3 |
| Exact frequency playback | §2, §9 |
| Project save/load/recovery | §11 |
| Undo/redo, copy/paste | §8.5, §10.4 |
| Lyrics, phonemizers, expressions, vibrato, pitch curves | §4.1 |
| Not a full DAW | Scope: reuse OpenUtau; no new DAW features |
| Melody Transfer Lab (role-based, function-preserving) | §12 |
| Cross-platform | Existing Avalonia stack; no platform-specific pitch code |
| Editor usable without a singer | `SineRenderer` fallback |

---

## 19. Appendices

### A. The 228 Hz frequency path

```
f = 228 Hz
midiFloat = 69 + 12*log2(228/440) = 57.6183636077
tone = round(midiFloat) = 58            // A#3 sample/model note only
detune = (57.6183636077 - 58) * 100 = -38.1636 cents
RenderPhrase.pitches = 5761.836 cents  // continuous, never rounded to 5800
frequency from renderer = 440*2^((5761.836/100 - 69)/12) = 228 Hz
```

External UTAU resampler receives `tone = 58` and `-38` cents (integer), which
produces ~228.02 Hz, not 233.08 Hz.

### B. Tuning quick reference

| Tuning | Divisions | Period | Cents/step | Labels |
|---|---:|---|---:|---|
| 17-EDT | 17 | 3:1 | 111.879 | A–Q |
| 12-EDO | 12 | 2:1 | 100.000 | C-based names primary; A–L secondary |
| 17-EDO | 17 | 2:1 | 70.588 | A–Q |
| 19-EDT | 19 | 3:1 | 100.103 | A–S |
| 27-EDT | 27 | 3:1 | 70.442 | A–Z, AA |
| 27 × 100¢ | 27 | 4.757:1 | 100.000 | A–Z, AA |
| 53-EDO | 53 | 2:1 | 22.642 | A–Z, AA–AZ, BA |

### C. 12-EDO compatibility mapping

The built-in 12-EDO system uses A = 0 / 440 Hz:

```
step  = tone - 69
tone  = step + 69
pitchIndex = mod(step, 12)
period = floor(step / 12)
TuningTone = 69 + step = tone
AdjustedTone = tone + tuning/100
```

This preserves existing 12-EDO behavior exactly while keeping the same note
model as every other tuning.

### D. Resampler precision and options

This appendix answers the practical question: *if external UTAU resamplers only
accept integer cents, can we still get the frequency we want, and why not just
bypass them?*

**What a resampler does.** Classic UTAU voicebanks store recorded samples (often
one or a few pitches per phoneme). A resampler takes a sample, the target pitch
curve, the envelope, velocity, and flags, and produces audio at the requested
pitch and duration. It is the pitch-shifting/time-stretching engine for
Classic-style voicebanks. It is not a 12-EDO note selector; it shifts the sample
continuously.

**Where the integer cents come from.** OpenUtau's `ResamplerItem` builds an
`int[] pitches` array in cents relative to the selected sample's `tone`. This is
the legacy UTAU plugin protocol. The internal `WorldlineResampler` and
`HifisamplerResampler` implement the same interface, so they also receive
integer cents today. The `WORLDLINE-R` renderer is different: it uses
`Worldline` directly with a float f0. DiffSinger, Enunu, Vogen, and Voicevox
also use float f0.

**How audible is 0.5 cent?**

- 1 cent is 1/100 of a semitone. At A4, 1 cent ≈ 0.254 Hz; 0.5 cent ≈ 0.127 Hz.
- The just-noticeable difference for pitch is roughly 5–10 cents for typical
  musical tones, and about 1–3 cents for pure tones under careful comparison.
- 0.5 cent is below the practical audibility threshold for almost all listeners
  and musical contexts. It does not make a Uranian pitch sound like a 12-EDO
  note: the nearest 12-EDO note may be up to 50 cents away, which is 100 times
  larger.
- For the 228 Hz example, the external-resampler rounding produces ~228.02 Hz
  instead of 228.000 Hz — a 0.02 Hz difference.

So the precision loss is real but musically negligible. The important point is
that it is not a 12-EDO quantization; it is a sub-cent rounding inside a
third-party plugin protocol.

**Can we bypass the resamplers?**

- For Classic voicebanks, the resampler is the pitch-shifting engine. You cannot
  remove it without replacing it with another pitch-shifting engine.
- You can choose `WORLDLINE-R` for Classic voicebanks; it uses float f0 and can
  be exact. It may not support every feature/flag that the Classic resampler
  path does, so it is a renderer choice, not a universal replacement.
- Model-based singers (DiffSinger/Enunu/Vogen/Voicevox) do not use the Classic
  resampler path; they take float f0 and can be exact within the model.
- For the built-in Classic resamplers, add a `double[]`/`float[]` exact pitch
  array to `ResamplerItem` and use it in `WorldlineResampler`/`HifisamplerResampler`.
  Keep the integer array for external plugins. This makes the built-in path
  exact without writing a new resampler.

**Could we write our own resampler?**

Yes. OpenUtau already has an `IResampler` interface and internal resamplers.
Writing a new one is possible, but modifying the existing internal resamplers
to accept float pitch is simpler and gives the same result. A new resampler
would still have to be selected by the user; it would not change third-party
plugins.

**Recommended plan.**

1. Keep all external UTAU resamplers usable (integer cents, ±0.5 cent).
2. Add a float exact pitch path to the internal Classic resamplers.
3. Prefer `WORLDLINE-R` or model-based singers when exactness is critical.
4. Document the precision per engine in the engine matrix.
5. Do not quantize the app's pitch to 12-EDO under any circumstances.

If the owner later requires mathematical exactness for external plugins, the
only options are to change the plugin protocol (not compatible with existing
plugins) or replace those plugins with an internal renderer/resampler.

### E. Glossary

- **step**: continuous equal-division index; integer steps are pitch rows.
- **period/register**: a repeating block of `divisions` steps.
- **pitchIndex**: zero-based identity within a period (A = 0).
- **TuningTone**: exact continuous fractional semitone of the tuning step.
- **AdjustedTone**: `TuningTone + tuning/100`; the sounding pitch.
- **tone**: derived nearest-MIDI integer for sample/model selection only.
- **pitch axis**: the UI mapping between rows, steps, and fractional semitones.

### F. Engine verification matrix

How each renderer consumes the Uranian pitch, and how it is verified. The
sounding pitch is always the continuous `RenderPhrase.pitches`; only sample or
model selection uses the nearest integer `tone`.

| Engine / path | Pitch input | Precision | Verification |
|---|---|---|---|
| SineRenderer | continuous `phrase.pitches` | exact float | `SineFallbackTest`; no singer needed |
| Classic + Worldline (built-in) | `ResamplerItem.exactPitches` (float cents relative to the sample) | exact float | float pitch path; gated `RealSingerPitchSmokeTest` |
| Classic + Hifisampler (built-in) | same float `exactPitches` path | exact float | `HifiNotePitch` exact test; gated `RealSingerPitchSmokeTest` |
| Classic + external UTAU plugin | nearest sample `tone` + integer cents | ±0.5 cent (plugin protocol) | not exact by design; documented limitation |
| Worldline-R renderer | continuous f0 from `phrase.pitches` | exact float | phrase-level exact pitch; model measurement needs a venue |
| DiffSinger | `note_seq` (nearest names) + continuous `f0_seq` | input exact; model-dependent output | gated `DiffSingerPitchSmokeTest`: model tracks a note 47.5¢ from either semitone within 0.3 semitone |
| Enunu | continuous f0 | model-dependent | needs an Enunu server and voicebank |
| Vogen | continuous f0 | model-dependent | needs a Vogen model |
| Voicevox | continuous f0 | model-dependent | needs a Voicevox engine |

Run the live measurements against local voicebanks:

```
OPENUTAU_TEST_CLASSIC_SINGER="C:\path\to\Voicebank"   dotnet run --project OpenUtau.Test
OPENUTAU_TEST_SINGERS="C:\path\to\Singers"            dotnet run --project OpenUtau.Test
```

The Classic test loads the real voicebank, builds a 17-EDT note at A4 = 440 Hz,
and asserts the phrase reaches the renderer at exactly 6900 cents. The
DiffSinger test runs the real pitch predictor on a note 47.5 cents from either
12-EDO semitone and asserts the predicted f0 stays continuous (not quantized).

---

## 20. Implementation status

This section is a living checklist of what has been implemented in the fork so
far. It is not part of the original design contract.

### Done

- [x] `OpenUtau.Core/Tuning`: `UTuningConfig`, `UTuningSystem`, `UTuningLibrary`,
  `UScale`, `UPitchLabel`, `UPitchPalette`, `UPitchAxis`, `UTuningStamp`,
  `UTuningLibraryManager`.
- [x] Tuning math, validation, stable signatures, built-in systems, built-in
  12-EDO Major/Natural Minor, 17-EDT Uranian scales.
- [x] User tuning-system and scale CRUD with JSON persistence.
- [x] Built-in tuning presets are editable; edited built-ins persist as
  overrides and can be reset to the shipped defaults.
- [x] A tuning system can mark any owned scale as its persisted default
  (`defaultScaleId`, Tuning Manager → Scales → “Set as default”). New
  projects and a fresh Apply use it. 17-EDT otherwise prefers “Uranian
  Decatonic”, then the Uranian Diatonic reference. The saved 17-EDT library
  marks the user's “Math” scale as the default.
- [x] Note identity `(period, pitchIndex)`, exact `TuningTone`, fine tuning,
  placement stamps, invalid/foreign detection, clone support.
- [x] `UProject` tuning/scale snapshots, active scale, tonic, highlighting.
- [x] New projects default to 17-EDT; old projects load as 12-EDO.
- [x] `.ustx` schema version 0.11 with migration and new fields.
- [x] `ChangeTuningCommand`, `SetActiveScaleCommand`,
  `SetScaleHighlightingCommand`, `ResolveForeignNotesCommand`.
- [x] Phrase pipeline mutes foreign/invalid notes by default and honors the
  `PlayForeignNotes` preference.
- [x] Uranian piano-roll rows: dynamic row count, alpha/number/register labels,
  pitch colours, period boundaries, scale highlighting. Standard 12-EDO uses
  the same row engine with conventional note names as the primary label.
- [x] Note creation, selection, vertical movement and pitch audition by tuning
  step; 12-EDO path preserved.
- [x] Note pitch colours and foreign/invalid hazard badge.
- [x] New notes start with a flat pitch curve by default (no automatic
  portamento snap), so they sound at their exact tuning pitch. Toggle in
  Preferences → Appearance; existing notes can be flattened with
  Reset → Reset pitch bends.
- [x] "Reset pitch bends" also clears the PITD deviation curve over the
  affected range, so stale loaded/rendered pitch curves no longer override
  the notes. Pitch baking uses the exact `AdjustedTone` rather than the
  nearest-MIDI `tone`.
- [x] Tonic selector in the piano roll (the Key control selects the scale tonic
  for Uranian tunings and the conventional key for 12-EDO). Gutter numbers are
  scale degrees relative to that tonic.
- [x] Project open/save dialogs start in a writable directory (recent directory
  if writable, otherwise Documents, then the OpenUtau data directory), avoiding
  the read-only filesystem default on macOS.
- [x] Automatic update check on launch is removed; Help → Check for updates
  remains manual.
- [x] Preferences toggle for playing foreign notes.
- [x] Tuning manager dialog (list, new, duplicate, delete, edit core, edit
  scales, apply to project, retune/adopt foreign notes).
- [x] Pre-effect hash includes the exact pitch curve, so model caches
  (Enunu/Voicevox) invalidate when the tuning changes.
- [x] Pragmatic MIDI import mapping (nearest tuning step) and 12-EDO
  interchange warnings on MIDI and UST export. Exact tuning is preserved only
  by `.ustx`; the rendered/audio export remains exact.
- [x] Exact float pitch path for the internal Worldline and Hifisampler
  resamplers. External UTAU plugins remain integer-cent by protocol.
- [x] Core tests for tuning math, labels, colours, scales, axis, library,
  note model, commands, and persistence. UI smoke tests cover the Uranian grid
  and the tuning manager.
- [x] Scale-manager polish: live interval-pattern validation, degree chips,
  duplicate scale, and a persisted per-system default scale with UI.
- [x] Note Properties pitch readout: label/degree/register, step, exact Hz, and
  MIDI-float with nearest tone and detune.
- [x] Scale-manager core coverage: pattern validation, duplicate, and persisted
  default-scale tests.
- [x] Engine verification matrix (Appendix F): Sine, Classic Worldline and
  Hifisampler exact float paths, external-plugin limitation, and model paths.
- [x] Gated real-singer Classic smoke test (`OPENUTAU_TEST_CLASSIC_SINGER`)
  asserting a real voicebank receives the exact 17-EDT pitch.
- [x] Gated DiffSinger pitch-model measurement (`OPENUTAU_TEST_SINGERS`): a
  note 47.5 cents from either semitone is tracked as continuous f0.
- [x] Performance/packaging: the piano-roll `UPitchAxis` is cached per tuning
  snapshot instead of allocated on every access, and deterministic pitch
  colours share immutable brushes instead of allocating per note per frame.
  `global.json` pins the .NET 10 SDK (any 10.0.x feature band) so a missing SDK
  fails clearly instead of with `NETSDK1045`. Cross-platform builds remain the
  existing CI matrix (Windows/macOS/Linux); the tuning code is platform-agnostic.
- [x] Melody Transfer Lab Phase A: MIDI/MusicXML import, key/degree analysis,
  scale-role metadata + role editor, function-preserving mapping (role-first,
  nearest-to-source register, direction tie-break, fallbacks), preview/apply,
  and persisted settings (Preferences → Melody import and the import dialog).
- [x] Melody Transfer Lab Phase B (chords): chords are grouped across all
  source tracks, matched to major/minor/diminished/augmented/seventh/sus
  templates, labelled with roman numerals and inversions, and mapped to a
  tonic/subdominant/dominant function that feeds the function role layer.
- [x] Melody Lab modulation: every MusicXML key change becomes a timed key
  section using the current time signature; MIDI still uses windowed detection.
- [x] Melody Lab multi-track import: "Import all source tracks" maps and adds
  one target track per source part, still as one undo group.
- [x] Melody Lab voice-leading guard: at each onset, mapped voices keep their
  source low-to-high order by shifting crossing voices by whole periods, which
  preserves each note's role/pitch class. Toggleable (default on).

### Still to do

- [ ] Melody Transfer Lab Phase C (rest): velocity carry, sidecar analysis,
  and richer voice-leading constraints.
- [ ] Model-engine measurements for Enunu, Vogen and Voicevox against their
  engines/models. DiffSinger, Classic, Worldline, Hifisampler and Sine are
  documented and covered.
