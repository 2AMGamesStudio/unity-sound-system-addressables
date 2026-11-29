# Sound System Addressables

<p align="center"><img src="Documentation~/images/SoundSystemAddressablesOverview.webp" alt="2AM Games Sound System Addressables overview" width="800"></p>

Optional integration for projects that already use Unity Addressables. In a project using the package's configured UPM registry, install `com.twoamgames.soundsystem.addressables` by package name and choose a version published by that registry. UPM resolves the matching core Sound System dependency automatically, so the released integration needs only one package entry. This repository does not yet publish a release tag; do not use an invented tag or moving branch as a stable dependency.

After installation, enable Unity Addressables, configure its groups and content build for the project, and mark audio assets as addressable. The integration does not create or modify project Addressables settings automatically. Pass an `AssetReferenceT<AudioClip>` or an Addressable Audio Cue to `AddressableAudioPlayer`; only the selected clip is loaded.

For local development without a registry, add both `com.twoamgames.soundsystem` and `com.twoamgames.soundsystem.addressables` to the consumer project's `Packages/manifest.json` as `file:` dependencies pointing to their repository roots. Each path is relative to `Packages/manifest.json` and should match that consumer's checkout layout. The repositories do not need a particular parent directory name or fixed sibling arrangement. Both entries are needed because the integration resolves its core dependency by package name.

`Play` returns an `AddressableAudioRequest` whose state is `Pending`, `Playing`, `Cancelled`, `Completed` or `Failed`. Call `Cancel()` to prevent a pending request from starting. A load already underway may finish, but its asset is released without playback if the request was cancelled. Invalid options and bus configuration are rejected before loading.

The integration owns each load it acquires. It releases that load after playback is stopped or finishes, when admission fails, after a cancelled load completes, or when the manager is disposed. Do not call `Addressables.Release` on a load owned by this player. If the game preloads an asset for responsive playback, the game remains responsible for its own preload handle and may release it after its other users are done. Use `PlayMusic` for an Addressables music replacement; the current package-owned track continues until the replacement loads and a second music source is available.

Projects that only use direct `AudioClip` playback install the core package by itself and do not need Addressables configuration.

See [Documentation~/index.md](Documentation~/index.md) for async playback, cancellation, cue assets and resource ownership.

## Repository governance

The package repository protects `main` with owner-reviewed pull requests. Changes require one approval, code-owner review and resolved review conversations; new pushes dismiss stale approvals, and squash is the allowed merge method. Creation, updates, deletion and force pushes on repository branches are restricted by a separate ruleset; the configured owner has bypass access. See `.github/CODEOWNERS` and the repository rulesets for the authoritative configuration. External contributors should work in forks.
