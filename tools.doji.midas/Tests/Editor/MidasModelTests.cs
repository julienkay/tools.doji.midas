using System;
using System.IO;
using System.Linq;
using Doji.AI.ModelHub;
using NUnit.Framework;
using UnityEngine;

namespace Doji.AI.Depth.Editor.Tests
{
    /// <summary>
    /// Covers how MiDaS names its models in AI Model Hub and how the string overloads choose between a file and a
    /// manifest file.
    /// </summary>
    public sealed class MidasModelTests
    {
        [Serializable]
        private sealed class Manifest
        {
            public ManifestModel[] models;
        }

        [Serializable]
        private sealed class ManifestModel
        {
            public string id;
            public ManifestFile[] files;
        }

        [Serializable]
        private sealed class ManifestFile
        {
            public string path;
            public bool optional;
            public string label;
        }

        /// <summary>
        /// Verifies the default model is the only required file of the manifest, and every model file has a label
        /// for the Inspector picker.
        /// </summary>
        [Test]
        public void Manifest_RequiresOnlyTheDefaultModelAndLabelsEveryFile()
        {
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText($"Packages/{Midas.PackageId}/{Hub.ManifestFileName}"));
            var model = manifest.models.Single(m => m.id == Midas.RepoId);

            Assert.That(Midas.DefaultModel.PackageId, Is.EqualTo(Midas.PackageId));
            Assert.That(Midas.DefaultModel.RepoId, Is.EqualTo(Midas.RepoId));
            Assert.That(model.files.Where(file => !file.optional).Select(file => file.path), Is.EqualTo(new[] { Midas.DefaultModel.RepoPath }));
            Assert.That(model.files.Where(file => string.IsNullOrWhiteSpace(file.label)).Select(file => file.path), Is.Empty);
        }

        /// <summary>
        /// Verifies a missing absolute path fails with that path, instead of being looked up in the manifest.
        /// </summary>
        [Test]
        public void FromPretrained_TreatsAnAbsolutePathAsAFile()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "depth.onnx");

            var exception = Assert.Throws<FileNotFoundException>(() => Midas.FromPretrained(path));

            Assert.That(exception.Message, Does.Contain(path));
        }

        /// <summary>
        /// Verifies a path the manifest does not declare fails with the model name and how to include it.
        /// </summary>
        [Test]
        public void FromPretrained_ExplainsAFileTheManifestDoesNotDeclare()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => Midas.FromPretrained("onnx/not_a_midas_model.onnx"));

            Assert.That(exception.Message, Does.Contain($"{Midas.RepoId}:onnx/not_a_midas_model.onnx"));
            Assert.That(exception.Message, Does.Contain("Window > AI Model Hub"));
        }
    }
}
