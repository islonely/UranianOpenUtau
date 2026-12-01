# UranianOpenUtau

A fork of [OpenUtau](https://github.com/stakira/OpenUtau) for building your own
tuning systems instead of the standard 12-semitone, 7-note major/minor system.

OpenUtau assumes twelve equal semitones per octave and a diatonic scale. This
fork treats tuning and scales as data: pick the equal division, the period, the
reference pitch, and the scale, then compose on those steps. Everything else —
singers, phonemizers, resamplers, playback, and project handling — is OpenUtau.

> Familiarity with OpenUtau is assumed. For installation and base usage, see
> the [upstream repository](https://github.com/stakira/OpenUtau) and
> [wiki](https://github.com/stakira/OpenUtau/wiki).

## Core features
- **Any equal-division tuning.** 17-EDT is the default, 12-EDO is built in, and
  you can define, save, duplicate, and reset your own systems (divisions,
  period ratio or cents per step, reference pitch/frequency, register count,
  colours).
- **Any scale.** Build scales as interval patterns, assign roles to degrees
  (tonic, subdominant, dominant, function tags, …), choose a default tonic, and
  mark a scale as the tuning's default.
- **A tuning-step piano roll.** Rows are tuning steps instead of semitones,
  with pitch identity/degree labels, scale highlighting, period boundaries, and
  pitch colours. 12-EDO keeps conventional note names.
- **Exact pitch.** The tuning step is the source of truth; sounding pitch stays
  continuous and is never rounded to 12-EDO. Built-in Worldline and Hifisampler
  are exact; Note Properties shows identity, step, Hz, and detune.
- **Role-based melody import.** MIDI/MusicXML is analyzed for key, degrees, and
  chords/roman numerals, then realized in your tuning by role rather than
  absolute pitch, with preview, undo, and one-or-all-track import.
- **Tuning provenance.** Notes keep the tuning they were placed in; foreign
  notes are flagged and muted until resolved.

Full design and status: [URANIAN_INTEGRATION_DESIGN.md](URANIAN_INTEGRATION_DESIGN.md).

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
