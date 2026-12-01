
# UranianOpenUtau

This fork of [OpenUtau](https://github.com/stakira/OpenUtau) adds a native
Uranian tuning workflow and a role-based melody transfer lab on top of the
existing editor, render pipeline, singers, and project format. The full design
and implementation status are in
[URANIAN_INTEGRATION_DESIGN.md](URANIAN_INTEGRATION_DESIGN.md).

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

---

# OpenUtau

OpenUtau is a free, open-source editor made for the UTAU community.

[![Build](https://img.shields.io/github/actions/workflow/status/stakira/OpenUtau/build.yml?style=for-the-badge)](https://github.com/stakira/OpenUtau/actions/workflows/build.yml)
[![Discord](https://img.shields.io/discord/551606189386104834?style=for-the-badge&label=discord&logo=discord&logoColor=ffffff&color=7389D8&labelColor=6A7EC2)](https://discord.gg/UfpMnqMmEM)
[![QQ Qroup](https://img.shields.io/badge/QQ-485658015-blue?style=for-the-badge)](https://qm.qq.com/cgi-bin/qm/qr?k=8EtEpehB1a-nfTNAnngTVqX3o9xoIxmT&jump_from=webapi)
[![Trello](https://img.shields.io/badge/trello-go-blue?style=for-the-badge&logo=trello)](https://trello.com/b/93ANoCIV/openutau)

## Getting started

[![Download](https://img.shields.io/static/v1?style=for-the-badge&logo=github&label=download&message=windows-x64&labelColor=FF347C&color=4ea6ea)](https://github.com/stakira/OpenUtau/releases/latest/download/OpenUtau-win-x64.zip)</br>
[![Download](https://img.shields.io/static/v1?style=for-the-badge&logo=github&label=download&message=linux-x64&labelColor=FF347C&color=4ea6ea)](https://github.com/stakira/OpenUtau/releases/latest/download/OpenUtau-linux-x64.tar.gz)

It is **strongly recommended** that you read these Github wiki pages before using the software.
- [Getting-Started](https://github.com/stakira/OpenUtau/wiki/Getting-Started)
- [Resamplers](https://github.com/stakira/OpenUtau/wiki/Resamplers-and-Wavtools)
- [Phonemizers](https://github.com/stakira/OpenUtau/wiki/Phonemizers)
- [FAQ](https://github.com/stakira/OpenUtau/wiki/FAQ)

- [中文使用说明](https://opensynth.miraheze.org/wiki/OpenUTAU/%E4%BD%BF%E7%94%A8%E6%96%B9%E6%B3%95)

## How to contribute

Tried OpenUtau and not satisfied? Don't just walk away! You can help:
- Report issues on our [Discord server](https://discord.gg/UfpMnqMmEM) or Github.
- Suggest features on Discord or Github.
- Add or update translations for your language by editing the matching file in [OpenUtau/Strings](OpenUtau/Strings).

Know how to code? Got an idea for an improvement? Don't keep it to yourself!
- Contribute fixes via pull requests.
- Check out the development roadmap on [Trello](https://trello.com/b/93ANoCIV/openutau) and discuss it on Discord.

## Plugin development

Want to contribute plugins to help other users? Check out our API documentation:
- [Editing Macros API Document](OpenUtau.Core/Editing/README.md)
- [Phonemizers API Document](OpenUtau.Core/Api/README.md)

## Main features

Navigate the interface naturally and fluently using the mouse and scroll wheel. Keyboard shortcuts are also available.

![Editor](Misc/GIFs/editor.gif)

Easily create songs and covers using the feature-rich MIDI editor.

![Editor](Misc/GIFs/editor2.gif)

Create expressive vibratos with the easy-to-use vibrato editor.

![Vibrato](Misc/GIFs/vibrato.gif)

Pre-rendering and built-in resamplers let you quickly preview your work.

![Playback](Misc/GIFs/playback.gif)

See the [Getting-Started Wiki page](https://github.com/stakira/OpenUtau/wiki/Getting-Started) for more!

## All features
- Modern user experience.
- Easy navigation using the mouse and keyboard.
- Feature-rich MIDI editor.
  - Support for importing VSQX (Vocaloid 4) tracks.
- Selective backward compatibility with UTAU.
  - OpenUtau aims to solve problems with fewer steps. It is not designed to replicate UTAU features exactly.
- Extensible real-time phonetic editing.
  - Includes phonemizers for different phonetic systems (VCV, CVVC, Arpasing, etc.) in many different languages (English, Japanese, Chinese, Korean, Russian and more).
- Expressions replace the standard UTAU "flags" for tuning.
  - The built-in WORLDLINE-R resampler supports curve tuning, similar to many vocal synth editors.
- Internationalisation, including UI translation and file system encoding support.
  - Unlike UTAU, there is no need to change your system locale to use OpenUtau.
- Smooth preview/rendering experience.
  - Pre-rendering allows OpenUtau to render vocals before playback, saving time during editing and tuning.
- Supports ENUNU AI singers. See the [ENUNU wiki page](https://github.com/stakira/OpenUtau/wiki/ENUNU-NNSVS-Support) for more info.
- Easy-to-use plugin system.
- Versatile resampling engine interface.
  - Compatible with most UTAU resamplers.
- Runs on Windows (32/64 bit), macOS, and Linux.

### What it doesn't do
- While OpenUtau can do very minimal mixing, it will not replace your digital audio workstation of choice.
- OpenUtau does not aim for Vocaloid compatibility, except for some limited features.
