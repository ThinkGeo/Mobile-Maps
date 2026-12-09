using ThinkGeo.Core;
using ThinkGeo.Core.Styling;
using ThinkGeo.UI.Maui;

namespace HowDoISample.Samples;

/// <summary>
/// A map with no network at all: tiles read from an archive file on the device.
/// MBTiles and PMTiles, vector and raster - the renderer never learns which.
/// </summary>
public class OfflineTiles : SamplePage, IDisposable
{
    private static readonly string[] Archives =
    {
        "MBTiles vector",
        "PMTiles vector",
        "MBTiles raster",
        "PMTiles raster",
    };

    private MapView _map;
    private Label _status;

    // The archive on the map. A basemap leaves its sources open when it is disposed,
    // so the page closes the archive itself when it is replaced or the page is left.
    private IDisposable _archive;

    // Counts the taps on the strip, so an archive that opens after a later tap is not
    // put on the map over it.
    private int _request;

    protected override void BuildMap(MapView map)
    {
        _map = map;
        map.MapUnit = GeographyUnit.Meter;

        AddChoiceStrip(Archives, 0, index => _ = ShowAsync(index));
        _status = AddStatusLabel();

        _ = ShowAsync(0);
    }

    /// <summary>
    /// A different archive is a different basemap - nothing carries over - so each
    /// choice is a new one, opened at the archive's own extent.
    /// </summary>
    private async Task ShowAsync(int index)
    {
        var request = ++_request;

        try
        {
            var (style, extent, archive) = await OpenAsync(index);
            if (request != _request)
            {
                archive.Dispose();
                return;
            }

            var previous = _map.Basemap;
            _map.Basemap = new GpuBasemap(style);
            previous?.Dispose();
            _archive?.Dispose();
            _archive = archive;
            OpenOn(_map, extent);

            // The status line is only for a failure.
            _status.IsVisible = false;
        }
        catch (Exception exception)
        {
            if (request != _request) return;

            // Without the archive there is nothing to draw, and saying so beats an
            // empty window.
            _status.Text = "Unavailable: " + exception.Message.Split('\n')[0];
            _status.IsVisible = true;
        }

        await _map.RefreshAsync();
    }

    /// <summary>The line that differs: which class reads which archive.</summary>
    private static async Task<(MapStyle Style, RectangleShape Extent, IDisposable Archive)> OpenAsync(int index)
    {
        switch (index)
        {
            case 0:
            {
                var tiles = new MbTilesVectorTileSource(Data("Mbtiles", "maplibre.mbtiles"));
                await tiles.OpenAsync();
                return (
                    new MapStyle(File.ReadAllText(Data("Mbtiles", "style.json")), tiles),
                    tiles.GetBoundingBox(),
                    tiles);
            }

            case 1:
            {
                var tiles = new PmTilesVectorTileSource(Data("Pmtiles", "frisco.pmtiles"));
                await tiles.OpenAsync();
                return (
                    new MapStyle(File.ReadAllText(Data("Pmtiles", "style.json")), tiles),
                    tiles.GetBoundingBox(),
                    tiles);
            }

            // The raster archives are opened before they are handed over: open is where
            // they read their own zoom range, so the renderer stretches the last level
            // instead of asking for levels the file does not have.
            case 2:
            {
                var tiles = new MbTilesRasterTileSource(Data("Mbtiles", "test.mbtiles"))
                {
                    // The credit the archive's own metadata asks for; the map shows it.
                    Attribution = "\u00a9 OpenMapTiles Satellite",
                };
                await tiles.OpenAsync();
                return (new MapStyle().AddRaster(tiles), MaxExtents.SphericalMercator, tiles);
            }

            default:
            {
                var tiles = new PmTilesRasterTileSource(Data("Pmtiles", "stamen_toner.pmtiles"))
                {
                    // Stamen's Toner tiles, drawn from OpenStreetMap; the map shows this credit.
                    Attribution = "Map tiles by Stamen Design \u00b7 \u00a9 OpenStreetMap contributors",
                };
                await tiles.OpenAsync();
                return (new MapStyle().AddRaster(tiles), MaxExtents.SphericalMercator, tiles);
            }
        }
    }

    public void Dispose()
    {
        _archive?.Dispose();
        _archive = null;
    }

    private static string Data(params string[] parts)
        => Path.Combine(new[] { SampleShared.DataFolder }.Concat(parts).ToArray());
}
