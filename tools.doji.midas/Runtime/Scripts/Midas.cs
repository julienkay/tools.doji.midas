using System;
using System.Collections;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Doji.AI.ModelHub;
using Doji.Downloads;
using Unity.InferenceEngine;
using UnityEngine;

namespace Doji.AI.Depth {

    public delegate void EstimationFinished(Texture estimatedDepth);

    /// <summary>
    /// A class that allows to run Midas models
    /// to do monocular depth estimation.
    /// </summary>
    public class Midas : IDisposable {

        /// <summary>
        /// The package id that AI Model Hub knows this package by. Use it with <see cref="HubModelAttribute"/> and
        /// <see cref="Hub.GetModelFiles"/>.
        /// </summary>
        public const string PackageId = "tools.doji.midas";

        /// <summary>
        /// The Hugging Face repository with the MiDaS models.
        /// </summary>
        public const string RepoId = "julienkay/sentis-MiDaS";

        /// <summary>
        /// The model that loads when you name none: MiDaS v2.1 Small, 63 MB. It is the only model the package
        /// always includes. To download it yourself, fetch
        /// <c>https://huggingface.co/julienkay/sentis-MiDaS/resolve/main/onnx/midas_v21_small_256.onnx</c>.
        /// </summary>
        public static HubModelReference DefaultModel => new HubModelReference(PackageId, RepoId, "onnx/midas_v21_small_256.onnx");

        /// <summary>
        /// Which <see cref="BackendType"/> to run the model with.
        /// </summary>
        public BackendType Backend {
            get => _backend;
            set {
                if (_backend != value) {
                    Dispose();
                    _backend = value;
                    InitializeNetwork(_model);
                }
            }
        }
        private BackendType _backend = BackendType.GPUCompute;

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

        /// <summary>
        /// The runtime model.
        /// </summary>
        private Model _model;

        private Worker _worker;
        private Normalization _normalization;

        /// <summary>
        /// the name of the Midas model
        /// </summary>
        private string _name;

        /// <summary>
        /// the (possibly resized) input texture;
        /// </summary>
        private RenderTexture _resizedInput;

        /// <summary>
        /// the input tensor;
        /// </summary>
        private Tensor<float> _input;

        /// <summary>
        /// Caches the last predicted output
        /// </summary>
        private Tensor<float> _predictedDepth;

        private bool _estimationRunning = false;

        /// <summary>
        /// Creates a MiDaS instance for a model that is already loaded. The input size comes from the model, so any
        /// MiDaS model works, also one you converted yourself.
        /// </summary>
        public Midas(Model model, BackendType backend = BackendType.GPUCompute)
            : this(model, backend, "midas") { }

        /// <summary>
        /// Creates a MiDaS instance for a model asset in your project.
        /// </summary>
        public Midas(ModelAsset modelAsset, BackendType backend = BackendType.GPUCompute)
            : this(ModelLoader.Load(modelAsset ?? throw new ArgumentNullException(nameof(modelAsset))), backend, modelAsset.name) { }

        private Midas(Model model, BackendType backend, string name) {
            _name = name;
            _backend = backend;
            InitializeNetwork(model ?? throw new ArgumentNullException(nameof(model)));
        }

        /// <summary>
        /// Loads a model and creates a MiDaS instance. Works on every platform; a model that the project downloads
        /// at runtime is fetched on first use.
        /// </summary>
        /// <param name="model">
        /// Null for <see cref="DefaultModel"/>. A path of a <c>.sentis</c> or <c>.onnx</c> file loads that file.
        /// Anything else is a file of the package's model, for example <c>onnx/dpt_swin2_tiny_256.onnx</c>; the
        /// project must include it in <c>Window &gt; AI Model Hub</c>.
        /// </param>
        /// <param name="backend">The backend to run the model with.</param>
        /// <param name="progress">Reports download progress when the model is downloaded at runtime.</param>
        /// <param name="cancellationToken">Cancels the download.</param>
        public static Task<Midas> FromPretrainedAsync(
            string model = null,
            BackendType backend = BackendType.GPUCompute,
            IProgress<DownloadProgress> progress = null,
            CancellationToken cancellationToken = default) {

            return IsFilePath(model)
                ? Task.FromResult(new Midas(Hub.LoadModelFromFile(model), backend, Path.GetFileNameWithoutExtension(model)))
                : FromPretrainedAsync(ToReference(model), backend, progress, cancellationToken);
        }

        /// <summary>
        /// Loads a model chosen with the <see cref="HubModelAttribute"/> picker or from <see cref="Hub.GetModelFiles"/>,
        /// and creates a MiDaS instance. Works on every platform.
        /// </summary>
        /// <param name="model">The model to load. Null for <see cref="DefaultModel"/>.</param>
        public static async Task<Midas> FromPretrainedAsync(
            HubModelReference model,
            BackendType backend = BackendType.GPUCompute,
            IProgress<DownloadProgress> progress = null,
            CancellationToken cancellationToken = default) {

            model ??= DefaultModel;
            Model loaded;
            try {
                loaded = await model.LoadAsync(progress, cancellationToken);
            } catch (Exception exception) when (IsHubFile(model) && !(exception is OperationCanceledException)) {
                throw LoadException(model, exception);
            }
            return new Midas(loaded, backend, GetName(model));
        }

        /// <summary>
        /// Loads a model without waiting, like <see cref="FromPretrainedAsync(string,BackendType,IProgress{DownloadProgress},CancellationToken)"/>.
        /// Works in the Editor and for bundled models on Windows, macOS, Linux and iOS. On Android and the Web, or
        /// when the model is downloaded at runtime, use <c>FromPretrainedAsync</c>.
        /// </summary>
        public static Midas FromPretrained(string model = null, BackendType backend = BackendType.GPUCompute) {
            return IsFilePath(model)
                ? new Midas(Hub.LoadModelFromFile(model), backend, Path.GetFileNameWithoutExtension(model))
                : FromPretrained(ToReference(model), backend);
        }

        /// <summary>
        /// Loads a model without waiting, where <see cref="FromPretrained(string,BackendType)"/> can.
        /// </summary>
        public static Midas FromPretrained(HubModelReference model, BackendType backend = BackendType.GPUCompute) {
            model ??= DefaultModel;
            Model loaded;
            try {
                loaded = model.Load();
            } catch (Exception exception) when (IsHubFile(model)) {
                throw LoadException(model, exception);
            }
            return new Midas(loaded, backend, GetName(model));
        }

        /// <summary>
        /// A string names a file when that file exists or when it is an absolute path. A missing absolute path then
        /// fails with its path instead of a lookup in the manifest.
        /// </summary>
        private static bool IsFilePath(string model) {
            return !string.IsNullOrWhiteSpace(model) && (File.Exists(model) || Path.IsPathRooted(model));
        }

        private static HubModelReference ToReference(string repoPath) {
            return string.IsNullOrWhiteSpace(repoPath) ? DefaultModel : new HubModelReference(PackageId, RepoId, repoPath);
        }

        private static string GetName(HubModelReference model) {
            return model.ModelAsset != null ? model.ModelAsset.name : Path.GetFileNameWithoutExtension(model.RepoPath);
        }

        private static bool IsHubFile(HubModelReference model) {
            return !model.IsEmpty && model.ModelAsset == null;
        }

        private static InvalidOperationException LoadException(HubModelReference model, Exception exception) {
            return new InvalidOperationException(
                $"Could not load MiDaS model '{model}'. Include the file in Window > AI Model Hub. {exception.Message}",
                exception);
        }

        private void InitializeNetwork(Model model) {
            _model = model;
            _worker = new Worker(_model, Backend);

            int width = _model.inputs[0].shape.Get(2);
            int height = _model.inputs[0].shape.Get(3);
            _normalization = new Normalization(_model.inputs[0].shape, Backend);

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
            Result.name = $"depth_{_name}";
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

            // normalize
            if (NormalizeDepth) {
                _predictedDepth = Normalize(_predictedDepth);
            }
            TextureConverter.RenderToTexture(_predictedDepth, Result);

            Result.name = $"{input.name}_depth_{_name}";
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

            // normalize
            if (NormalizeDepth) {
                _predictedDepth = Normalize(_predictedDepth);
            }
            TextureConverter.RenderToTexture(_predictedDepth, Result);

            Result.name = $"{input.name}_depth_{_name}";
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

        public void Dispose() {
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
