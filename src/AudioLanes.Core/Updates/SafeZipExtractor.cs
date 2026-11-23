using System.IO.Compression;

namespace AudioLanes.Core.Updates;

/// <summary>Extracts a package defensively: no path traversal (zip slip), no absolute paths, bounded size and entry count.</summary>
public static class SafeZipExtractor
{
    public static void Extract(string zipPath, string destination, long maxTotalBytes, int maxEntries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(zipPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);

        var root = Path.GetFullPath(destination);
        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);

        using var archive = ZipFile.OpenRead(zipPath);
        if (archive.Entries.Count > maxEntries)
        {
            throw new UpdateException(UpdateError.PackageInvalid, "Package has too many entries.");
        }

        long total = 0;
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            if (name.Length == 0 || name.StartsWith('/') || name.Contains(':', StringComparison.Ordinal) || name.Split('/').Contains(".."))
            {
                throw new UpdateException(UpdateError.PackageInvalid, "Package contains an unsafe path.");
            }

            var target = Path.GetFullPath(Path.Combine(root, name));
            if (!target.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            {
                throw new UpdateException(UpdateError.PackageInvalid, "Package contains an unsafe path.");
            }

            if (name.EndsWith('/'))
            {
                Directory.CreateDirectory(target);
                continue;
            }

            total += entry.Length;
            if (entry.Length < 0 || total > maxTotalBytes)
            {
                throw new UpdateException(UpdateError.TooLarge, "Package expands beyond the allowed size.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var input = entry.Open();
            using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);

            // Count real bytes too: the declared length in the header can lie.
            var buffer = new byte[81920];
            long written = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                written += read;
                if (written > entry.Length || total - entry.Length + written > maxTotalBytes)
                {
                    throw new UpdateException(UpdateError.TooLarge, "Package entry is larger than declared.");
                }

                output.Write(buffer, 0, read);
            }
        }
    }
}
