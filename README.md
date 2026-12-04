# Sound System Addressables

<p align="center"><img src="Documentation~/images/SoundSystemAddressablesOverview.webp" alt="2AM Games Sound System Addressables overview" width="800"></p>

Published by **2AM Games**.

On-demand audio playback for Unity Addressables, integrated with the 2AM Games Sound System.

## Features

- Load an `AudioClip` on demand from an `AssetReferenceT<AudioClip>` or an **Addressable Audio Cue**.
- Let a cue select one valid clip reference; only that clip is loaded.
- Track request states (`Pending`, `Playing`, `Cancelled`, `Completed`, `Failed`) and cancel a pending request. If loading is already underway, its result is released without playback when it completes.
- Keep each acquired Addressables asset alive for its playback, then release it when playback ends or stops, loading or admission fails, a cancelled load completes, or the manager is disposed. Do not release a load owned by `AddressableAudioPlayer` yourself.
- Replace music with `PlayMusic`. The current track continues while the replacement loads and remains if a second playback source is unavailable.

## Install

Version `1.0.0` has not been published yet, so it is not available as a released package.

For local development, add both packages to the consuming project's `Packages/manifest.json` as `file:` dependencies:

```json
{
  "dependencies": {
    "com.twoamgames.soundsystem": "file:<relative-path-to-sound-system-package-root>",
    "com.twoamgames.soundsystem.addressables": "file:<relative-path-to-addressables-package-root>"
  }
}
```

Replace each placeholder with the path from the manifest's containing `Packages/` directory to that package repository's root `package.json`. Adjust the paths independently to match the checkout layout; the repositories do not need a particular parent folder or fixed arrangement. Both entries are needed because Addressables depends on the core package by name. Projects that use only direct `AudioClip` playback need only the core Sound System package.

## Get started

Enable Unity Addressables, configure its groups and content build for your project, and mark the audio assets you want to load as addressable. The package does not create or modify project Addressables settings.

Call `AddressableAudioPlayer.Play(reference, bus, options, delaySeconds)` with an `AssetReferenceT<AudioClip>`, or pass an `AddressableAudioCue` to select one of its valid clip references. A returned `AddressableAudioRequest` exposes the request state and supports cancellation.

For music replacement, call `AddressableAudioPlayer.PlayMusic(reference, bus, crossfadeSeconds, options)`. It loads the new clip before asking the core Sound System to admit the replacement. If there is no second pool source, the request fails, releases the new asset, and leaves the current track playing.

## Sample

## Documentation

- [User manual](Documentation~/index.md): setup, async playback, cancellation, cue assets, and resource ownership.
- [Changelog](CHANGELOG.md)

## Compatibility and license

Requires Unity 2023.1 or later, Unity Addressables 1.21.19 or later, and Sound System 1.0.0.

MIT licensed. See [LICENSE.md](LICENSE.md).

## Repository governance

The package repository protects `main` with owner-reviewed pull requests. Changes require one approval, code-owner review and resolved review conversations; new pushes dismiss stale approvals, and squash is the allowed merge method. Creation, updates, deletion and force pushes on repository branches are restricted by a separate ruleset; the configured owner has bypass access. See `.github/CODEOWNERS` and the repository rulesets for the authoritative configuration. External contributors should work in forks.
