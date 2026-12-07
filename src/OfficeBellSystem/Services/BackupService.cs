using System;
using System.IO;
using System.IO.Compression;
using Microsoft.Data.Sqlite;
using OfficeBellSystem.Data;

namespace OfficeBellSystem.Services;

/// <summary>Backup/restore konfigurasi: satu file ZIP berisi bell.db + audio kustom.</summary>
public static class BackupService
{
    public static void CreateBackup(Database db, string zipPath)
    {
        var tmp = Path.Combine(Path.GetTempPath(), "obs_backup_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            var dbCopy = Path.Combine(tmp, "bell.db");
            db.BackupTo(dbCopy);

            if (File.Exists(zipPath)) File.Delete(zipPath);
            using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
            zip.CreateEntryFromFile(dbCopy, "bell.db");

            var manifest = zip.CreateEntry("manifest.txt");
            using (var w = new StreamWriter(manifest.Open()))
            {
                w.WriteLine("BELLin backup");
                w.WriteLine("Dibuat: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                w.WriteLine("Komputer: " + Environment.MachineName);
            }

            if (Directory.Exists(AppPaths.SoundsDir))
                foreach (var f in Directory.GetFiles(AppPaths.SoundsDir))
                    zip.CreateEntryFromFile(f, "Sounds/" + Path.GetFileName(f));
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch { }
        }
    }

    /// <summary>Memulihkan konfigurasi dari ZIP. Backup otomatis kondisi saat ini dibuat dulu di folder Backups.</summary>
    public static void Restore(Database db, string zipPath)
    {
        var tmp = Path.Combine(Path.GetTempPath(), "obs_restore_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            ZipFile.ExtractToDirectory(zipPath, tmp);
            var src = Path.Combine(tmp, "bell.db");
            if (!File.Exists(src))
                throw new InvalidDataException("Berkas backup tidak valid: bell.db tidak ditemukan.");

            var cs = new SqliteConnectionStringBuilder { DataSource = src, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
            using (var c = new SqliteConnection(cs))
            {
                c.Open();
                using var cmd = c.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name IN ('Schedules','Settings','Sounds','Holidays')";
                if (Convert.ToInt32(cmd.ExecuteScalar()) < 4)
                    throw new InvalidDataException("Berkas backup tidak valid: struktur database tidak dikenali.");
            }

            try
            {
                CreateBackup(db, Path.Combine(AppPaths.BackupDir, "sebelum-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip"));
            }
            catch { /* backup pengaman gagal tidak boleh menghalangi restore */ }

            var soundsSrc = Path.Combine(tmp, "Sounds");
            if (Directory.Exists(soundsSrc))
            {
                Directory.CreateDirectory(AppPaths.SoundsDir);
                foreach (var f in Directory.GetFiles(soundsSrc))
                    File.Copy(f, Path.Combine(AppPaths.SoundsDir, Path.GetFileName(f)), true);
            }

            File.Copy(src, AppPaths.DbFile, true);
            db.Initialize(); // migrasi skema jika backup berasal dari versi lama
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch { }
        }
    }
}
