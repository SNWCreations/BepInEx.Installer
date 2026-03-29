using Semver;
using System.Diagnostics;
using System.Reflection.PortableExecutable;

namespace BepInEx.Installer;

public class BepInExVersion
{
    public string? DownloadUrlMonoWin { get; init; }
    public string? DownloadUrlMonoWinX86 { get; init; }
    public string? DownloadUrlMonoLinux { get; init; }
    public string? DownloadUrlMonoLinuxX86 { get; init; }
    public string? DownloadUrlMonoMacOS { get; init; }
    public string? DownloadUrlIL2CPPWin { get; init; }
    public string? DownloadUrlIL2CPPWinX86 { get; init; }
    public string? DownloadUrlIL2CPPLinux { get; init; }
    public string? DownloadUrlIL2CPPMacOS { get; init; }
    public required SemVersion Version { get; init; }
    public bool IsLocalPath { get; init; }
    public bool IsBleeding { get; init; }

    public string? GetDownloadUrl(Architecture arch, GameType gameType)
    {
        return (arch, gameType) switch
        {
            (Architecture.WindowsX64, GameType.IL2CPP) => DownloadUrlIL2CPPWin,
            (Architecture.WindowsX86, GameType.IL2CPP) => DownloadUrlIL2CPPWinX86,
            (Architecture.LinuxX64, GameType.IL2CPP) => DownloadUrlIL2CPPLinux,
            (Architecture.MacOSX64 or Architecture.MacOSArm64, GameType.IL2CPP) => DownloadUrlIL2CPPMacOS,
            (Architecture.WindowsX64, GameType.Mono or GameType.Unknown) => DownloadUrlMonoWin,
            (Architecture.WindowsX86, GameType.Mono or GameType.Unknown) => DownloadUrlMonoWinX86,
            (Architecture.LinuxX64, GameType.Mono or GameType.Unknown) => DownloadUrlMonoLinux,
            (Architecture.LinuxX86, GameType.Mono or GameType.Unknown) => DownloadUrlMonoLinuxX86,
            (Architecture.MacOSX64 or Architecture.MacOSArm64, GameType.Mono or GameType.Unknown) => DownloadUrlMonoMacOS,
            _ => null
        };
    }

    public static SemVersion? GetBepInExVersion(string gameDir, out Architecture architecture, out string? errorMessage)
    {
        architecture = Architecture.Unknown;
        errorMessage = null;

        var bepInExDir = Path.Combine(gameDir, "BepInEx");
        if (!Directory.Exists(bepInExDir))
            return null;

        var coreDir = Path.Combine(bepInExDir, "core");
        if (!Directory.Exists(coreDir))
            return null;

        // BepInEx 6.x: BepInEx.Core.dll; BepInEx 5.x: BepInEx.dll
        var assemblyPath = Path.Combine(coreDir, "BepInEx.Core.dll");
        if (!File.Exists(assemblyPath))
        {
            assemblyPath = Path.Combine(coreDir, "BepInEx.dll");
            if (!File.Exists(assemblyPath))
                return null;
        }

        SemVersion? version;
        try
        {
            ReadVersionInfo(assemblyPath, out Version? fileVersion);
            if (fileVersion == null)
                return null;
            version = SemVersion.ParsedFrom(fileVersion.Major, fileVersion.Minor, fileVersion.Build,
                fileVersion.Revision <= 0 ? string.Empty : $"be.{fileVersion.Revision}");
        }
        catch (Exception ex)
        {
            errorMessage = ex.ToString();
            return null;
        }
        if (version == null)
            return null;

        // Detect architecture from proxy DLL
        var proxyName = BepInExManager.proxyNames.FirstOrDefault(x => File.Exists(Path.Combine(gameDir, x)));
        if (proxyName != null)
        {
            string proxyPath = Path.Combine(gameDir, proxyName);
            try
            {
                ReadArchitecture(proxyPath, out architecture);
            }
            catch (Exception ex)
            {
                architecture = Architecture.Unknown;
                errorMessage = ex.ToString();
                return null;
            }
        }

        // If no proxy found, check for doorstop_config.ini as installation marker
        if (architecture == Architecture.Unknown && !File.Exists(Path.Combine(gameDir, "doorstop_config.ini")))
            return null;

        return version;
    }

    public override string ToString()
    {
        var name = Version.ToString();
        if (IsLocalPath)
            name += " (Local Build)";

        return name;
    }

    private static void ReadVersionInfo(string filePath, out Version? version)
    {
        var fileVersionRaw = FileVersionInfo.GetVersionInfo(filePath).FileVersion!;
        version = System.Version.Parse(fileVersionRaw);
    }

    public static Architecture ReadFromPE(string filePath)
    {
        using var fs = File.OpenRead(filePath);
        var pe = new PEReader(fs);
        Architecture architecture = pe.PEHeaders.CoffHeader.Machine switch
        {
            Machine.I386 => Architecture.WindowsX86,
            Machine.Amd64 => Architecture.WindowsX64,
            _ => Architecture.Unknown
        };
        pe.Dispose();
        fs.Dispose();
        return architecture;
    }

    private static void ReadArchitecture(string filePath, out Architecture architecture)
    {
        string proxyExt = Path.GetExtension(filePath);

        bool isSO = proxyExt == ".so";
        if (isSO)
        {
            architecture = Architecture.LinuxX64;
            return;
        }

        bool isDylib = proxyExt == ".dylib";
        if (isDylib)
        {
            architecture = Architecture.MacOSX64;
            return;
        }

        architecture = ReadFromPE(filePath);
    }
}
