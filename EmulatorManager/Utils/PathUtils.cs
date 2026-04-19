using System.Diagnostics;

namespace EmulatorManager.Utils;

/// <summary>
/// Utility class for path operations
/// </summary>
public static class PathUtils
{
    /// <summary>
    /// Expand path with ~ for home directory
    /// </summary>
    public static string ExpandPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return path;
            
        if (path.StartsWith("~"))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, path.Substring(1).TrimStart('/', '\\'));
        }
        return path;
    }
    
    /// <summary>
    /// Get the most recently modified file matching a pattern in a directory
    /// </summary>
    public static FileInfo? GetLatestFile(string directoryPath, string searchPattern)
    {
        if (!Directory.Exists(directoryPath))
            return null;

        return Directory.GetFiles(directoryPath, searchPattern)
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.CreationTime)
            .FirstOrDefault();
    }

    /// <summary>
    /// Get the most recently added subdirectory matching a pattern in a directory.
    /// Uses Spotlight kMDItemDateAdded (Finder "Date Added") on macOS, falls back to CreationTime.
    /// </summary>
    public static DirectoryInfo? GetLatestDirectory(string directoryPath, string searchPattern)
    {
        if (!Directory.Exists(directoryPath))
            return null;

        var dirs = Directory.GetDirectories(directoryPath, searchPattern)
            .Select(d => new DirectoryInfo(d))
            .ToList();

        if (dirs.Count == 0) return null;

        var dateAdded = GetSpotlightDateAdded(dirs.Select(d => d.FullName).ToList());

        return dirs.OrderByDescending(d =>
                dateAdded.TryGetValue(d.FullName, out var dt) ? dt : d.CreationTime)
            .FirstOrDefault();
    }

    /// <summary>
    /// Reads kMDItemDateAdded for a batch of paths via a single mdls call.
    /// Returns a dictionary of path → local DateTime. Missing entries fall back to caller.
    /// </summary>
    private static Dictionary<string, DateTime> GetSpotlightDateAdded(IReadOnlyList<string> paths)
    {
        var result = new Dictionary<string, DateTime>();
        if (paths.Count == 0) return result;

        try
        {
            var args = "-name kMDItemDateAdded " + string.Join(" ", paths.Select(p => $"\"{p}\""));
            var psi = new ProcessStartInfo
            {
                FileName = "mdls",
                Arguments = args,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(psi);
            if (process == null) return result;

            var lines = process.StandardOutput.ReadToEnd()
                .Split('\n', StringSplitOptions.RemoveEmptyEntries);
            process.WaitForExit();

            // mdls outputs one "kMDItemDateAdded = <value>" line per path, in input order
            for (int i = 0; i < lines.Length && i < paths.Count; i++)
            {
                var eq = lines[i].IndexOf('=');
                if (eq < 0) continue;
                var dateStr = lines[i][(eq + 1)..].Trim();
                if (dateStr == "(null)") continue;
                if (DateTimeOffset.TryParse(dateStr, out var dto))
                    result[paths[i]] = dto.LocalDateTime;
            }
        }
        catch { /* fall back to CreationTime */ }

        return result;
    }
}
