# MiDaS Models

There are variety of different MiDaS models available. To be able to use them with Unity Sentis, the official models were converted to ONNX using [this colab notebook][colab]. The package loads them from [julienkay/sentis-MiDaS][hf_repo] through AI Model Hub (`tools.doji.model-hub`).


## Overview

| Model Type                    | Size     | MiDaS Version   |
|-------------------------------|----------|-----------------|
| [midas_v21_small_256][1]      | 63 MB    | 2.1             |
| [midas_v21_384][2]            | 397 MB   | 2.1             |
| [dpt_beit_large_512][3]       | 1.34 GB  | 3.1             |
| [dpt_beit_large_384][4]       | 1.34 GB  | 3.1             |
| [dpt_beit_base_384][5]        | 450 MB   | 3.1             |
| [dpt_swin2_large_384][6]      | 832 MB   | 3.1             |
| [dpt_swin2_base_384][7]       | 410 MB   | 3.1             |
| [dpt_swin2_tiny_256][8]       | 157 MB   | 3.1             |
| [dpt_swin_large_384][9]       | 854 MB   | 3.1             |
| [dpt_next_vit_large_384][10]  | 267 MB   | 3.1             |
| [dpt_levit_224][11]           | 136 MB   | 3.0             |
| [dpt_large_384][12]           | 1.27 GB  | 3.0             |


## Get The Models

The package lists `julienkay/sentis-MiDaS` in its `model-hub-manifest.json`. `midas_v21_small_256` is required; every other model is an optional file, so each project downloads only the models it uses. Turn them on in `Window > AI Model Hub` under **Optional files**, then click **Download & Import**. See the [AI Model Hub manual][model_hub_docs].

Pass the model's path, for example `onnx/dpt_swin2_tiny_256.onnx`, to @Doji.AI.Depth.Midas.FromPretrainedAsync*, or choose it with a `[HubModel(Midas.PackageId)]` field in the Inspector. If the model is not included in the project, loading throws an exception that names the model and its file.


## Which Model To Use

### Overview

You should choose the appropriate model type based on your requirements, considering factors such as accuracy, model size and performance.

The available models usually have a tradeoff between memory & performance and the accuracy/quality of the depth estimation.

The [official MiDaS documentation][docs_official] does a fairly good job of showcasing the different capabilities, so I'll just copy the performance overview here:

![overview](../images/overview.webp)

Generally, if you have a hard realtime requirement, e.g. when you want to do depth estimation at runtime or on mobile devices, you may want to use smaller models like midas_v21_small_256 or dpt_swin2_tiny_256. If you need best quality (editor tools) or depth estimation needs to happen just once, you might be able to use models like dpt_swin2_large_384 or dpt_beit_large_384. Keep in mind the larger memory requirements for these model though.

### Examples

The comparison below is only meant to give a rough overview of the capabilities of each model.
Judging the quality of a depth map from just a 2D image is hard. Consider using the WebcamSample that is included with the package to see how the different models perform when when projecting the estimated depth back into 3D as a point cloud.
![samples](../images/model_samples.webp)

[colab]: https://github.com/julienkay/tools.doji.midas/blob/master/tools/MiDaS_ONNX_Export.ipynb
[hf_repo]: https://huggingface.co/julienkay/sentis-MiDaS
[model_hub_docs]: https://docs.doji-tech.com/tools.doji.model-hub/manual/getting-started-project-users.html
[docs_official]: https://github.com/isl-org/MiDaS
[1]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/midas_v21_small_256.onnx
[2]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/midas_v21_384.onnx
[3]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/dpt_beit_large_512.onnx
[4]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/dpt_beit_large_384.onnx
[5]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/dpt_beit_base_384.onnx
[6]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/dpt_swin2_large_384.onnx
[7]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/dpt_swin2_base_384.onnx
[8]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/dpt_swin2_tiny_256.onnx
[9]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/dpt_swin_large_384.onnx
[10]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/dpt_next_vit_large_384.onnx
[11]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/dpt_levit_224.onnx
[12]: https://huggingface.co/julienkay/sentis-MiDaS/blob/main/onnx/dpt_large_384.onnx
