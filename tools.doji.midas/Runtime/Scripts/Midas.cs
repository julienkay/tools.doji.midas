using System;
using System.Collections;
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
        /// Which of the MiDaS models to run.
        /// </summary>
        public ModelType ModelType {
            get => _modelType;
            set {
                if (_modelType != value) {
                    Dispose();
                    _modelType = value;
                    InitializeNetwork();
                }
            }
        }
        private ModelType _modelType;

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
        /// Initializes a new instance of MiDaS and loads the model without waiting.
        /// </summary>
        /// <remarks>
        /// The model comes from AI Model Hub (<c>tools.doji.model-hub</c>). Loading without waiting works in the Editor and
        /// for bundled models on Windows, macOS, Linux and iOS. On Android and the Web, or when the model is
        /// downloaded at runtime, use <see cref="CreateAsync"/>.
        /// </remarks>
        public Midas(ModelType modelType = ModelType.midas_v21_small_256, BackendType backend = BackendType.GPUCompute) {
            _modelType = modelType;
            _backend = backend;
            InitializeNetwork();
        }

        /// <summary>
        /// Initializes a new instance of MiDaS with a model that you loaded yourself.
        /// </summary>
        public Midas(Model model, BackendType backend = BackendType.GPUCompute) {
            _modelType = ModelType.Unknown;
            _name = "unknown-midas";
            _backend = backend;
            InitializeNetwork(model);
        }

        private Midas(ModelType modelType, Model model, BackendType backend) {
            _modelType = modelType;
            _name = modelType.FileName();
            _backend = backend;
            InitializeNetwork(model);
        }

        /// <summary>
        /// Loads the model from AI Model Hub and creates a MiDaS instance. Works on every platform, and for
        /// bundled and downloaded models. A downloaded model is fetched on first use.
        /// </summary>
        /// <param name="modelType">The MiDaS model to load. The project must include it in Model Hub.</param>
        /// <param name="backend">The backend to run the model with.</param>
        /// <param name="progress">Reports download progress when the model is downloaded at runtime.</param>
        /// <param name="cancellationToken">Cancels the download.</param>
        public static async Task<Midas> CreateAsync(
            ModelType modelType = ModelType.midas_v21_small_256,
            BackendType backend = BackendType.GPUCompute,
            IProgress<DownloadProgress> progress = null,
            CancellationToken cancellationToken = default) {

            Model model;
            try {
                model = await Hub.LoadModelAsync(ModelExtensions.PackageId, modelType.RepoId(), modelType.RepoPath(), progress, cancellationToken);
            } catch (Exception exception) when (!(exception is OperationCanceledException)) {
                throw LoadException(modelType, exception);
            }
            return new Midas(modelType, model, backend);
        }

        private void InitializeNetwork() {
            if (_modelType == ModelType.Unknown) {
                throw new InvalidOperationException("Not a valid model type.");
            }

            _name = _modelType.FileName();

            Model model;
            try {
                model = Hub.LoadModel(ModelExtensions.PackageId, _modelType.RepoId(), _modelType.RepoPath());
            } catch (Exception exception) {
                throw LoadException(_modelType, exception);
            }
            InitializeNetwork(model);
        }

        private static InvalidOperationException LoadException(ModelType modelType, Exception exception) {
            return new InvalidOperationException(
                $"Could not load MiDaS model '{modelType}' ({ModelExtensions.RepositoryId}:{modelType.RepoPath()}). " +
                $"Include the file in the AI Model Hub window. {exception.Message}",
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
