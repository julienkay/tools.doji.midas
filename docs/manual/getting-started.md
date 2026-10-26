# Getting started

This page will cover the basics of using the Midas package.

## Get The Models

The package does not contain model files. It loads them from the Hugging Face repository
[julienkay/sentis-MiDaS](https://huggingface.co/julienkay/sentis-MiDaS) through AI Model Hub
(`tools.doji.model-hub`), which Package Manager installs with the package.

1. Open `Window > AI Model Hub`.
2. Select `julienkay/sentis-MiDaS`. `midas_v21_small_256` is always included. Turn on the other models you
   want to use under **Optional files**.
3. Click **Download & Import**.

Builds bundle the imported models by default. To download them in the player instead, see the
[AI Model Hub manual][model_hub_docs]. A player that downloads ONNX models also needs the ONNX Model Loader
package (`tools.doji.onnx-model-loader`) to convert them.


## Basic Usage

To start, create a 'Midas' instance. `FromPretrainedAsync` works on every platform, also when the model is
downloaded at runtime:

```CSharp
Midas midas = await Midas.FromPretrainedAsync();
```

`FromPretrained` loads the model without waiting. It works in the Editor and for bundled models on Windows,
macOS, Linux and iOS:

```CSharp
var midas = Midas.FromPretrained();
```

Then you can pass in a Texture2D to @Doji.AI.Depth.Midas.EstimateDepth(Texture,System.Boolean)

```CSharp
// Estimate depth from an input texture
midas.EstimateDepth(inputImage);
RenderTexture predictedDepth = midas.Result;

// ... use predictedDepth as needed
```

Finally, when you're done you should call 'Dispose()' to properly free up native memory resources.

```CSharp
midas.Dispose();
```

You can reuse the same 'Midas' instance for multiple inferences. But if you only need it once, you might want to use the 'using' statement, so you don't need to worry about disposing it:

```CSharp
using (Midas midas = Midas.FromPretrained()) {
    // your code
}
```

A simple example on how to use the library can also be found in the 'Basic Sample' that can be imported via the Package Manager.


## Choosing a Model

The default model is @Doji.AI.Depth.Midas.DefaultModel, MiDaS v2.1 Small. Pass the path of another model in
the [julienkay/sentis-MiDaS](https://huggingface.co/julienkay/sentis-MiDaS) repository to load it. The project
must include it in `Window > AI Model Hub`:

```CSharp
var midas = await Midas.FromPretrainedAsync("onnx/dpt_beit_large_384.onnx");
```

To let users pick a model in the Inspector, add a `HubModelReference` field with the `HubModel` attribute. The
dropdown lists the MiDaS models, and marks the ones the project does not include yet:

```CSharp
[HubModel(Midas.PackageId)]
public HubModelReference Model = Midas.DefaultModel;

private async void Start() {
    _midas = await Midas.FromPretrainedAsync(Model);
}
```

The samples use this field. `Hub.GetModelFilesAsync(Midas.PackageId)` lists the same models at runtime, for
example for a settings menu.

### Using your own model

MiDaS also loads models that do not come through AI Model Hub:

```CSharp
var fromFile  = await Midas.FromPretrainedAsync(Path.Combine(Application.persistentDataPath, "depth.onnx"));
var fromAsset = new Midas(myModelAsset);
var fromModel = new Midas(ModelLoader.Load(path));
```

A path to a file loads that file: `.sentis` files directly, `.onnx` files after conversion. Converting ONNX files
in a player needs the ONNX Model Loader package (`tools.doji.onnx-model-loader`). The input size comes from the
model, so a MiDaS model you converted yourself works too.

Note, that different models can have different output sizes, so the size of the predicted depth map depends on
the model.

For more information on available models and when to use which, see the [Models](~/manual/models.md) page.


## Choosing a Backend

Use the Backend property to set the desired backend for model execution (GPUCompute by default).
Changing the backend creates a new worker for the loaded model.

```CSharp
midas.Backend = BackendType.CPU;
```


## Normalizing Depth

Set the NormalizeDepth property to true if you want to normalize the estimated depth values between 0 and 1. This is mainly useful for visualization.

[model_hub_docs]: https://docs.doji-tech.com/tools.doji.model-hub/manual/getting-started-project-users.html
