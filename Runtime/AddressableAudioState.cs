namespace TwoAMGames.SoundSystem.Addressables
{
    /// <summary>Lifecycle state of an asynchronous addressable playback request.</summary>
    public enum AddressableAudioState
    {
        Pending,
        Playing,
        Cancelled,
        Completed,
        Failed
    }
}
