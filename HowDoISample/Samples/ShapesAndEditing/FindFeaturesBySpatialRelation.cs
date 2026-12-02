using ThinkGeo.Core;
using ThinkGeo.Core.Styling;
using ThinkGeo.Gpu;
using ThinkGeo.UI.Maui;

namespace HowDoISample.Samples;

/// <summary>
/// Two questions asked of Frisco's zoning polygons: tap the map and either the one
/// the point falls inside or everything within five hundred metres of it lights up,
/// with the number of matches underneath.
/// </summary>
/// <remarks>
/// A tap is a point, so the two relations worth asking are the polygon the point is
/// inside and the polygons it is near.
/// </remarks>
public class FindFeaturesBySpatialRelation : SamplePage
{
    private const string ZoningStyle = """
    {
      "layers": [
        { "type": "fill",
          "source-layer": "zoning",
          "paint": {
              "fill-color": "rgba(147,112,219,0.35)",
              "fill-outline-color": "#B39DDB" }
        }
      ]
    }
    """;

    private static readonly string[] Relations =
    {
        // Both are relative to the point that was tapped.
        "Containing",
        "Within 500 m",
    };

    // Zoning is thousands of static polygons - the tile pipeline's case. The query
    // shape and the matches are a handful of features that change on every tap,
    // which is the geometry source's case.
    private readonly DynamicSource _query = new();
    private readonly DynamicSource _matches = new();

    private QueryTools _zoningQuery;
    private FeatureSource _zoning;
    private MapView _map;
    private Label _status;
    private int _relation;

    protected override void BuildMap(MapView map)
    {
        _map = map;
        map.MapUnit = GeographyUnit.Meter;

        var zoning = new ShapeFileFeatureSource(SampleShared.Shapefile("Zoning.shp"))
        {
            ProjectionConverter = new ProjectionConverter(2276, 3857),
        };

        var tiles = new FeatureSourceVectorTileSource();
        tiles.FeatureSources.Add("zoning", zoning);

        // The tile cutter reads the source it is given on its own threads, so a
        // source that is not safe to read from two threads at once is queried
        // through a copy.
        _zoning = zoning.ConcurrentAccess == ConcurrentAccess.Safe ? zoning : zoning.CloneDeep();
        _zoningQuery = new QueryTools(_zoning);

        var style = new MapStyle();
        style.AddStyle(ThinkGeoVectorStyles.Dark, new ThinkGeoVectorTileSource(SampleShared.CloudApiKey)
        {
            VectorTileCache = new FileTileCache(SampleShared.VectorTileCacheFolder),
        });
        style.AddStyle(ZoningStyle, tiles);

        // A ringed circle is no shape the renderer has of its own, so it is drawn
        // once and registered under the name the point marker asks for.
        style.Images.Add("pin", PointStyle.CreateSimpleCircleStyle(GeoColors.White, 8, GeoColors.Black, 2));
        style.AddDynamic(_matches);
        style.AddDynamic(_query);
        map.Basemap = new GpuBasemap(style);

        AddChoiceStrip(Relations, 0, index => { _relation = index; Run(_seed); });
        _status = AddStatusLabel();

        // Where the tap meets the ground, which on a tilted map is not where a flat view
        // of the same scale would put it.
        map.SingleTap += (_, e) =>
        {
            if (map.TryToWorldCoordinate(e.X, e.Y, 0, out var world)) Run(world);   // else above the horizon
        };

        map.CenterPoint = new PointShape(-10779200, 3912500);
        map.MapScale = 60000;
        _ = map.RefreshAsync();

        Run(map.CenterPoint);
    }

    private PointShape _seed;

    private void Run(PointShape point)
    {
        if (point == null) return;
        _seed = point;

        // The shapes alone. The data behind each feature comes back from the same
        // query when it is asked for with ReturningColumnsType.AllColumns.
        _zoning.Open();
        var found = _relation == 0
            ? _zoningQuery.GetFeaturesContaining(point, ReturningColumnsType.NoColumns)
            : _zoningQuery.GetFeaturesWithinDistanceOf(
                point, GeographyUnit.Meter, DistanceUnit.Meter, MercatorMeters(500, point), ReturningColumnsType.NoColumns);
        var verb = _relation == 0 ? "containing" : "within 500 m of";
        var matches = found.ToList();
        _zoning.Close();

        _matches.Clear();
        for (var i = 0; i < matches.Count; i++)
        {
            _matches.SetArea($"match{i}", matches[i],
                new GeoColor(120, GeoColors.Orange), GeoColors.OrangeRed, 2f);
        }

        _query.Clear();
        _query.SetPoint("seed", new Feature(point), sizeInPixel: 16f, iconName: "pin");

        _status.Text = matches.Count switch
        {
            0 => $"no zoning areas {verb} the point",
            1 => $"1 zoning area {verb} the point",
            _ => $"{matches.Count} zoning areas {verb} the point",
        };
        _ = _map.RefreshAsync();
    }

    /// <summary>
    /// A distance on the ground in the map's web-mercator meters, which stretch away from
    /// the equator by 1 / cos(latitude): at Frisco 500 m on the ground is about 600 of them.
    /// </summary>
    private static double MercatorMeters(double groundMeters, PointShape point)
    {
        var latitude = Math.Atan(Math.Sinh(point.Y / 6378137.0));
        return groundMeters / Math.Cos(latitude);
    }
}
