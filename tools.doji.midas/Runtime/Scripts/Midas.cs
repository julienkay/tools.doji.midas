using System;
using System.Collections;
using Doji.AI.ModelHub;
using Unity.InferenceEngine;
using UnityEngine;

namespace Doji.AI.Depth {

    public delegate void EstimationFinished(Texture estimatedDepth);

    /// <summary>
    /// A class that allows to run Midas models
    /// to do monocular depth estimation.
    /// </summary>
    /// <remarks>
    /// The default model is MiDaS v2.1 Small, 63 MB, the only model the package always includes. To download it
    /// yourself, fetch <c>https://huggingface.co/julienkay/sentis-MiDaS/resolve/main/onnx/midas_v21_small_256.onnx</c>.
    /// </remarks>
    [PretrainedModel("tools.doji.midas", "julienkay/sentis-MiDaS", "onnx/midas_v21_small_256.onnx")]
    public sealed class Midas : PretrainedModel<Midas> {

        /// <summary>
        /// Whether to normalize the estimated depth.
        /// </summary>
        /// <remarks>
        /// MiDaS predicts depth values as inverse relative depth.
        /// (small values for far away objects, large values for near objects)
        /// If NormalizeDepth is enabled, these values are mapped to the (0, 1) range,
        /// which is mostly useful for visualization.
        /// </remarks>
        public bool NormalizeDepth { get; set; } = true;

        /// <summary>
        /// Whether to automatically resize the texture passed to <see cref="EstimateDepth"/>
        /// to the resolution that the specific neural network expects.
        /// </summary>
        public bool AutoResize { get; set; } = true;

        /// <summary>
        /// A RenderTexture that contains the estimated depth.
        /// </summary>
        public RenderTexture Result { get; set; }

        private Worker _worker;
        private Normalization _normalization;

        /// <summary>
        /// the (possibly resized) input texture;
        /// </summary>
        private RenderTexture _resizedInput;

        /// <summary>
        /// the input tensor;
        /// </summary>
        private Tensor<float> _input;

        /// <summary>
        /// Caches the last predicted output, before normalization
        /// </summary>
        private Tensor<float> _predictedDepth;

        private bool _estimationRunning = false;

        private Midas() { }

        /// <summary>
        /// Creates a MiDaS instance for a model that is already loaded. The input size comes from the model, so any
        /// MiDaS model works, also one you converted yourself.
        /// </summary>
        public Midas(Model model, BackendType backend = BackendType.GPUCompute) : base(model, backend) { }

        /// <summary>
        /// Creates a MiDaS instance for a model asset in your project.
        /// </summary>
        public Midas(ModelAsset modelAsset, BackendType backend = BackendType.GPUCompute) : base(modelAsset, backend) { }

        protected override void Initialize() {
            _worker = new Worker(Model, Backend);

            int width = Model.inputs[0].shape.Get(2);
            int height = Model.inputs[0].shape.Get(3);
            _normalization = new Normalization(Model.inputs[0].shape, Backend);

            InitInputTexture(width, height);
            InitInputTensor(width, height);
            InitOutputTexture(width, height);
        }

        private void InitInputTexture(int width, int height) {
            if (_resizedInput == null || _resizedInput.width != width || _resizedInput.height != height) {
                _resizedInput = new RenderTexture(width, height, 0) {
                    autoGenerateMips = false,
                };
            }
        }

        private void InitInputTensor(int width, int height) {
            _input = new Tensor<float>(new TensorShape(1, 3, height, width));
        }

        private void InitOutputTexture(int width, int height) {
            if (Result != null) {
                if (Result.width != width || Result.height != height) {
                    Result.Release();
                    Result.width = width;
                    Result.height = height;
                    Result.Create();
                }
            } else {
                Result = new RenderTexture(width, height, 0, RenderTextureFormat.RFloat);
            }
            Result.name = $"depth_{Name}";
        }

        /// <summary>
        /// Run depth estimation on the given <paramref name="input"/> texture.
        /// </summary>
        /// <param name="input"></param>
        public void EstimateDepth(Texture input) {
            if (CheckIsRunning()) {
                return;
            }

            if (AutoResize) {
                Resize(ref input);
            }

            TextureConverter.ToTensor(_resizedInput, _input);
            _worker.Schedule(_input);

            _predictedDepth = _worker.PeekOutput() as Tensor<float>;
            int height = _predictedDepth.shape[1];
            int width = _predictedDepth.shape[2];
            _predictedDepth.Reshape(_predictedDepth.shape.Unsqueeze(1));

            // Keep the raw prediction for GetMinMax; the normalized tensor belongs to the normalization worker.
            var depth = NormalizeDepth ? Normalize(_predictedDepth) : _predictedDepth;
            TextureConverter.RenderToTexture(depth, Result);

            Result.name = $"{input.name}_depth_{Name}";
            _estimationRunning = false;
        }

        /// <summary>
        /// Runs depth estimation, but distributes the computation over several frames.
        /// This is done by running only the given number of layers of the neural network at a time.
        /// To call this method use <see cref="MonoBehaviour.StartCoroutine"/>.
        /// </summary>
        public IEnumerator _EstimateDepth(Texture input, EstimationFinished callback = null, int numLayersPerFrame = 20) {
            if (CheckIsRunning()) {
                yield break;
            }

            if (AutoResize) {
                Resize(ref input);
            }

            TextureConverter.ToTensor(_resizedInput, _input);
            var schedule = _worker.ScheduleIterable(_input);
            int i = 0;
            while (schedule.MoveNext()) {
                if (++i % numLayersPerFrame == 0) {
                    yield return null;
                }
            }

            _predictedDepth = _worker.PeekOutput() as Tensor<float>;
            int height = _predictedDepth.shape[1];
            int width = _predictedDepth.shape[2];
            _predictedDepth.Reshape(_predictedDepth.shape.Unsqueeze(1));

            // Keep the raw prediction for GetMinMax; the normalized tensor belongs to the normalization worker.
            var depth = NormalizeDepth ? Normalize(_predictedDepth) : _predictedDepth;
            TextureConverter.RenderToTexture(depth, Result);

            Result.name = $"{input.name}_depth_{Name}";
            _estimationRunning = false;

            callback?.Invoke(Result);
        }

        /// <summary>
        /// Runs depth estimation, but distributes the computation over several frames.
        /// This is done by running only the given number of layers of the neural network per frame.
        /// </summary>
        public void EstimateDepthAsync(Texture input, EstimationFinished callback, int numLayersPerFrame = 20) {
            CoroutineRunner.Start(_EstimateDepth(input, callback, numLayersPerFrame));
        }

        /// <summary>
        /// Returns the minimum and maximum values of the last depth prediction.
        /// </summary>
        /// <remarks>
        /// Keep in mind that the predictions are relative *inverse* depth values,
        /// i.e. min refers to the furthest away point and max to the closest point.
        /// </remarks>
        public (float min, float max) GetMinMax() {
            if (_predictedDepth == null) {
                throw new InvalidOperationException("No depth estimation has been executed yet. " +
                    "Call 'EstimateDepth' before trying to retrieve min/max");
            }
            // TODO: In cases where we already normalize the _predictedDepth anyway, we could
            // get the min/max data without having to run the normalization again.
            return _normalization.GetMinMax(_predictedDepth);
        }

        private void Resize(ref Texture input) {
            Graphics.Blit(input, _resizedInput);
            _resizedInput.name = input.name;
            input = _resizedInput;
        }

        /// <summary>
        /// Normalize on-device using Tensor Ops.
        /// </summary>
        private Tensor<float> Normalize(Tensor<float> depth) {
            return _normalization.Execute(depth);
        }

        private bool CheckIsRunning() {
            if (_estimationRunning) {
                Debug.LogWarning("You are trying to run the model while that last prediction has not yet finished.");
                return true;
            }
            _estimationRunning = true;
            return false;
        }

        protected override void Release() {
            _worker?.Dispose();
            _normalization?.Dispose();
            if (_resizedInput != null) {
                _resizedInput.Release();
#if UNITY_EDITOR
                UnityEngine.Object.DestroyImmediate(_resizedInput);
#else
                UnityEngine.Object.Destroy(_resizedInput);
#endif
            }
            _input?.Dispose();
        }
    }
}
