using Microsoft.Maui.Controls.Shapes;
using ThinkGeo.Core;
using ThinkGeo.Core.Styling;
using ThinkGeo.UI.Maui;

namespace HowDoISample.Samples;

/// <summary>
/// The city with its real height. The ThinkGeo Cloud styles carry a fill-extrusion
/// layer for buildings, so Manhattan stands up with no layer of its own, and the map
/// opens already tilted because the tilt is what makes the height visible.
/// <para>
/// The switch changes the whole map between the light and the dark ThinkGeo style:
/// a different map is a different style over the same tiles. Everything specific to the
/// GPU is the one line that assigns the basemap; the map view, the camera and the
/// gestures are the ordinary MAUI ones.
/// </para>
/// </summary>
public class BuildingsIn3D : ContentPage
{
    /// <summary>
    /// The ThinkGeo Cloud vector tiles both themes draw from, kept on the device between
    /// runs. One source for the two styles, so flipping the theme does not fetch the
    /// tiles again.
    /// </summary>
    private readonly ThinkGeoVectorTileSource _cloud = new(SampleShared.CloudApiKey)
    {
        VectorTileCache = new FileTileCache(SampleShared.VectorTileCacheFolder),
    };

    /// <summary>
    /// Fifth Avenue in the eighties, where the Upper East Side meets Central Park, in
    /// spherical mercator metres. The park puts an open half against a built one, so
    /// the skyline has an edge to be read against.
    /// </summary>
    private static readonly PointShape HomeCenter = new(-8233300d, 4980400d);

    /// <summary>
    /// Close enough that the buildings are the view, and far enough that the view
    /// reaches past the first block.
    /// </summary>
    private static readonly double HomeScale = new ThinkGeoCloudMapsZoomLevelSet().GetScales()[15];

    /// <summary>The tilt the map opens at; seen from straight above, the extrusions are just roofs.</summary>
    private const double HomeTilt = 60;

    /// <summary>Where the camera goes once it knows where you are: a few blocks.</summary>
    private static readonly double LocatedScale = new ThinkGeoCloudMapsZoomLevelSet().GetScales()[16];

    /// <summary>The pulsing halo's resting diameter, in units of the dot it surrounds.</summary>
    private const double PuckSize = 64;

    private readonly MapView _map;
    private readonly GpuBasemap _basemap;
    private readonly SimpleMarkerOverlay _markers = new();
    private Marker _puck;
    private Label _locateStatus;
    private View _locateIcon;
    private bool _locating;
    private bool _dark = true;

    public BuildingsIn3D()
    {
        Title = "Buildings in 3D";
        // The map draws to the bottom edge of the screen rather than being inset
        // above the home indicator, and the home indicator is asked to dim itself -
        // see SamplePage, which does the same for every other sample.
        SafeAreaEdges = SafeAreaEdges.None;
        Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.Page.SetPrefersHomeIndicatorAutoHidden(this, true);

        _map = new MapView
        {
            MapUnit = GeographyUnit.Meter,
            IsRotationEnabled = true,
            CenterPoint = HomeCenter,
            MapScale = HomeScale,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill,
        };

        // A style and nothing else. A basemap is not one of the Overlays - it is the
        // ground they sit on.
        _basemap = new GpuBasemap(StyleFor(_dark));
        _map.Basemap = _basemap;

        // The map opens already tilted. Two fingers sliding together change it from
        // here.
        _map.TiltAngle = HomeTilt;

        // The map draws itself once it first has a size.
        _map.Behaviors.Add(new AutoLoadMapViewBehavior());

        // The puck is a view on the map rather than a drawing in it, so it can be a
        // MAUI animation - see Markers for the same trick on an ordinary pin.
        _map.Overlays.Add(_markers);

        // No navigation bar, as on every sample: see SamplePage.
        NavigationPage.SetHasNavigationBar(this, false);

        Content = new Grid { Children = { _map, BuildAttribution(), BuildThemeToggle(), BuildLocateButton(), BuildLocateStatus(), SamplePage.BuildBackChip(this) } };

        // See SamplePage.FillSafeArea and SamplePage.KeepLayersToEdges: again whenever
        // the page changes shape, since the strips move when the phone turns.
        SamplePage.KeepLayersToEdges(_map);
        Loaded += (_, _) => SamplePage.FillSafeArea(_map);
        SizeChanged += (_, _) => Dispatcher.Dispatch(() => SamplePage.FillSafeArea(_map));
    }

    /// <summary>
    /// The two themes, each built once and kept: a MapStyle made from a URI fetches
    /// and parses that document before the map can draw it, so a style built on every
    /// flip would pay for that each time.
    /// </summary>
    private MapStyle StyleFor(bool dark)
        => dark ? _darkStyle ??= BuildStyle(true) : _lightStyle ??= BuildStyle(false);

    private MapStyle _darkStyle;
    private MapStyle _lightStyle;

    /// <summary>
    /// One of the two ThinkGeo styles. Each has a fill-extrusion layer reading the
    /// buildings' render_height and render_min_height, in the colours of its theme,
    /// from zoom 14 on.
    /// </summary>
    private MapStyle BuildStyle(bool dark)
        => new(dark ? ThinkGeoVectorStyles.Dark : ThinkGeoVectorStyles.Light, _cloud);

    /// <summary>
    /// The round button in the bottom right corner: it asks the phone where it is and
    /// takes the camera there. The icon is drawn rather than loaded - a ring, a dot
    /// and four ticks - so the page carries no image file.
    /// </summary>
    private View BuildLocateButton()
    {
        var ring = new Ellipse
        {
            Stroke = new SolidColorBrush(Color.FromArgb("#1E88E5")),
            StrokeThickness = 2,
            WidthRequest = 18,
            HeightRequest = 18,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };

        var centre = new Ellipse
        {
            Fill = new SolidColorBrush(Color.FromArgb("#1E88E5")),
            WidthRequest = 6,
            HeightRequest = 6,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };

        var icon = new Grid
        {
            WidthRequest = 26,
            HeightRequest = 26,
            Children = { ring, centre },
        };

        // The four ticks that make a ring read as a sight rather than as a circle.
        foreach (var (horizontal, vertical) in new[]
                 {
                     (LayoutOptions.Center, LayoutOptions.Start),
                     (LayoutOptions.Center, LayoutOptions.End),
                     (LayoutOptions.Start, LayoutOptions.Center),
                     (LayoutOptions.End, LayoutOptions.Center),
                 })
        {
            var along = horizontal == LayoutOptions.Center;
            icon.Children.Add(new Rectangle
            {
                Fill = new SolidColorBrush(Color.FromArgb("#1E88E5")),
                WidthRequest = along ? 2 : 5,
                HeightRequest = along ? 5 : 2,
                HorizontalOptions = horizontal,
                VerticalOptions = vertical,
            });
        }

        _locateIcon = icon;

        var button = new Border
        {
            Content = icon,
            Padding = new Thickness(11),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 24 },
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(0, 0, 16, 12),
        };

        button.SetAppThemeColor(VisualElement.BackgroundColorProperty,
            Color.FromArgb("#F2FFFFFF"), Color.FromArgb("#F2202124"));

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await LocateAsync();
        button.GestureRecognizers.Add(tap);

        return button;
    }

    /// <summary>
    /// What the button has to say, and only while it has something to say. Locating
    /// can be refused, can time out and can take a few seconds, and a button that
    /// gives no account of any of that reads as broken.
    /// </summary>
    private View BuildLocateStatus()
    {
        _locateStatus = new Label
        {
            FontSize = 12,
            IsVisible = false,
            Padding = new Thickness(12, 6),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(0, 0, 0, 68),
        };

        _locateStatus.SetAppThemeColor(VisualElement.BackgroundColorProperty,
            Color.FromArgb("#F2FFFFFF"), Color.FromArgb("#F2202124"));
        _locateStatus.SetAppThemeColor(Label.TextColorProperty,
            Color.FromArgb("#1F2328"), Color.FromArgb("#E6E6E6"));

        return _locateStatus;
    }

    private void ShowLocateStatus(string text)
    {
        _locateStatus.Text = text;
        _locateStatus.IsVisible = true;
    }

    /// <summary>
    /// Asks the phone where it is, and puts the camera and the puck there.
    /// </summary>
    /// <remarks>
    /// The permission is asked for rather than assumed, and a refusal is an answer
    /// rather than an error: the button says so and the map stays where it was. The
    /// Android manifest and the Info.plist declare what is being asked for.
    /// </remarks>
    private async Task LocateAsync()
    {
        if (_locating)
        {
            return;
        }

        _locating = true;
        _locateIcon.Opacity = 0.35;
        ShowLocateStatus("Finding you\u2026");

        try
        {
            var permission = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (permission != PermissionStatus.Granted)
            {
                permission = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            }

            if (permission != PermissionStatus.Granted)
            {
                ShowLocateStatus("Location is turned off for this app");
                return;
            }

            // The last fix first, because it is instant and is usually good enough to
            // put the camera in the right city while the radio works on the real one.
            var location = await Geolocation.Default.GetLastKnownLocationAsync()
                ?? await Geolocation.Default.GetLocationAsync(
                    new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(12)));

            if (location == null)
            {
                ShowLocateStatus("No fix yet - try under open sky");
                return;
            }

            var world = ToMercator(location.Longitude, location.Latitude);
            ShowPuck(world);

            // The tilt is kept: this map's subject is the height.
            _map.CenterPoint = world;
            _map.MapScale = LocatedScale;
            await _map.RefreshAsync();

            ShowLocateStatus(location.Accuracy is > 0
                ? FormattableString.Invariant($"Here, to about {location.Accuracy:N0} m")
                : "Here");
        }
        catch (FeatureNotSupportedException)
        {
            ShowLocateStatus("No location service on this device");
        }
        catch (Exception exception)
        {
            ShowLocateStatus("Location failed: " + exception.Message.Split('\n')[0]);
        }
        finally
        {
            _locating = false;
            _locateIcon.Opacity = 1;
        }
    }

    /// <summary>Longitude and latitude as the map's own metres.</summary>
    private static PointShape ToMercator(double longitude, double latitude)
    {
        var converter = new ProjectionConverter(4326, 3857);
        converter.Open();

        try
        {
            var vertex = converter.ConvertToExternalProjection(longitude, latitude);
            return new PointShape(vertex.X, vertex.Y);
        }
        finally
        {
            converter.Close();
        }
    }

    /// <summary>
    /// The blue dot, with the halo that breathes out of it. A second fix moves the one
    /// that is there rather than leaving a trail of them.
    /// </summary>
    private void ShowPuck(PointShape position)
    {
        if (_puck != null)
        {
            _puck.Position = position;
            _ = _markers.RefreshAsync();
            return;
        }

        var halo = new Ellipse
        {
            Fill = new SolidColorBrush(Color.FromRgba(30, 136, 229, 90)),
            WidthRequest = 22,
            HeightRequest = 22,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };

        var dot = new Ellipse
        {
            Fill = new SolidColorBrush(Color.FromArgb("#1E88E5")),
            Stroke = new SolidColorBrush(Colors.White),
            StrokeThickness = 3,
            WidthRequest = 20,
            HeightRequest = 20,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };

        _puck = new Marker
        {
            Position = position,
            WidthRequest = PuckSize,
            HeightRequest = PuckSize,
            Content = new Grid { WidthRequest = PuckSize, HeightRequest = PuckSize, Children = { halo, dot } },
        };

        // Out and away to nothing, then again from the dot: the halo is a wave leaving
        // the fix rather than a circle changing size.
        _puck.Loaded += async (_, _) =>
        {
            while (_puck != null && _puck.IsLoaded)
            {
                halo.Scale = 1;
                halo.Opacity = 0.9;
                await Task.WhenAll(
                    halo.ScaleToAsync(2.6, 1100, Easing.SinOut),
                    halo.FadeToAsync(0, 1100, Easing.SinOut));
                await Task.Delay(400);
            }
        };

        _markers.AddMarker(Guid.NewGuid().ToString(), _puck);
        _ = _markers.RefreshAsync();
    }

    /// <summary>
    /// Credit for the data, over the map and never hidden. Both published styles draw
    /// OpenStreetMap, the building heights included, and the ODbL it is licensed under
    /// asks for the credit to be on the map. This page is not a SamplePage, so it
    /// carries its own rather than inheriting one.
    /// </summary>
    private View BuildAttribution()
    {
        var credit = new Label
        {
            Text = "\u00a9 OpenStreetMap contributors",
            FontSize = 10,
            Padding = new Thickness(6, 2),
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(0, 0, 16, 68),
        };

        credit.SetAppThemeColor(VisualElement.BackgroundColorProperty,
            Color.FromRgba(255, 255, 255, 190), Color.FromRgba(32, 33, 36, 190));
        credit.SetAppThemeColor(Label.TextColorProperty,
            Color.FromArgb("#3C4043"), Color.FromArgb("#E6E6E6"));

        return credit;
    }

    /// <summary>A small card over the map, out of the way of the gestures.</summary>
    private View BuildThemeToggle()
    {
        var toggle = new Switch { IsToggled = _dark, VerticalOptions = LayoutOptions.Center };
        toggle.Toggled += async (_, e) =>
        {
            if (e.Value == _dark) return;
            _dark = e.Value;

            // The camera is not touched: the style is what changes, so the view holds
            // its place, its scale and its tilt across the swap. SetStyleAsync redraws
            // the map itself, so no RefreshAsync follows it.
            try
            {
                await _basemap.SetStyleAsync(StyleFor(_dark));
            }
            catch (Exception)
            {
                // The style could not be loaded; the map keeps the theme it had.
            }
        };

        var card = new HorizontalStackLayout
        {
            Spacing = 8,
            Padding = new Thickness(12, 6),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(16, 0, 0, 12),
            Children =
            {
                new Label { Text = "Dark theme", FontSize = 13, VerticalOptions = LayoutOptions.Center },
                toggle,
            },
        };

        // Readable in both themes: the card sits on whatever the map is drawing.
        card.SetAppThemeColor(VisualElement.BackgroundColorProperty, Color.FromArgb("#F2FFFFFF"), Color.FromArgb("#F2202124"));
        ((Label)card.Children[0]).SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#1F2328"), Color.FromArgb("#E6E6E6"));

        return card;
    }
}
