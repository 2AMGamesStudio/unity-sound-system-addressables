using UnityEngine;
using UnityEngine.AddressableAssets;

namespace TwoAMGames.SoundSystem.Addressables
{
    /// <summary>A group of addressable audio references; only the selected non-null variant is loaded.</summary>
    [CreateAssetMenu(menuName = "2AM Games/Sound System/Addressable Audio Cue", fileName = "AddressableAudioCue")]
    public sealed class AddressableAudioCue : ScriptableObject
    {
        [SerializeField] private AssetReferenceT<AudioClip>[] _clips = System.Array.Empty<AssetReferenceT<AudioClip>>();

        internal AssetReferenceT<AudioClip> SelectReference()
        {
            int count = 0;
            if (_clips != null) for (int i = 0; i < _clips.Length; i++) if (_clips[i] != null && _clips[i].RuntimeKeyIsValid()) count++;
            if (count == 0) return null;
            int selected = TwoAMGames.SoundSystem.Configuration.AudioRandom.Next(count);
            for (int i = 0; i < _clips.Length; i++)
            {
                AssetReferenceT<AudioClip> reference = _clips[i];
                if (reference == null || !reference.RuntimeKeyIsValid()) continue;
                if (selected-- == 0) return reference;
            }
            return null;
        }
    }
}
