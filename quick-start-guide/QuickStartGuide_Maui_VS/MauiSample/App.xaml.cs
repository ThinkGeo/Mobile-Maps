using System.Reflection;

namespace MauiSample
{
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

        // async void: a copy that fails should stop the app where it can be seen, not vanish
        // with an unobserved task.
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
}
