namespace SDVGLauncher.Models;

public class AppSettings
{
    public string JavaPath { get; set; } = "";
    public int DefaultRamMb { get; set; } = 4096;
    public int ScreenWidth { get; set; } = 1280;
    public int ScreenHeight { get; set; } = 720;
    public bool FullScreen { get; set; } = false;
    public string JvmArgs { get; set; } = "";
    public string OfflineNick { get; set; } = "Player";
    public bool AutoBackupBeforeLaunch { get; set; } = false;

    // Оверлей SDVG (Right Shift в игре): прицел и меню PvP-настроек
    public int MenuKeyIndex { get; set; }
    public int MenuSection { get; set; }
    public double MenuOffsetX { get; set; }
    public double MenuOffsetY { get; set; }
    public double MenuScroll { get; set; }
    public bool OverlayEnabled { get; set; } = true;
    public bool CrosshairEnabled { get; set; } = true;
    public string CrosshairStyle { get; set; } = "Крест";
    public string CrosshairColor { get; set; } = "#FFFFFF";
    public int CrosshairSize { get; set; } = 10;
    public int CrosshairGap { get; set; } = 4;
    public int CrosshairThickness { get; set; } = 2;
    public bool CrosshairOutline { get; set; } = true;
    public bool CpsHudEnabled { get; set; } = true;
    public bool KeysHudEnabled { get; set; } = true;
    public string OverlayProfileName { get; set; } = "По умолчанию";
    public double CpsHudX { get; set; } = 18;
    public double CpsHudY { get; set; } = 18;
    public double KeysHudX { get; set; } = -18;
    public double KeysHudY { get; set; } = -18;
    public bool NativeGameHudEnabled { get; set; } = true;
    public string NativeHudInstancePath { get; set; } = "";
}
