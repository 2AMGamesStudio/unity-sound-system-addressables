using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TwoAMGames.SoundSystem.Addressables;
using TwoAMGames.SoundSystem.Configuration;
using TwoAMGames.SoundSystem.Playback;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.TestTools;

namespace TwoAMGames.SoundSystem.Addressables.Tests
{
    public sealed class AddressableAudioRequestTests : AddressableAudioTestFixture
    {
        [UnityTest]
        public IEnumerator SuccessfulPlayback_HoldsAndReleasesAddressableLeaseOnce()
        {
            AssetReferenceT<AudioClip> reference = AddAddressable("success");
            var options = new AudioPlaybackOptions(
                new AudioValueRange(1.75f, 1.75f),
                new AudioValueRange(0.35f, 0.35f),
                loop: true);

            AddressableAudioRequest request = AddressableAudioPlayer.Play(reference, Bus, options);
            yield return null;

            Assert.AreEqual(AddressableAudioState.Playing, request.State);
            Assert.IsTrue(request.Playback.IsValid);
            Assert.AreEqual(1.75f, request.PlaybackSource().pitch);
            Assert.AreEqual(0.35f, request.PlaybackSource().volume);
            Assert.AreEqual(1, Provider.LoadCount);
            Assert.AreEqual(0, Provider.ReleaseCount, "The loaded asset must stay leased while playback is active.");

            request.Cancel();
            yield return null;

            Assert.AreEqual(AddressableAudioState.Cancelled, request.State);
            Assert.IsFalse(request.Playback.IsValid);
            Assert.AreEqual(1, Provider.ReleaseCount);
        }

        [UnityTest]
        public IEnumerator PlaybackRelease_MarksRequestCompletedAndReleasesLease()
        {
            AssetReferenceT<AudioClip> reference = AddAddressable("natural-completion");
            AddressableAudioRequest request = AddressableAudioPlayer.Play(reference, Bus);
            yield return null;
            Assert.AreEqual(AddressableAudioState.Playing, request.State);
            Assert.IsTrue(request.Playback.Stop(false));
            yield return null;

            Assert.AreEqual(AddressableAudioState.Completed, request.State);
            Assert.IsFalse(request.Playback.IsValid);
            Assert.AreEqual(1, Provider.ReleaseCount);
        }

        [UnityTest]
        public IEnumerator CancelledPendingLoad_ReleasesWhenLateCompletionArrivesWithoutStartingPlayback()
        {
            Provider.CompleteAutomatically = false;
            AssetReferenceT<AudioClip> reference = AddAddressable("late-cancel");
            AddressableAudioRequest request = AddressableAudioPlayer.Play(reference, Bus, new AudioPlaybackOptions(loop: true));
            yield return null;
            Assert.AreEqual(1, Provider.LoadCount);

            request.Cancel();
            Assert.AreEqual(AddressableAudioState.Cancelled, request.State);
            Provider.CompletePending();
            yield return null;

            Assert.AreEqual(AddressableAudioState.Cancelled, request.State);
            Assert.IsFalse(request.Playback.IsValid);
            Assert.AreEqual(1, Provider.ReleaseCount);
        }

        [UnityTest]
        public IEnumerator FailedLoad_ReleasesAcquiredOperationAndReportsFailure()
        {
            Provider.Succeed = false;
            AssetReferenceT<AudioClip> reference = AddAddressable("failed-load");
            AddressableAudioRequest request = AddressableAudioPlayer.Play(reference, Bus);
            yield return null;

            Assert.AreEqual(AddressableAudioState.Failed, request.State);
            Assert.IsFalse(request.Playback.IsValid);
            Assert.AreEqual(1, Provider.ReleaseCount);
        }

        [UnityTest]
        public IEnumerator InvalidVariation_IsRejectedBeforeAddressableLoad()
        {
            AssetReferenceT<AudioClip> reference = AddAddressable("invalid-options");
            LogAssert.Expect(LogType.Warning, new Regex("Addressable audio request was rejected"));

            AddressableAudioRequest request = AddressableAudioPlayer.Play(
                reference,
                Bus,
                new AudioPlaybackOptions(new AudioValueRange(3.5f, 4f), null));
            yield return null;

            Assert.AreEqual(AddressableAudioState.Failed, request.State);
            Assert.AreEqual(0, Provider.LoadCount);
            Assert.AreEqual(0, Provider.ReleaseCount);
        }

        [UnityTest]
        public IEnumerator AddressableCue_LoadsOnlyOneSelectedVariantAndAppliesSharedOptions()
        {
            AssetReferenceT<AudioClip> first = AddAddressable("cue-a");
            AssetReferenceT<AudioClip> second = AddAddressable("cue-b");
            AddressableAudioCue cue = Track(ScriptableObject.CreateInstance<AddressableAudioCue>());
            SetField(cue, "_clips", new[] { first, second });
            var options = new AudioPlaybackOptions(
                new AudioValueRange(2.25f, 2.25f),
                new AudioValueRange(0.4f, 0.4f),
                loop: true);

            AddressableAudioRequest request = AddressableAudioPlayer.Play(cue, Bus, options);
            yield return null;

            Assert.AreEqual(AddressableAudioState.Playing, request.State);
            Assert.AreEqual(1, Provider.LoadCount, "The cue must load its selected variant only.");
            Assert.Contains(Provider.RequestedIds[0], new[] { "cue-a", "cue-b" });
            Assert.AreEqual(2.25f, request.PlaybackSource().pitch);
            Assert.AreEqual(0.4f, request.PlaybackSource().volume);
            request.Cancel();
            yield return null;
            Assert.AreEqual(1, Provider.ReleaseCount);
        }

        [UnityTest]
        public IEnumerator PoolRejection_ReleasesLoadWithoutDisplacingExistingPlayback()
        {
            var active = new AudioPlaybackHandle[4];
            for (int i = 0; i < active.Length; i++)
                Assert.IsTrue(Manager.TryPlay(Clip, Bus, out active[i], new AudioPlaybackOptions(loop: true)));
            AssetReferenceT<AudioClip> reference = AddAddressable("pool-rejection");
            AddressableAudioRequest request = AddressableAudioPlayer.Play(reference, Bus);
            yield return null;

            Assert.AreEqual(AddressableAudioState.Failed, request.State);
            Assert.AreEqual(1, Provider.ReleaseCount);
            for (int i = 0; i < active.Length; i++)
            {
                Assert.IsTrue(active[i].IsValid, "Rejected loading must not replace existing playback.");
                active[i].Stop(false);
            }
        }
    }

    internal static class AddressableAudioRequestTestExtensions
    {
        public static AudioSource PlaybackSource(this AddressableAudioRequest request)
        {
            return request.PlaybackTestSource();
        }

        private static AudioSource PlaybackTestSource(this AddressableAudioRequest request)
        {
            System.Reflection.FieldInfo ownerField = typeof(AudioPlaybackHandle).GetField("_manager", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            System.Reflection.FieldInfo slotField = typeof(AudioPlaybackHandle).GetField("_slotIndex", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            object owner = ownerField.GetValue(request.Playback);
            int slotIndex = (int)slotField.GetValue(request.Playback);
            System.Reflection.FieldInfo poolField = owner.GetType().GetField("_sourcePool", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            object pool = poolField.GetValue(owner);
            System.Reflection.FieldInfo playbacksField = pool.GetType().GetField("_playbacks", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var playbacks = (System.Collections.IList)playbacksField.GetValue(pool);
            object playback = playbacks[slotIndex];
            System.Reflection.PropertyInfo sourceProperty = playback.GetType().GetProperty("Source", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            return (AudioSource)sourceProperty.GetValue(playback);
        }
    }
}
