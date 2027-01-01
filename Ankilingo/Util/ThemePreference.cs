using System;
using System.IO;
using Avalonia.Styling;
using NLog;

namespace Ankilingo.Util;

/// <summary>Remembers whether the user picked light or dark mode, in a small file in the app data folder.</summary>
public static class ThemePreference
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private const string FileName = "theme.txt";

    /// <summary>The saved theme, or null when none was saved or the file cannot be read.</summary>
    public static ThemeVariant? Load()
    {
        try
        {
            string path = Path.Combine(PathUtil.GetAppDataPath(), FileName);
            if (!File.Exists(path))
                return null;

            return File.ReadAllText(path).Trim() switch
            {
                "Light" => ThemeVariant.Light,
                "Dark" => ThemeVariant.Dark,
                _ => null
            };
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Theme preference could not be read.");
            return null;
        }
    }

    public static void Save(ThemeVariant theme)
    {
        try
        {
            File.WriteAllText(Path.Combine(PathUtil.GetAppDataPath(), FileName),
                theme == ThemeVariant.Light ? "Light" : "Dark");
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Theme preference could not be saved.");
        }
    }
}
