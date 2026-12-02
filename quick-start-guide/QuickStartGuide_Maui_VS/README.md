# Quick Start: a ThinkGeo map in a .NET MAUI app

`MauiSample` is the finished project of the
[Mobile Maps Quick Start](https://docs-v15.thinkgeo.com/products/mobile-maps/quickstart/): a .NET MAUI
page with a ThinkGeo map on it, ThinkGeo Cloud Maps as the base map and a shapefile of the world's
capitals drawn over it. The guide walks through building it step by step.

<img src="assets/quick_start_zoom.gif" width="300" alt="The finished quick start on an iPhone: the world's capitals over the base map, zooming in to Europe and back out">

## Run it

You need .NET 10 with the MAUI workload. Open `MauiSample.sln`, pick an Android emulator, an iOS
simulator or Windows, and run. From the command line:

```
dotnet build MauiSample/MauiSample.csproj -t:Run -f net10.0-android36.0
```

The app runs on iOS 15, Android 5.0 (API 21) and Windows 10 version 1809 or later. Without a license
key the map carries a watermark; the guide's
[License](https://docs-v15.thinkgeo.com/products/mobile-maps/quickstart/#license) section explains.
