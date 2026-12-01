# UranianOpenUtau

This fork of [OpenUtau](https://github.com/stakira/OpenUtau) adds a native
Uranian tuning workflow and a role-based melody transfer lab on top of the
existing editor, render pipeline, singers, and project format. The full design
and implementation status are in
[URANIAN_INTEGRATION_DESIGN.md](URANIAN_INTEGRATION_DESIGN.md).

> **This fork assumes you are already familiar with OpenUtau.** For base
> installation, singers, phonemizers, resamplers, plugins, and general editor
> usage, see the upstream project and wiki:
> [stakira/OpenUtau](https://github.com/stakira/OpenUtau) and the
> [OpenUtau wiki](https://github.com/stakira/OpenUtau/wiki).

## Tuning and piano roll
- Configurable equal-division tuning systems (**17-EDT default**, 12-EDO and
  other built-ins) with saved tuning-system and scale libraries.
- Continuous fractional-semitone pitch: the tuning step is the source of truth;
  the nearest MIDI note is only a sample/model selector. The sounding pitch is
  never rounded to 12-EDO.
- Uranian piano roll: rows are tuning steps, dynamic register count, alpha
  labels plus relative degree numbers, pitch colours, period boundaries,
  scale highlighting, and conventional note names in 12-EDO.
- Scale roles: optional degree/function metadata, a role editor with live
  pattern validation and degree chips, duplicate scale, and a persisted default
  scale per tuning system.
- Foreign notes: notes placed in a different tuning are preserved, flagged,
  and muted by default; retune/adopt/revert are undoable.
- Note Properties shows pitch identity (label/degree/register), step, exact Hz,
  and MIDI-float with nearest note and detune.

## Pitch and rendering
- New notes start with a flat pitch curve by default; “Reset pitch bends” also
  clears the PITD deviation curve so stale loaded/rendered pitch no longer
  detunes notes.
- Exact float pitch for the built-in Worldline and Hifisampler resamplers;
  external UTAU plugins remain integer-cent by protocol.
- Cached pitch axis and shared pitch brushes in the piano roll.
- The render path stays continuous; audio export is exact.

## Melody Transfer Lab
Function-preserving MIDI/MusicXML import (not absolute-pitch preservation):
- Key detection (windowed for MIDI), MusicXML key changes as timed sections,
  scale-degree roles, chromatic flags, and chord/roman-numeral analysis with
  tonic/subdominant/dominant function tags.
- Role-first mapping into a target 17-EDT scale with nearest-to-source
  register, direction tie-breaks, max-leap and fallback policies, and an
  optional no-voice-crossing guard.
- Import one melodic track or all pitched tracks (one target track per source
  part), with a preview and one undoable apply.
- Every policy has a persisted default (Preferences → Melody import and the
  import dialog), so an import can run without prompting.
- Remaining work (velocity carry, sidecar analysis, richer voice-leading) and
  Enunu/Vogen/Voicevox measurements are tracked in the design document.

## Interchange
- `.ustx` remains the authoritative format and preserves the exact tuning.
- MIDI and UST export warn that they use 12-EDO note numbers for non-12-EDO
  projects.

## Building and running
- Requires the **.NET 10 SDK** (pinned by `global.json`; any 10.0.x feature band
  is accepted).
- `dotnet build OpenUtau.slnx -c Debug`
- `dotnet run --project OpenUtau`
- Tests: `dotnet run --project OpenUtau.Test/OpenUtau.Test.csproj` and
  `dotnet run --project OpenUtau.UiTest/OpenUtau.UiTest.csproj`.
- Gated live tests: `OPENUTAU_TEST_CLASSIC_SINGER` (Classic voicebank folder),
  `OPENUTAU_TEST_SINGERS` (DiffSinger voicebanks), `ENUNU_TEST_VOICE`, and
  `OPENUTAU_BRIDGE_DISCOVERY`.
