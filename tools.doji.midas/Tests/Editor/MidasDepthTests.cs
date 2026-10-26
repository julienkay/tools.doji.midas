using NUnit.Framework;
using Unity.InferenceEngine;
using UnityEngine;

namespace Doji.AI.Depth.Editor.Tests
{
    /// <summary>
    /// Covers depth estimation with a small generated model, so no MiDaS model has to be downloaded.
    /// </summary>
    public sealed class MidasDepthTests
    {
        private const int Size = 8;

        /// <summary>
        /// Verifies GetMinMax returns the range of the raw prediction whether or not NormalizeDepth is on. With
        /// normalization on, it used to feed the normalized output back into the normalization worker and fail.
        /// </summary>
        [TestCase(BackendType.CPU)]
        [TestCase(BackendType.GPUCompute)]
        public void GetMinMax_ReturnsTheRawRangeWithAndWithoutNormalization(BackendType backend)
        {
            var texture = CreateTwoToneTexture();
            try
            {
                using var midas = new Midas(CreateChannelMeanModel(), backend);

                midas.NormalizeDepth = false;
                midas.EstimateDepth(texture);
                var raw = midas.GetMinMax();

                midas.NormalizeDepth = true;
                midas.EstimateDepth(texture);
                var normalized = midas.GetMinMax();
                var again = midas.GetMinMax();

                Assert.That(raw.max - raw.min, Is.GreaterThan(0.1f), "The two tones give different depths.");
                Assert.That(raw.min, Is.GreaterThan(0.05f), "The raw range is not the normalized 0 to 1 range.");
                Assert.That(normalized.min, Is.EqualTo(raw.min).Within(1e-4f));
                Assert.That(normalized.max, Is.EqualTo(raw.max).Within(1e-4f));
                Assert.That(again, Is.EqualTo(normalized), "Calling GetMinMax twice gives the same range.");
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        /// <summary>
        /// A stand-in for a MiDaS model: input (1, 3, h, w), output (1, h, w), the mean of the color channels.
        /// </summary>
        private static Model CreateChannelMeanModel()
        {
            var graph = new FunctionalGraph();
            var input = graph.AddInput<float>(new DynamicTensorShape(1, 3, Size, Size));
            return graph.Compile(Functional.ReduceMean(input, new[] { 1 }, false));
        }

        private static Texture2D CreateTwoToneTexture()
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            var pixels = new Color32[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = i < pixels.Length / 2 ? (byte)64 : (byte)192;
                pixels[i] = new Color32(value, value, value, 255);
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
