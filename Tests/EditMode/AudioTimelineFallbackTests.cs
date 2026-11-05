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
            WriteWave(path, 1, false);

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

        private static void WriteWave(string path, int channels, bool secondHalfOnly, bool silent = false)
        {
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                const int frames = 4410;
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + frames * channels * 2);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)channels);
                writer.Write(44100);
                writer.Write(88200 * channels);
                writer.Write((short)(2 * channels));
                writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(frames * channels * 2);
                for (var i = 0; i < frames; i++)
                {
                    for (var channel = 0; channel < channels; channel++)
                    {
                        var audible = !silent && (!secondHalfOnly || (i >= frames / 2 && channel == channels - 1));
                        writer.Write(audible ? (short)(16000 * Math.Sin(i * .1)) : (short)0);
                    }
                }
            }
        }

        private static float[] ReadImporter(AudioClip clip, int columns = 32)
        {
            var type = typeof(AudioKeyGenerator).Assembly.GetType("Dreamy.Audio.Editor.AudioTimelineControl", true);
            return (float[])type.GetMethod("GetImporterSamples", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { clip, columns });
        }

        [TestCase(AudioClipLoadType.CompressedInMemory, 1)]
        [TestCase(AudioClipLoadType.CompressedInMemory, 2)]
        [TestCase(AudioClipLoadType.Streaming, 1)]
        [TestCase(AudioClipLoadType.Streaming, 2)]
        [TestCase(AudioClipLoadType.DecompressOnLoad, 1)]
        [TestCase(AudioClipLoadType.DecompressOnLoad, 2)]
        public void ImporterWaveform_WorksWithoutLoadingOrChangingClip(AudioClipLoadType loadType, int channels)
        {
            var path = folder + "/envelope.wav";
            WriteWave(path, channels, true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            settings.loadType = loadType;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.preloadAudioData = false;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.That(clip.channels, Is.EqualTo(channels));
            var state = clip.loadState;
            Assert.That(state, Is.EqualTo(AudioDataLoadState.Unloaded));
            var hash = AssetDatabase.GetAssetDependencyHash(path);

            foreach (var columns in new[] { 1, 32, 1024 })
            {
                var samples = ReadImporter(clip, columns);
                Assert.That(samples, Has.Length.EqualTo(columns));
                Assert.That(Array.Exists(samples, value => value > .1f), Is.True);
                if (columns == 32)
                {
                    Assert.That(samples[0], Is.LessThan(.01f), "Beginning of clip is silent.");
                    Assert.That(samples[31], Is.GreaterThan(.1f), "Last channel is audible in the second half.");
                }
            }
            Assert.That(clip.loadState, Is.EqualTo(state));
            Assert.That(clip.loadType, Is.EqualTo(loadType));
            Assert.That(AssetDatabase.GetAssetDependencyHash(path), Is.EqualTo(hash));
            Assert.That(importer.defaultSampleSettings.preloadAudioData, Is.False);
            var cached = ReadImporter(clip);
            Assert.That(ReadImporter(clip), Is.SameAs(cached));

            // Reimport the same path as silence to prove cache invalidation after source changes.
            WriteWave(path, channels, true, true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.That(ReadImporter(clip), Has.All.LessThan(.01f));
            Assert.That(clip.loadType, Is.EqualTo(loadType));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ImporterWaveform_ProceduralClipHasSafeFallback()
        {
            var clip = AudioClip.Create("procedural", 512, 1, 44100, false);
            try
            {
                Assert.That(ReadImporter(clip), Is.Null);
                Assert.That(ReadFallback(clip), Has.Length.EqualTo(32));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }
    }
}
