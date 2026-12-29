using System.Net.Http;
using YuzerAda.App.Services;
using YuzerAda.App.Widgets;
using YuzerAda.Core.Island;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Island;

/// <summary>Ada sekmelerinin kullandığı ortak servisler.</summary>
public sealed record IslandContext(AppSettings Settings, Action Save, IslandState State, CountdownTimer Timer, Pomodoro Pomodoro,
    MediaService Media, VolumeService Volume, NotificationService Notifications, ClipboardService Clipboard, WidgetManager Widgets,
    ServerWatch Servers, ExpiryWatch Expiry, WindowsWatch Windows, CalendarWatch Calendar, HealthWatch Health,
    VolumeService Microphone, PrivacyWatch Privacy, BrightnessService Brightness, HttpClient Http)
{
    public AppLinks Links { get; } = new();
}

/// <summary>Sekmelerden uygulamanın eylemlerine geri bağ; AppCommands adadan sonra kurulduğu için sonradan doldurulur.</summary>
public sealed class AppLinks
{
    public Action<string> Run { get; set; } = _ => { };

    public Func<string, string> HotkeyText { get; set; } = _ => "";
}

/// <summary>İçine yazı yazılabilen sekme. Ada normalde klavyeyi almaz; sekme isteyince alır.</summary>
public interface ITypingTab
{
    event Action? TypingRequested;

    /// <summary>Yazı kutusu ortadan kalktı; ada klavyeyi geri vermeli.</summary>
    event Action? TypingEnded;
}

/// <summary>Yüksekliği içeriğine göre değişen sekme.</summary>
public interface ISizedTab
{
    double IslandHeight { get; }

    /// <summary>Yükseklik değişti; ada yeniden boyutlanmalı.</summary>
    event Action? IslandHeightChanged;
}

public interface IIslandTab
{
    /// <summary>Sekme görünürken saniyede birkaç kez çağrılır.</summary>
    void Refresh();
}
