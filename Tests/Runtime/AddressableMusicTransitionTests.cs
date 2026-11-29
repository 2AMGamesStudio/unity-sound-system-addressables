using System.Collections;
using System.Reflection;
using NUnit.Framework;
using TwoAMGames.SoundSystem.Addressables;
using TwoAMGames.SoundSystem.Playback;
using UnityEngine.AddressableAssets;
using UnityEngine.TestTools;

namespace TwoAMGames.SoundSystem.Addressables.Tests
{
    public sealed class AddressableMusicTransitionTests : AddressableAudioTestFixture
    {
        [UnityTest]
        public IEnumerator ReplacementLoad_KeepsCurrentTrackUntilReadyAndReleasesLeaseOnManagerTeardown()
        {
            Provider.CompleteAutomatically = false;
            AssetReferenceT<UnityEngine.AudioClip> reference = AddAddressable("music-replacement");
            var options = new AudioPlaybackOptions(loop: true);
            Assert.IsTrue(Manager.TryPlayMusic(Clip, Bus, 0f, out AudioPlaybackHandle current, options));

            AddressableAudioRequest request = AddressableAudioPlayer.PlayMusic(reference, Bus, 20f, options);
            yield return null;

            Assert.AreEqual(AddressableAudioState.Pending, request.State);
            Assert.IsTrue(current.IsValid, "Current music must remain untouched while the new asset loads.");
            Assert.AreEqual(0, Provider.ReleaseCount);
            Provider.CompletePending();
            yield return null;

            Assert.AreEqual(AddressableAudioState.Playing, request.State);
            Assert.IsTrue(current.IsValid, "The outgoing music track remains active during the crossfade.");
            Assert.IsTrue(request.Playback.IsValid);
            Assert.AreEqual(0, Provider.ReleaseCount, "The incoming track keeps its loaded asset until its playback ends.");

            InvokeApplicationPause(Manager, true);
            InvokeApplicationPause(Manager, false);
            Assert.IsTrue(current.IsValid);
            Assert.IsTrue(request.Playback.IsValid);

            UnityEngine.Object.Destroy(Manager.gameObject);
            yield return null;
            Assert.AreEqual(1, Provider.ReleaseCount, "Manager teardown must release the addressable lease exactly once.");
            Assert.AreEqual(AddressableAudioState.Completed, request.State);
            Assert.IsFalse(current.IsValid, "Manager teardown must leave no outgoing music handle alive.");
            Assert.IsFalse(request.Playback.IsValid, "Manager teardown must leave no incoming music handle alive.");
        }

        [UnityTest]
        public IEnumerator ReplacementLoad_WhenSecondSlotIsUnavailablePreservesCurrentMusicAndReleasesAsset()
        {
            Assert.IsTrue(Manager.TryPlayMusic(Clip, Bus, 0f, out AudioPlaybackHandle current, new AudioPlaybackOptions(loop: true)));
            var otherLoopingSounds = new AudioPlaybackHandle[3];
            for (int i = 0; i < otherLoopingSounds.Length; i++)
                Assert.IsTrue(Manager.TryPlay(Clip, Bus, out otherLoopingSounds[i], new AudioPlaybackOptions(loop: true)));

            AssetReferenceT<UnityEngine.AudioClip> reference = AddAddressable("music-capacity");
            AddressableAudioRequest request = AddressableAudioPlayer.PlayMusic(reference, Bus, 2f, new AudioPlaybackOptions(loop: true));
            yield return null;

            Assert.AreEqual(AddressableAudioState.Failed, request.State);
            Assert.IsTrue(current.IsValid, "A failed second-slot admission must preserve the current owned track.");
            Assert.AreEqual(1, Provider.ReleaseCount);
            for (int i = 0; i < otherLoopingSounds.Length; i++)
            {
                Assert.IsTrue(otherLoopingSounds[i].IsValid);
                otherLoopingSounds[i].Stop(false);
            }
            current.Stop(false);
        }

        private static void InvokeApplicationPause(UnityEngine.MonoBehaviour manager, bool paused)
        {
            MethodInfo method = manager.GetType().GetMethod("OnApplicationPause", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "AudioManager must own an application suspension callback.");
            method.Invoke(manager, new object[] { paused });
        }
    }
}
