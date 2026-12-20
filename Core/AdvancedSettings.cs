using System;

namespace EtsBot;

/// <summary>Дополнительные настройки ETS2, независимые от учётных данных.</summary>
public sealed class AdvancedSettings
{
    public bool TelemetryEnabled { get; set; }
    public string TelemetryUrl { get; set; } = "http://localhost:25555/api/ets2/telemetry";
    public bool GuardGamePause { get; set; } = true;
    public bool RequireTelemetry { get; set; }
    public double MaxActionSpeed { get; set; }
    public string Mode { get; set; } = "Обычный";
    public bool InfoCommands { get; set; } = true;
    public bool ChatTasks { get; set; }
    public bool GameAnnouncements { get; set; }
    public string Theme { get; set; } = "Тёмная";
    public string ThemeAccent { get; set; } = "#7C5CFF";
    public string OverlayAccent { get; set; } = "#7C5CFF";
    public string OverlayBackground { get; set; } = "#151721";
    public string OverlayText { get; set; } = "#FFFFFF";
    public string OverlayFont { get; set; } = "Segoe UI";
    public int OverlayFontSize { get; set; } = 18;
    public int OverlayOpacity { get; set; } = 90;
    public int OverlayWidth { get; set; } = 540;
    public bool OverlayAnimation { get; set; } = true;
    public bool CustomizeExistingOverlays { get; set; }
    public string SoundFile { get; set; } = "";
    public int SoundVolume { get; set; } = 50;
    public bool PlayGameSound { get; set; }
    public string PauseHotkey { get; set; } = "Ctrl+Alt+P";
    public string StartHotkey { get; set; } = "Ctrl+Alt+S";
    public string ModeHotkey { get; set; } = "";
    public string UpdateRepository { get; set; } = "";
    public bool CheckUpdatesOnLaunch { get; set; }
}
