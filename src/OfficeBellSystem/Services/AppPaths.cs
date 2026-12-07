using System;
using System.IO;

namespace OfficeBellSystem.Services;

public static class AppPaths
{
    public static string BaseDir { get; } = AppContext.BaseDirectory;

    /// <summary>Mode portable: aktif jika ada berkas "portable.flag" di samping OfficeBellSystem.exe.</summary>
    public static bool IsPortable { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.flag"));

    public static string DataDir { get; }
    public static string DbFile { get; }
    public static string SoundsDir { get; }
    public static string BackupDir { get; }
    public static string LogDir { get; }

    static AppPaths()
    {
        DataDir = IsPortable
            ? Path.Combine(BaseDir, "Data")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BELLin");
        DbFile = Path.Combine(DataDir, "bell.db");
        SoundsDir = Path.Combine(DataDir, "Sounds");
        BackupDir = Path.Combine(DataDir, "Backups");
        LogDir = Path.Combine(DataDir, "Logs");
        foreach (var dir in new[] { DataDir, SoundsDir, BackupDir, LogDir })
        {
            try { Directory.CreateDirectory(dir); } catch { /* ditangani saat dipakai */ }
        }
    }

    /// <summary>Mengubah path tersimpan di database menjadi path file sebenarnya.</summary>
    public static string ResolveSoundPath(string stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";
        if (stored.StartsWith("app:", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(BaseDir, stored.Substring(4).Replace('/', Path.DirectorySeparatorChar));
        if (stored.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(DataDir, stored.Substring(5).Replace('/', Path.DirectorySeparatorChar));
        return stored;
    }

    /// <summary>Menyalin file audio pilihan pengguna ke folder data dan mengembalikan path tersimpan ("data:Sounds/...").</summary>
    public static string ImportSoundFile(string sourcePath)
    {
        var ext = Path.GetExtension(sourcePath);
        var baseName = Path.GetFileNameWithoutExtension(sourcePath);
        foreach (var c in Path.GetInvalidFileNameChars()) baseName = baseName.Replace(c, '_');
        var fileName = baseName + ext;
        var target = Path.Combine(SoundsDir, fileName);
        int n = 1;
        while (File.Exists(target))
        {
            fileName = baseName + "_" + n++ + ext;
            target = Path.Combine(SoundsDir, fileName);
        }
        File.Copy(sourcePath, target, false);
        return "data:Sounds/" + fileName;
    }

    public static void WriteCrashLog(string text)
    {
        try
        {
            File.AppendAllText(Path.Combine(LogDir, "crash.log"),
                "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + text + Environment.NewLine + Environment.NewLine);
        }
        catch { /* jangan sampai logging menjatuhkan aplikasi */ }
    }
}
