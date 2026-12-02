# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](http://keepachangelog.com/en/1.0.0/)
and this project adheres to [Semantic Versioning](http://semver.org/spec/v2.0.0.html).


## [Unreleased]

## [2.0.0] - 2026-12-02

### Changed

- The package is now `tools.doji.midas` (was `com.doji.midas`). Remove `com.doji.midas` from your project and install `tools.doji.midas`. The scoped registry needs the `tools.doji` scope.
- Models come from the Hugging Face repository `julienkay/sentis-MiDaS` through AI Model Hub (`tools.doji.model-hub`). The package no longer contains model files or downloads them from GitHub releases. Include the models you use in `Window > AI Model Hub`.
- Requires Unity 6000.3 or later and Sentis 2.6.1 (`com.unity.ai.inference`).
- Changing `Backend` reuses the loaded model instead of loading it again.
- The constructors take an optional `BackendType`.
- Models are named by their path in the repository, for example `onnx/dpt_swin2_tiny_256.onnx`, instead of the `ModelType` enum. `Midas.DefaultModel` is the default.
- `new Midas(Model)` reads the input size from the model and needs no model type.
- `Midas` derives from `PretrainedModel<Midas>` of AI Model Hub, which provides the `FromPretrained` methods, `DefaultModel`, `PackageId`, `Name`, and `Backend`. The class is sealed.

### Added

- `Midas.FromPretrainedAsync` loads the model on every platform, also when builds download models at runtime. It takes a model path, a file path of your own, or a `HubModelReference`. `Midas.FromPretrained` loads without waiting where that works.
- `new Midas(ModelAsset)` uses a model asset of your own.
- The samples choose the model with a `[HubModel]` dropdown in the Inspector. The manifest gives each model a label with its size.

### Removed

- `ModelType`, the `Midas.ModelType` property, and `new Midas(ModelType)`. Use `Midas.FromPretrainedAsync("onnx/<model>.onnx")`, or create a new instance to change the model.

- The `EstimateDepth(Texture, object)` overload, which was not implemented.
- The Editor assembly `Doji.Midas.Editor`, which downloaded models into the package.

### Fixed

- The async webcam sample no longer freezes when paused.
- `GetMinMax` works when `NormalizeDepth` is on, and returns the range of the raw prediction. It used to fail on the CPU and GPU backends.
- The samples work when `Active Input Handling` is set to `Input System Package (New)`. They used to throw `InvalidOperationException` every frame.

## [1.4.0] - 2025-06-27

### Changed

- Updated Sentis dependency to Inference Engine 2.2.1

## [1.3.0] - 2024-09-23

### Added

- Added method overloads to allow spreading the depth estimation over multiple frames.

### Changed

- Updated Sentis dependency to 2.1.0

## [1.2.0] - 2024-09-03

### Changed

- Updated Sentis dependency to 2.0.0

## [1.1.0] - 2024-08-17

### Changed

- Updated Sentis dependency to 1.6.0-pre.1
- Normalization is now handled by a separate class using the Functional API

## [1.0.1] - 2024-02-09

### Added

- Add a sample scene for depth estimation on videos.

### Fixed

- Fixed scale/shift calculation from min/max distance in sample scenes.

## [1.0.0] - 2024-01-22

- Initial Release