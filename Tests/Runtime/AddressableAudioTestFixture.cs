using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TwoAMGames.SoundSystem;
using TwoAMGames.SoundSystem.Configuration;
using TwoAMGames.SoundSystem.Playback;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Audio;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.TestTools;

namespace TwoAMGames.SoundSystem.Addressables.Tests
{
    public sealed class AddressableAudioTestResources : IPrebuildSetup, IPostBuildCleanup
    {
        private const string GeneratedDirectory = "Assets/SoundSystemAddressablesTestResources";
        private const string ResourcesDirectory = GeneratedDirectory + "/Resources";
        private const string MixerPath = ResourcesDirectory + "/AddressableAudioTestMixer.mixer";

        public void Setup()
        {
#if UNITY_EDITOR
            if (!UnityEditor.AssetDatabase.IsValidFolder(GeneratedDirectory))
                UnityEditor.AssetDatabase.CreateFolder("Assets", "SoundSystemAddressablesTestResources");
            if (!UnityEditor.AssetDatabase.IsValidFolder(ResourcesDirectory))
                UnityEditor.AssetDatabase.CreateFolder(GeneratedDirectory, "Resources");
            if (UnityEditor.AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath) == null &&
                !UnityEditor.AssetDatabase.CopyAsset(
                    "Packages/com.twoamgames.soundsystem/Tests/Runtime/Fixtures/AudioTestMixerA.mixer",
                    MixerPath))
                throw new InvalidOperationException("Could not stage the Addressables test mixer.");
#endif
        }

        public void Cleanup()
        {
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.DeleteAsset(GeneratedDirectory);
#endif
        }
    }

    [PrebuildSetup(typeof(AddressableAudioTestResources))]
    [PostBuildCleanup(typeof(AddressableAudioTestResources))]
    public abstract class AddressableAudioTestFixture
    {
        private readonly List<UnityEngine.Object> _objects = new();
        private IAddressableAudioLoader _originalLoader;
        private TestAddressableAudioLoader _provider;
        private AudioMixer _mixer;
        private AudioManager _manager;

        protected AudioBusDefinition Bus { get; private set; }
        protected AudioClip Clip { get; private set; }
        protected AudioManager Manager => _manager;
        protected TestAddressableAudioLoader Provider => _provider;

        [UnitySetUp]
        public IEnumerator SetUpAddressableFixture()
        {
            AudioListener.pause = false;
            _mixer = Resources.Load<AudioMixer>("AddressableAudioTestMixer");
            Assert.IsNotNull(_mixer, "The Addressables test mixer should be staged in Resources.");

            var listener = Track(new GameObject("AddressableAudioTestListener"));
            listener.AddComponent<AudioListener>();
            Bus = Track(ScriptableObject.CreateInstance<AudioBusDefinition>());
            SetField(Bus, "_id", "AddressableAudioTests");
            SetField(Bus, "_mixerGroup", _mixer.FindMatchingGroups("Master")[0]);
            SetField(Bus, "_exposedVolumeParameter", string.Empty);
            Clip = AudioClip.Create("AddressableAudioTestClip", 4410, 1, 44100, false);
            Track(Clip);

            var configuration = Track(ScriptableObject.CreateInstance<AudioSystemConfiguration>());
            SetField(configuration, "_mixer", _mixer);
            SetField(configuration, "_buses", new List<AudioBusDefinition> { Bus });
            SetField(configuration, "_initialPoolSize", 1);
            SetField(configuration, "_maximumPoolSize", 4);
            SetField(configuration, "_persistVolumePreferences", false);

            var managerObject = Track(new GameObject("AddressableAudioTestManager"));
            managerObject.SetActive(false);
            _manager = managerObject.AddComponent<AudioManager>();
            SetField(_manager, "_configuration", configuration);
            SetField(_manager, "_persistAcrossScenes", false);
            managerObject.SetActive(true);

            _originalLoader = AddressableAudioPlayer.Loader;
            _provider = new TestAddressableAudioLoader(Clip);
            AddressableAudioPlayer.Loader = _provider;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDownAddressableFixture()
        {
            for (int i = _objects.Count - 1; i >= 0; i--)
                if (_objects[i] != null) UnityEngine.Object.Destroy(_objects[i]);
            _objects.Clear();
            AudioListener.pause = false;
            yield return null;
            AddressableAudioPlayer.Loader = _originalLoader;
        }

        protected AssetReferenceT<AudioClip> AddAddressable(string key)
        {
            string guid = Guid.NewGuid().ToString("N");
            _provider.Register(guid, key);
            return new AssetReferenceT<AudioClip>(guid);
        }

        protected T Track<T>(T value) where T : UnityEngine.Object
        {
            _objects.Add(value);
            return value;
        }

        protected static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Could not find field " + fieldName + " on " + target.GetType().Name);
            field.SetValue(target, value);
        }

        protected static T GetField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Could not find field " + fieldName + " on " + target.GetType().Name);
            return (T)field.GetValue(target);
        }

        protected sealed class TestAddressableAudioLoader : IAddressableAudioLoader
        {
            private readonly AudioClip _clip;
            private readonly Dictionary<string, string> _registeredKeys = new();
            private readonly List<TestAudioClipOperation> _operations = new();

            public TestAddressableAudioLoader(AudioClip clip)
            {
                _clip = clip;
            }

            public bool CompleteAutomatically { get; set; } = true;
            public bool Succeed { get; set; } = true;
            public int LoadCount { get; private set; }
            public int ReleaseCount { get; private set; }
            public List<string> RequestedIds { get; } = new();

            public void Register(string guid, string key) => _registeredKeys.Add(guid, key);

            public AsyncOperationHandle<AudioClip> Load(object runtimeKey)
            {
                LoadCount++;
                string key = runtimeKey.ToString();
                RequestedIds.Add(_registeredKeys.TryGetValue(key, out string registered) ? registered : key);
                var operation = new TestAudioClipOperation(_clip, CompleteAutomatically, Succeed);
                _operations.Add(operation);
                return UnityEngine.AddressableAssets.Addressables.ResourceManager.StartOperation(operation, default);
            }

            public void Release(AsyncOperationHandle<AudioClip> operation)
            {
                ReleaseCount++;
                if (operation.IsValid()) operation.Release();
            }

            public void CompletePending()
            {
                TestAudioClipOperation pending = _operations.Find(operation => !operation.IsCompleted);
                Assert.IsNotNull(pending, "Expected an outstanding fake Addressables load.");
                pending.CompleteNow();
            }

            private sealed class TestAudioClipOperation : AsyncOperationBase<AudioClip>
            {
                private readonly AudioClip _clip;
                private readonly bool _completeOnExecute;
                private readonly bool _succeed;
                public bool IsCompleted { get; private set; }

                public TestAudioClipOperation(AudioClip clip, bool completeOnExecute, bool succeed)
                {
                    _clip = clip;
                    _completeOnExecute = completeOnExecute;
                    _succeed = succeed;
                }

                protected override void Execute()
                {
                    if (_completeOnExecute) CompleteNow();
                }

                public void CompleteNow()
                {
                    if (IsCompleted) return;
                    IsCompleted = true;
                    if (_succeed) Complete(_clip, true, (string)null);
                    else Complete(null, false, "Synthetic Addressables load failure.");
                }
            }
        }
    }
}
