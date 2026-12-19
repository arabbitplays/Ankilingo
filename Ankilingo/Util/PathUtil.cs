using System;
using System.IO;

namespace Ankilingo.Util;

public class PathUtil
{
    private static readonly string ApplicationName = "Ankilingo";

    public static string GetNewTmpFolderPath()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), ApplicationName, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        return tempDir;
    }
    
    public static string GetAppDataPath()
    {
        string appDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ApplicationName);
        Directory.CreateDirectory(appDir);
        return appDir;
    }
}