using System.IO;
using System.Text.Json;

namespace AdbTerminal.Services;

public sealed class AppSettings
{
    public const double SmallUiScale = 0.9;
    public const double SmallFontSize = 13.0;

    public const double DefaultUiScale = 1.0;
    public const double MinUiScale = 0.7;
    public const double MaxUiScale = 1.5;
    public const double UiScaleStep = 0.1;

    public const double DefaultFontSize = 15.0;
    public const double MinFontSize = 10.0;
    public const double MaxFontSize = 26.0;
    public const double FontSizeStep = 1.0;

    public const double LargeUiScale = 1.1;
    public const double LargeFontSize = 18.0;

    public const double DefaultChatOpacity = 0.84;
    public const double MinChatOpacity = 0.35;
    public const double MaxChatOpacity = 1.0;
    public const double ChatOpacityStep = 0.05;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static readonly string[] CandidatePaths =
    {
        Path.Combine(AppContext.BaseDirectory, "settings.json"),
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ADB-Terminal",
            "settings.json")
    };

    public double UiScale { get; set; } = DefaultUiScale;
    public double FontSize { get; set; } = DefaultFontSize;
    public double ChatOpacity { get; set; } = DefaultChatOpacity;
    public bool AlwaysOnTop { get; set; } = true;

    public void ApplyPreset(double uiScale, double fontSize)
    {
        UiScale = uiScale;
        FontSize = fontSize;
        Normalize();
    }

    public bool MatchesPreset(double uiScale, double fontSize) =>
        Math.Abs(UiScale - uiScale) < 0.05 && Math.Abs(FontSize - fontSize) < 0.1;

    public void Normalize()
    {
        UiScale = NormalizeValue(UiScale, DefaultUiScale, MinUiScale, MaxUiScale, 1);
        FontSize = NormalizeValue(FontSize, DefaultFontSize, MinFontSize, MaxFontSize, 1);
        ChatOpacity = NormalizeValue(ChatOpacity, DefaultChatOpacity, MinChatOpacity, MaxChatOpacity, 2);
    }

    public static AppSettings Load()
    {
        foreach (var path in CandidatePaths)
        {
            try
            {
                if (!File.Exists(path)) continue;
                using var stream = File.OpenRead(path);
                var loaded = JsonSerializer.Deserialize<AppSettings>(stream);
                if (loaded is not null)
                {
                    loaded.Normalize();
                    return loaded;
                }
            }
            catch
            {
                // Abaikan file konfigurasi rusak/tidak terbaca dan coba fallback berikutnya
            }
        }

        return new AppSettings();
    }

    public void Save()
    {
        Normalize();
        var payload = JsonSerializer.SerializeToUtf8Bytes(this, JsonOptions);

        foreach (var path in CandidatePaths)
        {
            var tempPath = path + ".tmp";
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                // Tulis ke file sementara lalu rename secara atomik agar konfigurasi tidak korup saat crash
                File.WriteAllBytes(tempPath, payload);
                File.Move(tempPath, path, overwrite: true);
                return;
            }
            catch
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                // Fallback ke %LOCALAPPDATA%\ADB-Terminal jika folder aplikasi read-only
            }
        }
    }

    private static double NormalizeValue(double value, double fallback, double min, double max, int digits) =>
        double.IsFinite(value) ? Math.Round(Math.Clamp(value, min, max), digits) : fallback;
}
