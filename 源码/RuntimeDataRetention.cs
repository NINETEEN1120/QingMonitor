using System;
using System.Globalization;
using System.IO;

namespace QingMonitor {
    public static class RuntimeDataRetention {
        public static void Clean(string directory, DateTimeOffset now) {
            if (!Directory.Exists(directory)) return;
            DateTimeOffset cutoff = now.AddDays(-7);
            foreach (string name in new[] { "window-events.log", "errors.log" }) {
                try { TrimLog(Path.Combine(directory, name), cutoff); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            try {
                foreach (string path in Directory.GetFiles(directory)) {
                    string name = Path.GetFileName(path);
                    bool temporarySettings = name.StartsWith("settings.json.tmp-", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("settings.json.tmp", StringComparison.OrdinalIgnoreCase);
                    if (name != "主板传感器清单.txt" && !temporarySettings) continue;
                    try {
                        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0
                            && File.GetLastWriteTimeUtc(path) < cutoff.UtcDateTime) File.Delete(path);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void TrimLog(string path, DateTimeOffset cutoff) {
            if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return;
            bool keep = File.GetLastWriteTimeUtc(path) >= cutoff.UtcDateTime;
            bool removed = false;
            string temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try {
                using (var input = new StreamReader(File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)))
                using (var output = new StreamWriter(temporary)) {
                    string line;
                    while ((line = input.ReadLine()) != null) {
                        int separator = line.IndexOf(' ');
                        string timestamp = separator < 0 ? line : line.Substring(0, separator);
                        DateTimeOffset time;
                        if (DateTimeOffset.TryParseExact(timestamp, "O", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out time)) keep = time >= cutoff;
                        if (keep) output.WriteLine(line);
                        else removed = true;
                    }
                }
                if (removed) {
                    if (new FileInfo(temporary).Length == 0) File.Delete(path);
                    else File.Replace(temporary, path, null);
                }
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
