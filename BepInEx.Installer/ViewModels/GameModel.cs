using Avalonia.Media.Imaging;
using BepInEx.Installer.GameLaunchers;
using BepInEx.Installer.Views;
using Semver;

namespace BepInEx.Installer.ViewModels;

public class GameModel(string path, string name, Architecture architecture, GameType gameType, GameLauncher? launcher, Bitmap? icon, SemVersion? initialBepInExVersion, bool isProtected) : ViewModelBase
{
    public string Path => path;
    public string Name => name;
    public Architecture Arch => architecture;
    public GameType GameType => gameType;
    public bool IsWindows => ((architecture == Architecture.WindowsX64) || (architecture == Architecture.WindowsX86));
    public bool IsLinux => ((architecture == Architecture.LinuxX64) || (architecture == Architecture.LinuxX86));
    public bool IsMacOS => ((architecture == Architecture.MacOSX64) || (architecture == Architecture.MacOSArm64));
    public GameLauncher? Launcher => launcher;
    public Bitmap? Icon => icon;
    public string? BepInExVersionText => BepInExVersion != null ? 'v' + BepInExVersion.ToString() : null;
    public string BepInExStatusText => BepInExVersion == null ? "Not Installed" : "Installed " + BepInExVersionText;
    public bool BepInExInstalled => BepInExVersion != null;
    public bool IsProtected => isProtected;
    public string Dir { get; } = System.IO.Path.GetDirectoryName(path)!;

    private SemVersion? _bepInExVersion = initialBepInExVersion;
    public SemVersion? BepInExVersion
    {
        get => _bepInExVersion;
        set
        {
            _bepInExVersion = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BepInExVersionText));
            OnPropertyChanged(nameof(BepInExStatusText));
            OnPropertyChanged(nameof(BepInExInstalled));
        }
    }

    /// <summary>
    /// Checks if the game is still valid. Otherwise, automatically removes it from the Games list.
    /// </summary>
    /// <returns>True if the game still exists, otherwise false.</returns>
    public bool Validate(out string? errorMessage)
    {
        errorMessage = null;

        string gameDir = path;
        if (!GameManager.ValidateGame(ref gameDir, out _, out _, out errorMessage)
            || (errorMessage != null))
        {
            GameManager.RemoveGame(this);
            return false;
        }

        var newBepInExVersion = Installer.BepInExVersion.GetBepInExVersion(gameDir, out var arch, out errorMessage);
        if (newBepInExVersion != null && arch != Arch)
            newBepInExVersion = null;

        if (newBepInExVersion == BepInExVersion)
            return true;

        BepInExVersion = newBepInExVersion;
        GameManager.ResortGame(this);

        return true;
    }
}
