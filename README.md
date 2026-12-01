# UranianOpenUtau

A fork of [OpenUtau](https://github.com/stakira/OpenUtau) where tuning and
scales are yours to define: any equal division of any period, not just
12-semitone octaves and 7-note major/minor scales.

![Uranian piano roll](Misc/Screenshots/piano-roll.png)

*17-EDT piano roll: rows are tuning steps, with degree labels, scale highlighting, and pitch colours.*

## The idea

OpenUtau's editor and render pipeline assume twelve equal semitones per octave
and a fixed diatonic grid. This fork makes tuning a first-class data model
instead.

A **tuning system** defines the divisions, the period (octave, tritave, or a
custom ratio or cents), the reference pitch, and the register range. A **scale**
defines an interval pattern, its degrees, their roles, and a default tonic.
The piano roll, pitch rendering, singers, resamplers, playback, and project
handling are the same OpenUtau systems, now fed exact continuous pitch.

| Stock OpenUtau | UranianOpenUtau |
|---|---|
| 12 equal semitones per octave | any equal division of any period |
| fixed semitone piano-roll rows | piano-roll rows are tuning steps |
| major/minor scales | any scale, with degree roles and a default tonic |
| pitch is a 12-EDO note | continuous frequency, exact rendering |

## What you can do
- **Build tunings.** 17-EDT by default; 12-EDO and other presets built in. Set
  divisions, period ratio or cents per step, reference pitch, and register
  range; save, duplicate, edit, or reset systems.
- **Build scales.** Interval patterns with roles on degrees (tonic,
  subdominant, dominant, function tags), default tonics, and a per-system
  default scale.
- **Compose on tuning steps.** Piano-roll rows are steps, with degree labels,
  scale highlighting, period boundaries, and pitch colours.
- **Hear exact pitch.** Continuous fractional semitones, never rounded to
  12-EDO. Built-in Worldline and Hifisampler are exact.
- **Import by function.** MIDI/MusicXML → key, degrees, chords/roman numerals →
  realized in your tuning by role, with preview and undo.

## What are 17-EDT and 12-EDO?

Both are **equal divisions of a period**. EDO divides the octave; EDT divides
the tritave.

| System | Divisions | Period | Step size | In this fork |
|---|---:|---|---:|---|
| **12-EDO** | 12 | octave (2:1) | 100 ¢ | built-in; conventional note names |
| **17-EDT** | 17 | tritave (3:1) | ≈111.88 ¢ | default tuning |
| custom | any | any ratio or cents | derived | create and save your own |

A tritave is a 3:1 frequency ratio (about 19 semitones), so a 17-EDT period is
wider than an octave. Step mode is also supported: a fixed number of cents per
step for any period. 17-EDO, 19-EDT, 27-EDT, 27 × 100¢, and 53-EDO are built in
as well.

![Tuning manager](Misc/Screenshots/tuning-manager.png)

*Tuning Systems: a 17-EDT variant with a custom scale, degree roles, and a default.*

## Pitch is exact, not rounded

The tuning step is the source of truth. Sounding pitch is a continuous
fractional semitone; the integer MIDI note is only used to choose the nearest
sample or model note. For example, a note at 228 Hz is *not* forced to A#3
(233.082 Hz):

| Pitch | Frequency | Continuous semitone | Nearest MIDI | Offset |
|---|---:|---:|---:|---:|
| A3 | 220.000 Hz | 57.000 | 57 | 0 ¢ |
| the note | **228.000 Hz** | **57.618** | **58** | **−38.164 ¢** |
| A#3 | 233.082 Hz | 58.000 | 58 | 0 ¢ |

The renderer receives 5761.836 cents, not 5800. Built-in Worldline and
Hifisampler are exact; external UTAU resamplers use integer cents by protocol
(±0.5 ¢). Note Properties shows the identity, step, Hz, and detune.

## Melody Transfer Lab

Import is **function-preserving**, not pitch-preserving: the melody is realized
in the target tuning by matching the role each note plays, not by chasing its
original 12-EDO frequency.

| Stage | What happens |
|---|---|
| Analyze | key (windowed for MIDI, timed key changes for MusicXML), scale degrees, chromatic flags, chords/roman numerals and functions |
| Map | role/degree → target scale; role-first, nearest-to-source register, direction tie-break, max leap, fallbacks |
| Review | preview, flags, per-note overrides, one or all source tracks |
| Apply | new target track(s) in one undo group; the target tuning is applied if needed |

![Melody import](Misc/Screenshots/melody-import.png)

*Melody import: analyze a MIDI/MusicXML file, choose the target tuning/scale, review the preview, and apply.*

Every policy has a persisted default (Preferences → Melody import and the
import dialog), so an import can run without prompting. A no-voice-crossing
guard keeps simultaneous voices in source order.

## Tuning provenance

Notes keep the tuning system they were placed in. If the project tuning changes,
notes from another system are preserved, greyed and hazard-marked, and muted by
default. Retune, adopt, or revert are undoable commands.

## Notes

- `.ustx` is authoritative and keeps the exact tuning; MIDI/UST export warns
  about their 12-EDO note numbers.
- Familiarity with OpenUtau is assumed. For installation, singers,
  phonemizers, and resamplers, see the
  [upstream repository](https://github.com/stakira/OpenUtau) and
  [wiki](https://github.com/stakira/OpenUtau/wiki).
- Full design and status: [URANIAN_INTEGRATION_DESIGN.md](URANIAN_INTEGRATION_DESIGN.md).

## Build
Requires the .NET 10 SDK (pinned by `global.json`).

```
dotnet run --project OpenUtau
```

Tests:

```
dotnet run --project OpenUtau.Test/OpenUtau.Test.csproj
dotnet run --project OpenUtau.UiTest/OpenUtau.UiTest.csproj
```
