# Quick Start: a ThinkGeo map in a .NET MAUI app

`MauiSample` is the finished project of this guide: a .NET MAUI page with a ThinkGeo map on it,
ThinkGeo Cloud Maps as the base map and a shapefile of the world's capitals drawn over it. The map is
drawn on the GPU, which is how ThinkGeo 15.1 draws maps.

The project targets iOS 15, Android 7.0 (API 24) and, on a Windows machine, Windows 10 version
1809 or later. It needs .NET 10 with the MAUI workload.

<img src="assets/quick_start_zoom.gif" width="300" alt="The finished quick start on an iPhone: the world's capitals over the base map, zooming in to Europe and back out">

## Step 1: Create a .NET MAUI project

Create a new **.NET MAUI App** in Visual Studio, or with `dotnet new maui`.

## Step 2: Add the NuGet packages

```xml
<PackageReference Include="ThinkGeo.UI.Maui" Version="15.1.0" />
<PackageReference Include="ThinkGeo.Gpu" Version="15.1.0" />
```

`ThinkGeo.UI.Maui` is the map control and `ThinkGeo.Gpu` is the engine that draws it.

## Step 3: Register the GPU map

In `MauiProgram.cs`, add `UseThinkGeoGpu()` to the app builder. Without it the map has nothing to
draw on.

```csharp
builder
    .UseMauiApp<App>()
    .UseThinkGeoGpu()
```

## Step 4: Add the map to MainPage.xaml

```xml
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             xmlns:thinkgeo="clr-namespace:ThinkGeo.UI.Maui;assembly=ThinkGeo.UI.Maui"
             x:Class="MauiSample.MainPage">
    <ContentPage.Content>
        <Grid>
            <thinkgeo:MapView x:Name="MapView" SizeChanged="MapView_OnSizeChanged" />
        </Grid>
    </ContentPage.Content>
</ContentPage>
```

## Step 5: Add the base map

The map is set up in `MainPage.xaml.cs`, once it has a size. Everything it draws is described by one
`MapStyle`. The base map is a ThinkGeo style over ThinkGeo Cloud's vector tiles; the tiles are kept
on the device between runs.

```csharp
using ThinkGeo.Core;
using ThinkGeo.Core.Styling;
using ThinkGeo.UI.Maui;

namespace MauiSample;

public partial class MainPage : ContentPage
{
    private bool _initialized;

    public MainPage()
    {
        InitializeComponent();
    }

    private async void MapView_OnSizeChanged(object sender, EventArgs e)
    {
        if (_initialized)
            return;
        _initialized = true;

        MapView.MapUnit = GeographyUnit.Meter;

        var cloudTiles = new ThinkGeoVectorTileSource("your ThinkGeo Cloud API key")
        {
            VectorTileCache = new FileTileCache(Path.Combine(FileSystem.Current.CacheDirectory, "ThinkGeoVectorTiles"))
        };

        var style = new MapStyle();
        style.AddStyle(ThinkGeoVectorStyles.Light, cloudTiles);

        // Step 6 adds the capitals here.

        MapView.Basemap = new GpuBasemap(style);

        // Step 7 adds the zoom buttons here.

        MapView.CenterPoint = new PointShape(450061, 1074668);
        MapView.MapScale = 74000000;
        await MapView.RefreshAsync();
    }
}
```

The sample carries a ThinkGeo Cloud key for evaluation. Sign up at
[https://cloud.thinkgeo.com](https://cloud.thinkgeo.com) for a key of your own.

## Step 6: Add your own data

The capitals are a shapefile, `WorldCapitals`, in the project's `AppData` folder. It ships inside
the app as embedded resources:

```xml
<ItemGroup>
  <EmbeddedResource Include="AppData\WorldCapitals.dbf" />
  <EmbeddedResource Include="AppData\WorldCapitals.ids" />
  <EmbeddedResource Include="AppData\WorldCapitals.idx" />
  <EmbeddedResource Include="AppData\WorldCapitals.shp" />
  <EmbeddedResource Include="AppData\WorldCapitals.shx" />
</ItemGroup>
```

and `App.xaml.cs` copies them into the app's data directory before the map page is shown, so the
map can open the shapefile by file path:

```csharp
using System.Reflection;

namespace MauiSample;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // The map page opens the shapefile as soon as it has a size, so it is shown only
        // once the data has been copied out of the app; until then the window is empty.
        var window = new Window(new ContentPage());
        ShowMapWhenDataIsReady(window);
        return window;
    }

    private static async void ShowMapWhenDataIsReady(Window window)
    {
        await CopySampleData(FileSystem.Current.AppDataDirectory);
        window.Page = new AppShell();
    }

    private static async Task CopySampleData(string targetFolder)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var targetDir = Path.Combine(targetFolder, "AppData");
        Directory.CreateDirectory(targetDir);

        foreach (var dataFile in new[] { "WorldCapitals.dbf", "WorldCapitals.ids", "WorldCapitals.idx", "WorldCapitals.shp", "WorldCapitals.shx" })
        {
            var targetFilePath = Path.Combine(targetDir, dataFile);
            if (File.Exists(targetFilePath))
                continue;

            var resourceName = "MauiSample.AppData." + dataFile;
            await using var sourceStream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new FileNotFoundException("Embedded resource not found: " + resourceName);
            await using var targetStream = File.Create(targetFilePath);
            await sourceStream.CopyToAsync(targetStream);
        }
    }
}
```

On the map, a `FeatureSourceVectorTileSource` serves the shapefile as a layer named `capitals`, and
a second style says how that layer is drawn: the image named `capital` at every point. Add the
style to `MainPage`:

```csharp
private const string CapitalStyle = """
{
  "layers": [
    { "type": "symbol",
      "source-layer": "capitals",
      "layout": { "icon-image": "capital", "icon-allow-overlap": true } }
  ]
}
""";
```

and, in `MapView_OnSizeChanged`, add the capitals to the style before it is handed to the map:

```csharp
var filePath = Path.Combine(FileSystem.Current.AppDataDirectory, "AppData", "WorldCapitals.shp");
var capitalTiles = new FeatureSourceVectorTileSource();
capitalTiles.FeatureSources.Add("capitals", new ShapeFileFeatureSource(filePath)
{
    // The shapefile is in decimal degrees and the map is in Spherical Mercator.
    ProjectionConverter = new ProjectionConverter(4326, 3857)
});

style.AddStyle(CapitalStyle, capitalTiles);
style.Images.Add("capital", PointStyle.CreateSimpleCircleStyle(GeoColors.White, 8, GeoColors.Black, 2));
```

## Step 7: Add the zoom buttons and run it

After `MapView.Basemap` is set, let two fingers turn the map and add `+` and `-` buttons:

```csharp
MapView.IsRotationEnabled = true;
MapView.MapTools.Add(new ZoomMapTool());
```

Pick an Android emulator, an iOS simulator or Windows, and run: the world's capitals, as white
circles, over the base map. Pinch to zoom, drag to pan and twist two fingers to rotate. The capitals
are drawn with the map, so they stay sharp and in place at every zoom, as in the animation at the
top of this page.

## More

The how-do-I gallery in [`HowDoISample`](../../HowDoISample) has a sample for each thing the map
can do. The online guide at
[https://docs.thinkgeo.com/products/mobile-maps/quickstart/](https://docs.thinkgeo.com/products/mobile-maps/quickstart/)
covers creating the project and licensing in more detail.
