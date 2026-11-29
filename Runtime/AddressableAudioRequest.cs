using System;
using TwoAMGames.SoundSystem.Playback;

namespace TwoAMGames.SoundSystem.Addressables
{
    /// <summary>Tracks one asynchronous addressable load and its resulting playback lease.</summary>
    public sealed class AddressableAudioRequest
    {
        private Action _cancelPending;
        private AddressableAudioState _state = AddressableAudioState.Pending;

        internal AddressableAudioRequest() { }

        /// <summary>Current request lifecycle state.</summary>
        public AddressableAudioState State => _state;

        /// <summary>Playback handle after successful load and admission; invalid beforehand or after release.</summary>
        public AudioPlaybackHandle Playback { get; private set; }

        /// <summary>Cancels pending loading or stops playback immediately. No later variant will play.</summary>
        public void Cancel()
        {
            if (_state == AddressableAudioState.Pending)
            {
                _state = AddressableAudioState.Cancelled;
                _cancelPending?.Invoke();
                _cancelPending = null;
            }
            else if (_state == AddressableAudioState.Playing)
            {
                _state = AddressableAudioState.Cancelled;
                Playback.Stop(false);
            }
        }

        internal void SetCancelAction(Action action) => _cancelPending = action;

        internal void SetPlaying(AudioPlaybackHandle handle)
        {
            if (_state != AddressableAudioState.Pending) return;
            Playback = handle;
            _state = AddressableAudioState.Playing;
            _cancelPending = null;
        }

        internal void SetTerminal(AddressableAudioState state)
        {
            if (_state == AddressableAudioState.Cancelled) return;
            _state = state;
            _cancelPending = null;
        }
    }
}
