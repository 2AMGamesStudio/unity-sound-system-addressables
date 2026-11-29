using System;
using TwoAMGames.SoundSystem.Configuration;
using TwoAMGames.SoundSystem.Playback;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace TwoAMGames.SoundSystem.Addressables
{
    internal interface IAddressableAudioLoader
    {
        AsyncOperationHandle<AudioClip> Load(object runtimeKey);
        void Release(AsyncOperationHandle<AudioClip> operation);
    }

    internal sealed class UnityAddressableAudioLoader : IAddressableAudioLoader
    {
        public AsyncOperationHandle<AudioClip> Load(object runtimeKey) => UnityEngine.AddressableAssets.Addressables.LoadAssetAsync<AudioClip>(runtimeKey);
        public void Release(AsyncOperationHandle<AudioClip> operation) => UnityEngine.AddressableAssets.Addressables.Release(operation);
    }

    /// <summary>Loads one addressable clip and transfers its handle lifetime to the accepted playback.</summary>
    public static class AddressableAudioPlayer
    {
        private static IAddressableAudioLoader _loader = new UnityAddressableAudioLoader();

        internal static IAddressableAudioLoader Loader
        {
            get => _loader;
            set => _loader = value ?? new UnityAddressableAudioLoader();
        }

        /// <summary>Loads and plays one referenced clip. The caller must release it only through request cancellation/playback lifetime.</summary>
        public static AddressableAudioRequest Play(
            AssetReferenceT<AudioClip> reference,
            AudioBusDefinition bus,
            AudioPlaybackOptions options = default,
            float delaySeconds = 0f)
        {
            AddressableAudioRequest request = new();
            AudioManager manager = AudioManager.Instance;
            if (reference == null || !reference.RuntimeKeyIsValid() || manager == null ||
                !manager.TryResolveAddressableOptions(bus, options, out AudioBusDefinition configuredBus, out AudioPlaybackOptions resolvedOptions) ||
                !AudioNumericUtility.IsFinite(delaySeconds))
            {
                request.SetTerminal(AddressableAudioState.Failed);
                Debug.LogWarning("Addressable audio request was rejected. Assign a valid addressable AudioClip, initialized AudioManager, configured bus, and finite delay.");
                return request;
            }

            AsyncOperationHandle<AudioClip> load;
            try { load = Loader.Load(reference.RuntimeKey); }
            catch (Exception exception)
            {
                request.SetTerminal(AddressableAudioState.Failed);
                Debug.LogWarning("Could not start the addressable AudioClip load: " + exception.Message);
                return request;
            }
            bool released = false;
            request.SetCancelAction(() => { });
            load.Completed += operation =>
            {
                if (request.State == AddressableAudioState.Cancelled || operation.Status != AsyncOperationStatus.Succeeded || operation.Result == null)
                {
                    ReleaseOnce();
                    if (request.State != AddressableAudioState.Cancelled) request.SetTerminal(AddressableAudioState.Failed);
                    return;
                }

                if (manager == null || !manager.TryPlay(operation.Result, configuredBus, out AudioPlaybackHandle playback, resolvedOptions, delaySeconds))
                {
                    ReleaseOnce();
                    request.SetTerminal(AddressableAudioState.Failed);
                    return;
                }

                if (!manager.AttachPlaybackReleasedCallback(playback, () =>
                {
                    ReleaseOnce();
                    request.SetTerminal(AddressableAudioState.Completed);
                }))
                {
                    playback.Stop(false);
                    ReleaseOnce();
                    request.SetTerminal(AddressableAudioState.Failed);
                    return;
                }

                request.SetPlaying(playback);
                if (request.State == AddressableAudioState.Cancelled) playback.Stop(false);
            };
            request.SetCancelAction(() => { /* The operation is allowed to finish; its lease is then released without playback. */ });
            return request;

            void ReleaseOnce()
            {
                if (released) return;
                released = true;
                if (load.IsValid()) Loader.Release(load);
            }
        }

        /// <summary>Loads a replacement track first, then requests a bounded music crossfade.</summary>
        public static AddressableAudioRequest PlayMusic(
            AssetReferenceT<AudioClip> reference,
            AudioBusDefinition bus,
            float crossfadeSeconds,
            AudioPlaybackOptions options = default)
        {
            AddressableAudioRequest request = new();
            AudioManager manager = AudioManager.Instance;
            if (reference == null || !reference.RuntimeKeyIsValid() || manager == null ||
                !AudioNumericUtility.IsFinite(crossfadeSeconds) || crossfadeSeconds < 0f ||
                !manager.TryResolveAddressableOptions(bus, options, out AudioBusDefinition configuredBus, out AudioPlaybackOptions resolvedOptions))
            {
                request.SetTerminal(AddressableAudioState.Failed);
                Debug.LogWarning("Addressable music request was rejected. Provide a valid clip reference, initialized manager, configured bus and finite non-negative crossfade duration.");
                return request;
            }

            AsyncOperationHandle<AudioClip> load;
            try { load = Loader.Load(reference.RuntimeKey); }
            catch (Exception exception)
            {
                request.SetTerminal(AddressableAudioState.Failed);
                Debug.LogWarning("Could not start the addressable music load: " + exception.Message);
                return request;
            }
            bool released = false;
            request.SetCancelAction(() => { });
            load.Completed += operation =>
            {
                if (request.State == AddressableAudioState.Cancelled || operation.Status != AsyncOperationStatus.Succeeded || operation.Result == null)
                {
                    ReleaseOnce();
                    if (request.State != AddressableAudioState.Cancelled) request.SetTerminal(AddressableAudioState.Failed);
                    return;
                }

                if (manager == null || !manager.TryPlayMusic(operation.Result, configuredBus, crossfadeSeconds, out AudioPlaybackHandle playback, resolvedOptions))
                {
                    ReleaseOnce();
                    request.SetTerminal(AddressableAudioState.Failed);
                    return;
                }

                if (!manager.AttachPlaybackReleasedCallback(playback, () =>
                {
                    ReleaseOnce();
                    request.SetTerminal(AddressableAudioState.Completed);
                }))
                {
                    playback.Stop(false);
                    ReleaseOnce();
                    request.SetTerminal(AddressableAudioState.Failed);
                    return;
                }
                request.SetPlaying(playback);
            };
            request.SetCancelAction(() => { /* Release the load when its completion callback observes cancellation. */ });
            return request;

            void ReleaseOnce()
            {
                if (released) return;
                released = true;
                if (load.IsValid()) Loader.Release(load);
            }
        }

        /// <summary>Selects one valid addressable cue reference before loading it.</summary>
        public static AddressableAudioRequest Play(
            AddressableAudioCue cue,
            AudioBusDefinition bus,
            AudioPlaybackOptions options = default,
            float delaySeconds = 0f)
        {
            if (cue == null)
            {
                AddressableAudioRequest failed = new();
                failed.SetTerminal(AddressableAudioState.Failed);
                Debug.LogWarning("AddressableAudioCue is null. Assign a cue containing at least one valid addressable AudioClip.");
                return failed;
            }

            AssetReferenceT<AudioClip> reference = cue.SelectReference();
            if (reference != null) return Play(reference, bus, options, delaySeconds);
            AddressableAudioRequest empty = new();
            empty.SetTerminal(AddressableAudioState.Failed);
            Debug.LogWarning($"AddressableAudioCue '{cue.name}' has no valid addressable AudioClip references.", cue);
            return empty;
        }
    }
}
