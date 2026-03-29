using Semver;
using System.Diagnostics;
using System.Reflection.PortableExecutable;
using ELF = ELFSharp.ELF;
using MachO = ELFSharp.MachO;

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
        try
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
        catch { }
        return Architecture.Unknown;
    }

    public static Architecture ReadFromELF(string filePath)
    {
        try
        {
            return ELF.ELFReader.CheckELFType(filePath) switch
            {
                ELF.Class.Bit32 => Architecture.LinuxX86,
                ELF.Class.Bit64 => Architecture.LinuxX64,
                _ => Architecture.Unknown,
            };
        }
        catch { }
        return Architecture.Unknown;
    }

    public static Architecture ReadFromMachO(string filePath)
    {
        try
        {
            using var fs = File.OpenRead(filePath);
            return MachO.MachOReader.TryLoadFat(fs, true, out var machOs) switch
            {
                MachO.MachOResult.OK => machOs[0].Machine switch
                {
                    MachO.Machine.X86_64 => Architecture.MacOSX64,
                    MachO.Machine.Arm64 => Architecture.MacOSArm64,
                    _ => Architecture.Unknown
                },
                MachO.MachOResult.FatMachO =>
                    machOs.Any(x => x.Machine == MachO.Machine.X86_64)
                        ? Architecture.MacOSX64
                        : machOs.Any(x => x.Machine == MachO.Machine.Arm64)
                            ? Architecture.MacOSArm64
                            : Architecture.Unknown,
                _ => Architecture.Unknown
            };
        }
        catch { }
        return Architecture.Unknown;
    }

    private static void ReadArchitecture(string filePath, out Architecture architecture)
    {
        architecture = Path.GetExtension(filePath) switch
        {
            ".so" => ReadFromELF(filePath),
            ".dylib" => ReadFromMachO(filePath),
            _ => ReadFromPE(filePath)
        };
    }
}
