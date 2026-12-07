using System;
using System.IO;
using QingMonitor;

internal static class RuntimeDataRetentionChecks {
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static string ReadDataDirectory() { return Settings.DataDirectory; }

    static void Check(bool condition, string message) {
        if (!condition) throw new Exception(message);
        Console.WriteLine("PASS " + message);
    }

    static int Main(string[] args) {
        string root = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(root);
        DateTimeOffset now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        string settings = Path.Combine(root, "settings.json");
        File.WriteAllText(settings, "persistent settings");
        File.SetLastWriteTimeUtc(settings, now.AddDays(-30).UtcDateTime);
        string log = Path.Combine(root, "errors.log");
        string recent = now.AddHours(-1).ToString("O") + " recent exception";
        string boundary = now.AddDays(-7).ToString("O") + " boundary";
        File.WriteAllLines(log, new[] {
            now.AddDays(-8).ToString("O") + " old exception", "   old stack trace",
            boundary, recent, "   recent stack trace"
        });
        string windowLog = Path.Combine(root, "window-events.log");
        File.WriteAllText(windowLog, now.AddDays(-9).ToString("O") + " old event");
        string inventory = Path.Combine(root, "主板传感器清单.txt");
        File.WriteAllText(inventory, "old inventory");
        File.SetLastWriteTimeUtc(inventory, now.AddDays(-8).UtcDateTime);
        string temporary = settings + ".tmp-orphan";
        File.WriteAllText(temporary, "old partial save");
        File.SetLastWriteTimeUtc(temporary, now.AddDays(-8).UtcDateTime);
        string unrelated = Path.Combine(root, "my-notes.txt");
        File.WriteAllText(unrelated, "user file");
        File.SetLastWriteTimeUtc(unrelated, now.AddDays(-30).UtcDateTime);

        RuntimeDataRetention.Clean(root, now);
        Check(File.ReadAllText(settings) == "persistent settings", "persistent settings preserved");
        string content = File.ReadAllText(log);
        Check(!content.Contains("old exception") && !content.Contains("old stack"), "expired exception and stack removed");
        Check(content.Contains(boundary) && content.Contains(recent) && content.Contains("recent stack"), "seven-day boundary and recent multiline records retained");
        Check(!File.Exists(windowLog), "fully expired log removed despite recent file timestamp");
        Check(!File.Exists(inventory) && !File.Exists(temporary), "expired diagnostics and partial settings removed");
        Check(File.Exists(unrelated), "unrelated user file preserved");
        RuntimeDataRetention.Clean(root, now);
        Check(File.ReadAllText(log) == content, "repeated cleanup preserves retained records");
        using (File.Open(log, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
            RuntimeDataRetention.Clean(root, now.AddDays(20));
        }
        Check(File.Exists(log), "locked log skipped without breaking application");
        File.WriteAllText(inventory, "recent inventory");
        File.SetLastWriteTimeUtc(inventory, now.UtcDateTime);
        RuntimeDataRetention.Clean(root, now);
        Check(File.Exists(inventory), "recent sensor inventory retained");

        string marker = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "QingMonitor.data-path");
        string original = File.Exists(marker) ? File.ReadAllText(marker) : null;
        string workingDirectory = Environment.CurrentDirectory;
        try {
            File.WriteAllText(marker, "relative-runtime");
            Environment.CurrentDirectory = root;
            Check(ReadDataDirectory() == Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "relative-runtime"),
                "relative data marker resolves against application directory");
        }
        finally {
            Environment.CurrentDirectory = workingDirectory;
            if (original == null) File.Delete(marker);
            else File.WriteAllText(marker, original);
        }
        return 0;
    }
}
