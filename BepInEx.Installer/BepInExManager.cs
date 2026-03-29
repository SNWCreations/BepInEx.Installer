using Semver;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

#if WINDOWS
using System.Diagnostics;
#endif

namespace BepInEx.Installer;

internal static partial class BepInExManager
{
    private static bool inited;
    internal static readonly string[] proxyNames =
    [
        "winhttp.dll",
        "libdoorstop.so",
        "libdoorstop.dylib",
    ];

    internal static readonly string[] extraFiles =
    [
        "doorstop_config.ini",
        ".doorstop_version",
        "changelog.txt",
        "run_bepinex.sh",
    ];

    private static BepInExVersion? localBuild;
    public static List<BepInExVersion> Versions { get; } = [];

    static BepInExManager()
    {
        Program.Exiting += HandleExit;
    }

    private static void HandleExit()
    {
        if (Directory.Exists(Config.LocalZipCache))
        {
            try
            {
                Directory.Delete(Config.LocalZipCache, true);
            }
            catch { }
        }
    }

    public static async Task<bool> Init()
    {
        if (inited)
            return true;

        inited = await RefreshVersions();
        return inited;
    }

    private static Task<bool> RefreshVersions()
    {
        Versions.Clear();

        if (localBuild != null)
            Versions.Add(localBuild);

        return GetVersionsAsync(Versions);
    }

    private static async Task<bool> GetVersionsAsync(List<BepInExVersion> versions)
    {
        bool gotStable = await FetchStableVersions(versions);
        bool gotBE = await FetchBEVersions(versions);
        return gotStable || gotBE;
    }

    /// <summary>
    /// Fetch stable releases from GitHub Releases API (BepInEx 5.x).
    /// </summary>
    private static async Task<bool> FetchStableVersions(List<BepInExVersion> versions)
    {
        HttpResponseMessage resp;
        try
        {
            resp = await InstallerUtils.Http.GetAsync(Config.BepInExReleasesApi).ConfigureAwait(false);
        }
        catch
        {
            return false;
        }

        if (!resp.IsSuccessStatusCode)
            return false;

        var relStr = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
        var releasesJson = JsonNode.Parse(relStr)!.AsArray();

        foreach (var release in releasesJson)
        {
            if (release!["prerelease"]?.GetValue<bool>() == true)
                continue;

            var tagName = release["tag_name"]!.ToString();
            if (tagName.StartsWith("v"))
                tagName = tagName[1..];

            // BepInEx 5.x uses 4-part versions (e.g. 5.4.23.5), convert to semver
            if (!SemVersion.TryParse(tagName, SemVersionStyles.Any, out var relVersion))
            {
                // Try parsing as System.Version and convert
                if (System.Version.TryParse(tagName, out var sysVer))
                    relVersion = SemVersion.ParsedFrom(sysVer.Major, sysVer.Minor, sysVer.Build,
                        sysVer.Revision > 0 ? sysVer.Revision.ToString() : string.Empty);
                else
                    continue;
            }

            var assets = release["assets"]!.AsArray();
            string? FindAssetUrl(string nameContains) =>
                assets.FirstOrDefault(x => x?["name"]?.ToString().Contains(nameContains) == true)?["browser_download_url"]?.ToString();

            // BepInEx 5.x asset naming: BepInEx_{platform}_{arch}_{version}.zip
            var version = new BepInExVersion
            {
                Version = relVersion,
                DownloadUrlMonoWin = FindAssetUrl("win_x64"),
                DownloadUrlMonoWinX86 = FindAssetUrl("win_x86"),
                DownloadUrlMonoLinux = FindAssetUrl("linux_x64"),
                DownloadUrlMonoLinuxX86 = FindAssetUrl("linux_x86"),
                DownloadUrlMonoMacOS = FindAssetUrl("macos_universal") ?? FindAssetUrl("macos_x64"),
                IsBleeding = false
            };

            if (version.DownloadUrlMonoWin == null && version.DownloadUrlMonoWinX86 == null && version.DownloadUrlMonoLinux == null)
                continue;

            versions.Add(version);
        }

        return true;
    }

    /// <summary>
    /// Fetch bleeding-edge builds by scraping builds.bepinex.dev HTML.
    /// </summary>
    private static async Task<bool> FetchBEVersions(List<BepInExVersion> versions)
    {
        string html;
        try
        {
            var resp = await InstallerUtils.Http.GetAsync(Config.BepInExBEBuildsUrl).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return false;
            html = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
        }
        catch
        {
            return false;
        }

        // Parse artifact links: href="...BepInEx-Unity.{type}-{platform}-{arch}-{version}.zip"
        var linkRegex = ArtifactLinkRegex();
        var matches = linkRegex.Matches(html);

        // Group by build number
        var builds = new Dictionary<string, Dictionary<string, string>>();
        foreach (Match match in matches)
        {
            var url = match.Groups["url"].Value.Replace("&amp;", "&");
            var fileName = Uri.UnescapeDataString(match.Groups["filename"].Value);

            // Extract build number from URL path: /projects/bepinex_be/{buildNum}/...
            var buildNumMatch = BuildNumberRegex().Match(url);
            if (!buildNumMatch.Success)
                continue;
            var buildNum = buildNumMatch.Groups[1].Value;

            if (!builds.TryGetValue(buildNum, out var artifacts))
            {
                artifacts = [];
                builds[buildNum] = artifacts;
            }
            artifacts[fileName] = url;
        }

        foreach (var (buildNum, artifacts) in builds.OrderByDescending(x => int.TryParse(x.Key, out var n) ? n : 0))
        {
            // Parse version from any artifact filename
            var anyFile = artifacts.Keys.First();
            var versionMatch = BEVersionRegex().Match(anyFile);
            if (!versionMatch.Success)
                continue;

            var versionStr = versionMatch.Groups[1].Value;
            // Remove commit hash suffix (e.g., "+3fab71a")
            var plusIdx = versionStr.IndexOf('+');
            if (plusIdx >= 0)
                versionStr = versionStr[..plusIdx];

            if (!SemVersion.TryParse(versionStr, SemVersionStyles.Any, out var semVer))
                continue;

            string? FindUrl(string typeKey, string platform, string arch) =>
                artifacts.FirstOrDefault(x => x.Key.Contains(typeKey) && x.Key.Contains(platform) && x.Key.Contains(arch)).Value;

            var version = new BepInExVersion
            {
                Version = semVer,
                DownloadUrlMonoWin = FindUrl("Unity.Mono", "win", "x64"),
                DownloadUrlMonoWinX86 = FindUrl("Unity.Mono", "win", "x86"),
                DownloadUrlMonoLinux = FindUrl("Unity.Mono", "linux", "x64"),
                DownloadUrlMonoLinuxX86 = FindUrl("Unity.Mono", "linux", "x86"),
                DownloadUrlMonoMacOS = FindUrl("Unity.Mono", "macos", "x64"),
                DownloadUrlIL2CPPWin = FindUrl("Unity.IL2CPP", "win", "x64"),
                DownloadUrlIL2CPPWinX86 = FindUrl("Unity.IL2CPP", "win", "x86"),
                DownloadUrlIL2CPPLinux = FindUrl("Unity.IL2CPP", "linux", "x64"),
                DownloadUrlIL2CPPMacOS = FindUrl("Unity.IL2CPP", "macos", "x64"),
                IsBleeding = true
            };

            versions.Add(version);
        }

        return true;
    }

    [GeneratedRegex(@"href=""(?<url>[^""]*?/(?<filename>BepInEx-[^""]+\.zip))""")]
    private static partial Regex ArtifactLinkRegex();

    [GeneratedRegex(@"/projects/bepinex_be/(\d+)/")]
    private static partial Regex BuildNumberRegex();

    [GeneratedRegex(@"(?:x86|x64)-(.+?)\.zip")]
    private static partial Regex BEVersionRegex();

    public static string? Uninstall(string gameDir, bool removeUserFiles)
    {
        if (!Directory.Exists(gameDir))
        {
            return "The provided directory does not exist.";
        }

        // Delete proxy DLLs
        foreach (var proxy in proxyNames)
        {
            var proxyPath = Path.Combine(gameDir, proxy);
            if (!File.Exists(proxyPath))
                continue;

#if WINDOWS
            var versionInf = FileVersionInfo.GetVersionInfo(proxyPath);
            if (versionInf.LegalCopyright != null && versionInf.LegalCopyright.Contains("Microsoft"))
                continue;
#endif

            try
            {
                File.Delete(proxyPath);
            }
            catch
            {
                return "Failed to uninstall BepInEx. Ensure that the game is fully closed before trying again.";
            }
        }

        // Delete extra files (doorstop_config.ini, .doorstop_version, changelog.txt, run_bepinex.sh)
        foreach (var extra in extraFiles)
        {
            var filePath = Path.Combine(gameDir, extra);
            if (!File.Exists(filePath))
                continue;
            try
            {
                File.Delete(filePath);
            }
            catch
            {
                return $"Failed to fully uninstall BepInEx: Failed to remove '{extra}'.";
            }
        }

        var bepInExDir = Path.Combine(gameDir, "BepInEx");
        if (Directory.Exists(bepInExDir))
        {
            // Always remove: core, interop, cache
            foreach (var subDir in new[] { "core", "interop", "cache" })
            {
                var dirPath = Path.Combine(bepInExDir, subDir);
                if (!Directory.Exists(dirPath))
                    continue;
                try
                {
                    Directory.Delete(dirPath, true);
                }
                catch
                {
                    return $"Failed to uninstall BepInEx: Failed to remove the {subDir} folder.";
                }
            }

            // Remove user files if requested: plugins, patchers, config
            if (removeUserFiles)
            {
                foreach (var subDir in new[] { "plugins", "patchers", "config" })
                {
                    var dirPath = Path.Combine(bepInExDir, subDir);
                    if (!Directory.Exists(dirPath))
                        continue;
                    try
                    {
                        Directory.Delete(dirPath, true);
                    }
                    catch
                    {
                        return $"Failed to fully uninstall BepInEx: Failed to remove the {subDir} folder.";
                    }
                }
            }

            // Remove BepInEx dir if empty
            try
            {
                if (Directory.Exists(bepInExDir) && !Directory.EnumerateFileSystemEntries(bepInExDir).Any())
                    Directory.Delete(bepInExDir);
            }
            catch { }
        }

        // Delete dotnet/ directory (IL2CPP CoreCLR runtime)
        var dotnetDir = Path.Combine(gameDir, "dotnet");
        if (Directory.Exists(dotnetDir))
        {
            try
            {
                Directory.Delete(dotnetDir, true);
            }
            catch
            {
                return "Failed to fully uninstall BepInEx: Failed to remove the dotnet folder.";
            }
        }

        return null;
    }

    public static void SetLocalZip(string zipPath, InstallProgressEventHandler? onProgress, InstallFinishedEventHandler? onFinished)
    {
        if (!File.Exists(zipPath))
        {
            onFinished?.Invoke("The selected zip file does not exist.");
            return;
        }

        localBuild = null;
        if (Versions.Count > 0 && Versions[0].IsLocalPath)
            Versions.RemoveAt(0);

        if (Directory.Exists(Config.LocalZipCache))
        {
            try
            {
                Directory.Delete(Config.LocalZipCache, true);
            }
            catch
            {
                onFinished?.Invoke("Failed to remove the previously extracted zip data.");
                return;
            }
        }

        onProgress?.Invoke(0, "Extracting local zip archive");

        using var zipStr = File.OpenRead(zipPath);
        var extRes = InstallerUtils.Extract(zipStr, Config.LocalZipCache, onProgress);
        if (extRes != null)
        {
            onFinished?.Invoke(extRes);
            return;
        }

        var bepVer = BepInExVersion.GetBepInExVersion(Config.LocalZipCache, out _, out _);
        if (bepVer == null)
        {
            onFinished?.Invoke("The selected zip archive does not contain a valid BepInEx build.");
            return;
        }

        var version = new BepInExVersion()
        {
            Version = bepVer,
            IsLocalPath = true
        };

        localBuild = version;
        Versions.Insert(0, version);

        onFinished?.Invoke(null);
    }

    public static async Task InstallAsync(string gameDir, bool removeUserFiles, BepInExVersion version, Architecture arch, GameType gameType, InstallProgressEventHandler? onProgress, InstallFinishedEventHandler? onFinished)
    {
        var downloadUrl = version.IsLocalPath
            ? Config.LocalZipCache
            : version.GetDownloadUrl(arch, gameType);

        if (downloadUrl == null)
        {
            onFinished?.Invoke($"The selected version does not support the selected architecture/game type: {arch} / {gameType}");
            return;
        }

        onProgress?.Invoke(0, "Uninstalling previous versions");

        var unErr = Uninstall(gameDir, removeUserFiles);
        if (unErr != null)
        {
            onFinished?.Invoke(unErr);
            return;
        }

        if (version.IsLocalPath)
        {
            if (!Directory.Exists(downloadUrl))
            {
                onFinished?.Invoke("The selected local build was not found.");
                return;
            }

            onProgress?.Invoke(0, "Copying extracted files");

            foreach (var file in Directory.EnumerateFiles(downloadUrl, "*.*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(downloadUrl, file);
                var dest = Path.Combine(gameDir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(file, dest, true);
            }
        }
        else
        {
            var tasks = 2;
            var currentTask = 0;

            void SetProgress(double progress, string? newStatus = null)
            {
                onProgress?.Invoke(currentTask / (double)tasks + progress / tasks, newStatus);
            }

            SetProgress(0, "Downloading BepInEx " + version);

            using var bufferStr = new MemoryStream();
            var result = await InstallerUtils.DownloadFileAsync(downloadUrl, bufferStr, SetProgress);
            if (result != null)
            {
                onFinished?.Invoke("Failed to download BepInEx: " + result);
                return;
            }
            bufferStr.Seek(0, SeekOrigin.Begin);

            currentTask++;

            SetProgress(0, "Installing " + version);

            var extRes = InstallerUtils.Extract(bufferStr, gameDir, SetProgress);
            if (extRes != null)
            {
                onFinished?.Invoke(extRes);
                return;
            }
        }

        onFinished?.Invoke(null);
    }
}