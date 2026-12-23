using System.IO;
using Microsoft.Win32;
using PcPanel.Core;

namespace PcPanel;

/// <summary>Files of the panel in %LOCALAPPDATA%\PcPanel: settings and a small log.</summary>
internal static class Store
{
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PcPanel");
    private static readonly string SettingsFile = Path.Combine(Folder, "settings.json"), LogFile = Path.Combine(Folder, "panel.log"), EnergyFile = Path.Combine(Folder, "energy.json");
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "PcPanel";

    /// <summary>No settings yet: the first start on this account.</summary>
    public static bool IsNew => !File.Exists(SettingsFile);

    /// <summary>
    /// Until 0.5.2 the program was in a folder of the person. The installed panel in Program Files replaces it and removes the
    /// old files here, because the setup program may run as another administrator.
    /// </summary>
    public static void RemoveOldCopy()
    {
        string old = Path.Combine(Folder, "app"), programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + Path.DirectorySeparatorChar;
        if (!AppContext.BaseDirectory.StartsWith(programs, StringComparison.OrdinalIgnoreCase) || !File.Exists(Path.Combine(old, "PcPanel.exe"))) return;
        try { Directory.Delete(old, true); Log("removed the older copy of the program in " + old); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log("older copy not removed: " + e.Message); }
    }

    public static Settings Load()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return Settings.FromJson(null);
            string json = File.ReadAllText(SettingsFile);
            Settings s = Settings.FromJson(json);
            // Versions up to 0.6.0 cannot read what this one saves: their file stays beside it for a way back.
            if (Settings.IsOlder(json) && !File.Exists(SettingsFile + ".before-0.7"))
            {
                try { File.Copy(SettingsFile, SettingsFile + ".before-0.7"); Log("settings carried over to the new look, the old file is kept"); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log("settings carried over to the new look, the old file could not be kept: " + e.Message); }
            }
            // Keep a damaged file for a look instead of silently replacing it.
            if (!IsJson(json)) { File.Copy(SettingsFile, SettingsFile + ".damaged", true); Log("settings file was damaged, defaults used"); }
            return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log("settings not readable: " + e.Message); return Settings.FromJson(null); }
    }

    private static bool IsJson(string text)
    {
        try { using var _ = System.Text.Json.JsonDocument.Parse(text); return true; }
        catch (System.Text.Json.JsonException) { return false; }
    }

    public static bool Save(Settings s) => Write(SettingsFile, s.ToJson());

    public static EnergyDay LoadEnergy()
    {
        try { return EnergyDay.FromJson(File.Exists(EnergyFile) ? File.ReadAllText(EnergyFile) : null); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new EnergyDay(); }
    }

    public static bool SaveEnergy(EnergyDay day) => Write(EnergyFile, day.ToJson());

    private static bool Write(string file, string text)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            // Write beside and swap: a power cut never leaves half a file.
            File.WriteAllText(file + ".new", text);
            File.Move(file + ".new", file, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log($"{Path.GetFileName(file)} not saved: {e.Message}"); return false; }
    }

    /// <summary>The last lines since the start, for the diagnostics. Of an error only its first line.</summary>
    public static IReadOnlyList<string> LastLines(int most)
    {
        try
        {
            if (!File.Exists(LogFile)) return [];
            string[] lines = [.. File.ReadAllLines(LogFile).Where(l => l.Length > 19 && char.IsDigit(l[0]) && l[4] == '-' && l[13] == ':')];
            int start = Array.FindLastIndex(lines, l => l.Contains(" start ", StringComparison.Ordinal) && l.Contains("Windows", StringComparison.Ordinal));
            return [.. lines.Skip(Math.Max(0, start)).TakeLast(most)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    public static void Log(string text)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            if (File.Exists(LogFile) && new FileInfo(LogFile).Length > 512 * 1024) File.Move(LogFile, LogFile + ".old", true);
            File.AppendAllText(LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static void ApplyStart(bool withWindows)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
            string command = $"\"{Environment.ProcessPath}\"";
            if (withWindows) { if (key.GetValue(RunName) as string != command) key.SetValue(RunName, command); }
            else key.DeleteValue(RunName, false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Log("start with Windows not changed: " + e.Message); }
    }
}
