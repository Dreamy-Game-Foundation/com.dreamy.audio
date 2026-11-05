using System;
using System.IO;
using System.Reflection;
using Dreamy.Audio.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Dreamy.Audio.Tests
{
    public sealed class AudioTimelineFallbackTests
    {
        private string folder;

        private static float[] ReadFallback(AudioClip clip)
        {
            var type = typeof(AudioKeyGenerator).Assembly.GetType("Dreamy.Audio.Editor.AudioTimelineControl", true);
            return (float[])type.GetMethod("GetFallbackSamples", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { clip, 32 });
        }

        [SetUp]
        public void SetUp()
        {
            var name = "DreamyAudioTimelineTests_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", name);
            folder = "Assets/" + name;
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(folder);
        }

        [TestCase(AudioClipLoadType.CompressedInMemory)]
        [TestCase(AudioClipLoadType.Streaming)]
        [TestCase(AudioClipLoadType.DecompressOnLoad)]
        public void ImportedClip_OnlyReadsLoadedDecompressedSamples(AudioClipLoadType loadType)
        {
            var path = folder + "/tone.wav";
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                const int frames = 4410;
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + frames * 2);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(44100);
                writer.Write(88200);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(frames * 2);
                for (var i = 0; i < frames; i++) writer.Write((short)(16000 * Math.Sin(i * .1)));
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            settings.loadType = loadType;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = false;
            importer.SaveAndReimport();
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.That(clip.loadType, Is.EqualTo(loadType));
            Assert.That(clip.LoadAudioData(), Is.True);
            Assert.That(clip.loadState, Is.EqualTo(AudioDataLoadState.Loaded));

            var samples = ReadFallback(clip);
            if (loadType == AudioClipLoadType.DecompressOnLoad)
            {
                Assert.That(samples, Has.Length.EqualTo(32));
                Assert.That(Array.Exists(samples, value => value > .1f), Is.True);
                Assert.That(clip.UnloadAudioData(), Is.True);
                Assert.That(ReadFallback(clip), Is.Null, "Unloaded clips must not reuse cached samples.");
                Assert.That(clip.LoadAudioData(), Is.True);
                Assert.That(ReadFallback(clip), Is.Not.Null);
            }
            else
            {
                Assert.That(samples, Is.Null);
            }

            Assert.That(((AudioImporter)AssetImporter.GetAtPath(path)).defaultSampleSettings.loadType, Is.EqualTo(loadType));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
