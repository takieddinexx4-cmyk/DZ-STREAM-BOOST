using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Services;

/// <summary>
/// winget app catalog for gaming/streaming. IDs are the official winget package IDs
/// (source: winget). Installs are silent with agreements accepted, output shown honestly.
/// </summary>
public sealed class AppInstallService : IAppInstallService
{
    public IReadOnlyList<AppPackage> Catalog { get; } = new[]
    {
        new AppPackage("obs", "OBS Studio", "OBSProject.OBSStudio", "Streaming", "Free streaming/recording studio."),
        new AppPackage("discord", "Discord", "Discord.Discord", "Streaming", "Voice and community chat."),
        new AppPackage("steam", "Steam", "Valve.Steam", "Gaming", "Steam game library."),
        new AppPackage("epic", "Epic Games Launcher", "EpicGames.EpicGamesLauncher", "Gaming", "Epic Games store/launcher."),
        new AppPackage("gog", "GOG Galaxy", "GOG.Galaxy", "Gaming", "GOG library launcher."),
        new AppPackage("ea", "EA App", "ElectronicArts.EADesktop", "Gaming", "EA games launcher."),
        new AppPackage("ubisoft", "Ubisoft Connect", "Ubisoft.Connect", "Gaming", "Ubisoft games launcher."),
        new AppPackage("battlenet", "Battle.net", "Blizzard.BattleNet", "Gaming", "Blizzard games launcher."),
        new AppPackage("vlc", "VLC", "VideoLAN.VLC", "Media", "Media player."),
        new AppPackage("7zip", "7-Zip", "7zip.7zip", "Tools", "File archiver."),
        new AppPackage("chrome", "Google Chrome", "Google.Chrome", "Browser", "Chrome browser."),
        new AppPackage("firefox", "Mozilla Firefox", "Mozilla.Firefox", "Browser", "Firefox browser."),
        new AppPackage("brave", "Brave", "Brave.Brave", "Browser", "Brave browser."),
        new AppPackage("vscode", "Visual Studio Code", "Microsoft.VisualStudioCode", "Tools", "Code editor."),
        new AppPackage("notepadpp", "Notepad++", "Notepad++.Notepad++", "Tools", "Text editor."),
        new AppPackage("git", "Git", "Git.Git", "Tools", "Version control."),
        new AppPackage("hwmonitor", "HWMonitor", "CPUID.HWMonitor", "Monitoring", "Hardware sensors monitor."),
        new AppPackage("gpuz", "GPU-Z", "TechPowerUp.GPU-Z", "Monitoring", "GPU information tool."),
        new AppPackage("msi-afterburner", "MSI Afterburner", "Guru3D.Afterburner", "Monitoring", "GPU tuning/monitoring."),
        new AppPackage("teamspeak", "TeamSpeak", "TeamSpeakSystems.TeamSpeakClient", "Streaming", "Voice chat client."),
        new AppPackage("spotify", "Spotify", "Spotify.Spotify", "Media", "Music streaming."),
        new AppPackage("telegram", "Telegram Desktop", "Telegram.TelegramDesktop", "Chat", "Telegram messenger."),
        new AppPackage("whatsapp", "WhatsApp", "WhatsApp.WhatsApp", "Chat", "WhatsApp desktop."),
        new AppPackage("powertoys", "Microsoft PowerToys", "Microsoft.PowerToys", "Tools", "Windows power-user utilities."),
        new AppPackage("sharex", "ShareX", "ShareX.ShareX", "Streaming", "Screenshots and screen capture."),
        new AppPackage("handbrake", "HandBrake", "HandBrake.HandBrake", "Media", "Video transcoder."),
    };

    public async Task<bool> IsWingetAvailableAsync()
    {
        var r = await ProcessRunner.RunAsync("winget.exe", new[] { "--version" },
            TimeSpan.FromSeconds(20)).ConfigureAwait(false);
        return r.Success;
    }

    public async Task<string> InstallAsync(AppPackage app, IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        if (!await IsWingetAvailableAsync().ConfigureAwait(false))
            return "winget is not available on this system. Install 'App Installer' from the Microsoft Store, then retry.";
        progress?.Report($"Installing {app.Name} ({app.WingetId}) via winget…");
        var r = await ProcessRunner.RunAsync("winget.exe",
            new[] { "install", "--id", app.WingetId, "-e", "--silent",
                    "--accept-package-agreements", "--accept-source-agreements" },
            TimeSpan.FromMinutes(30), progress, ct).ConfigureAwait(false);
        AppLog.Info($"winget install {app.WingetId}: exit {r.ExitCode}");
        return r.Success
            ? $"{app.Name} installed successfully.\n{r.Combined}"
            : $"winget install {app.WingetId} finished with exit code {r.ExitCode} " +
              "(already installed or an error — see output):\n{r.Combined}";
    }

    public async Task<string> UpgradeAllAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        if (!await IsWingetAvailableAsync().ConfigureAwait(false))
            return "winget is not available on this system. Install 'App Installer' from the Microsoft Store, then retry.";
        progress?.Report("Upgrading all winget packages…");
        var r = await ProcessRunner.RunAsync("winget.exe",
            new[] { "upgrade", "--all", "--silent",
                    "--accept-package-agreements", "--accept-source-agreements" },
            TimeSpan.FromMinutes(60), progress, ct).ConfigureAwait(false);
        AppLog.Info($"winget upgrade --all: exit {r.ExitCode}");
        return $"winget upgrade finished with exit code {r.ExitCode}:\n{r.Combined}";
    }
}
