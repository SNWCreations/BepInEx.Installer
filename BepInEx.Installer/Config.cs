namespace BepInEx.Installer;

internal static class Config
{
    public static Uri BepInExDocs { get; private set; } = new("https://docs.bepinex.dev");
    public static Uri Discord { get; private set; } = new("https://discord.gg/MpFEDAg");
    public static Uri Github { get; private set; } = new("https://github.com/BepInEx/BepInEx");
    public static string BepInExReleasesApi { get; private set; } = "https://api.github.com/repos/BepInEx/BepInEx/releases";
    public static string BepInExBEBuildsUrl { get; private set; } = "https://builds.bepinex.dev/projects/bepinex_be";
    public static string InstallerLatestReleaseApi { get; private set; } = "https://api.github.com/repos/SNWCreations/BepInEx.Installer/releases/latest";
    public static string CacheDir { get; private set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BepInEx Installer");
    public static string LocalZipCache { get; private set; } = Path.Combine(CacheDir, "Local Build");
    public static string GameListPath { get; private set; } = Path.Combine(CacheDir, "games.txt");

    public static string ProcessPath { get; private set; } =
#if OSX
        Path.GetDirectoryName(Environment.ProcessPath)!;
#else
        Environment.ProcessPath!;
#endif
    public static string ProcessDirectory { get; private set; } = Path.GetDirectoryName(ProcessPath)!;

    public static string[] LoadGameList()
    {
        try
        {
            return !File.Exists(GameListPath) ? [] : File.ReadAllLines(GameListPath);
        }
        catch
        {
            return [];
        }
    }

    public static void SaveGameList(IEnumerable<string> gamePaths)
    {
        try
        {
            if (!Directory.Exists(CacheDir))
                Directory.CreateDirectory(CacheDir);
            File.WriteAllLines(GameListPath, gamePaths);
        }
        catch { }
    }
}
