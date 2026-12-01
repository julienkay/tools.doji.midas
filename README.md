# MiDaS

Depth estimation from a single image in Unity, with the [MiDaS](https://github.com/isl-org/MiDaS) models of Intel ISL, on-device with Unity Inference Engine.

[Asset Store](https://assetstore.unity.com/packages/tools/ai-ml-integration/midas-monocular-depth-estimation-268501?aid=1101l3w5RJ&pubref=gh) · [OpenUPM](https://openupm.com/packages/tools.doji.midas/) · [Documentation](https://docs.doji-tech.com/tools.doji.midas/) · [Changelog](tools.doji.midas/CHANGELOG.md) · [Discussion](https://discussions.unity.com/t/released-midas-monocular-depth-estimation/938339) · [More packages](https://www.doji-tech.com/)

![An image and the depth map that MiDaS estimates from it](docs/images/banner.webp)

<sub>One image in, a depth map out.</sub>

## Installation

<details>
<summary>Install from OpenUPM</summary>

1. In **Edit > Project Settings > Package Manager**, add a scoped registry:
   - Name: `OpenUPM`
   - URL: `https://package.openupm.com`
   - Scope: `tools.doji`
2. In **Window > Package Manager**, open **My Registries** and install **MiDaS**.

Or, with the [OpenUPM CLI](https://openupm.com/docs/getting-started-cli.html): `openupm add tools.doji.midas`

</details>

## Usage

```csharp
using Doji.AI.Depth;

var midas = await Midas.FromPretrainedAsync();
midas.EstimateDepth(texture);
RenderTexture depth = midas.Result;
```

[AI Model Hub](https://github.com/julienkay/tools.doji.model-hub) downloads the model from [julienkay/sentis-MiDaS](https://huggingface.co/julienkay/sentis-MiDaS) the first time. Reuse the instance for more images, and dispose it when you're done. The samples estimate the depth of an image, a webcam and a video. See [Getting started](docs/manual/getting-started.md).

## Eleven models

![An image and the depth maps of eleven MiDaS models](docs/images/model_samples.webp)

<sub>From the fast v2.1 Small to DPT BEiT Large: pass a model to `FromPretrainedAsync`, for example `"onnx/dpt_beit_large_384.onnx"`. See [Models](docs/manual/models.md).</sub>

## Development

Open `projects/Midas` in Unity to work on the package and run its EditMode tests.

## Acknowledgements

- [MiDaS](https://github.com/isl-org/MiDaS) by René Ranftl, Katrin Lasinger, David Hafner, Konrad Schindler and Vladlen Koltun: *Towards Robust Monocular Depth Estimation: Mixing Datasets for Zero-Shot Cross-Dataset Transfer*, IEEE TPAMI, 2022.

---

<sub>Made by [Doji Technologies](https://www.doji-tech.com/)</sub>
