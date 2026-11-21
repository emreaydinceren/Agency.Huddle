using Agency.Huddle.App.FileChanges;

namespace Agency.Huddle.App.References;

/// <summary>
/// The one place that converts a Library file reference between the form a Message stores and the absolute path
/// everything else uses. A file inside the data folder is stored as its path below the data folder with <c>/</c>
/// separators (the form of the seeder's <c>{{lib:...}}</c> token), so copying or moving the data folder leaves the
/// reference valid; a file outside it keeps its absolute path. Reading accepts both forms, so older Messages still resolve.
/// </summary>
internal static class LibraryReferenceKeys
{
    /// <summary>
    /// Converts an absolute path to the form a Message stores.
    /// </summary>
    /// <param name="absolutePath">The absolute path of the Library file.</param>
    /// <param name="dataDir">The data folder.</param>
    /// <returns>The path below the data folder using <c>/</c> when the file is inside it; otherwise <paramref name="absolutePath"/> unchanged.</returns>
    internal static string ToStoredKey(string absolutePath, string dataDir)
    {
        ArgumentException.ThrowIfNullOrEmpty(absolutePath);
        ArgumentException.ThrowIfNullOrEmpty(dataDir);

        if (!Path.IsPathFullyQualified(absolutePath))
        {
            return absolutePath;
        }

        string full = Path.GetFullPath(absolutePath);
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDir));
        int prefixLength = root.Length + 1;
        if (full.Length <= prefixLength
            || full[root.Length] != Path.DirectorySeparatorChar
            || !FolderSnapshot.PathComparer.Equals(full[..root.Length], root))
        {
            return absolutePath;
        }

        return full[prefixLength..].Replace(Path.DirectorySeparatorChar, '/');
    }

    /// <summary>
    /// Converts a stored key, in either form, to the absolute path the rest of the app uses.
    /// </summary>
    /// <param name="key">A stored key: a path below the data folder using <c>/</c>, or an absolute path or <c>file:</c> URL.</param>
    /// <param name="dataDir">The current data folder.</param>
    /// <returns>The absolute path; a rooted key is returned unchanged.</returns>
    internal static string ToAbsolutePath(string key, string dataDir)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentException.ThrowIfNullOrEmpty(dataDir);

        if (LibraryReferenceKeys.IsAbsolute(key))
        {
            return key;
        }

        return Path.GetFullPath(Path.Combine([dataDir, .. key.Split('/', StringSplitOptions.RemoveEmptyEntries)]));
    }

    /// <summary>True for a key that is not relative: a rooted path, a Windows drive path (also on Linux, where it is not rooted), or a <c>file:</c> URL.</summary>
    private static bool IsAbsolute(string key) =>
        Path.IsPathRooted(key)
        || key.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
        || (key.Length >= 3 && char.IsAsciiLetter(key[0]) && key[1] == ':' && key[2] is '\\' or '/');
}
