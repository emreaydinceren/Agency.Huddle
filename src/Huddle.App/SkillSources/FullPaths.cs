namespace Agency.Huddle.App.SkillSources;

/// <summary>How a prompt writes a full path (§6.8). Pure.</summary>
internal static class FullPaths
{
    private const string ExtendedPrefix = @"\\?\";

    /// <summary>The path in the Windows form: back slashes and no <c>\\?\</c> prefix. A path that already starts with
    /// <c>/</c> is returned unchanged.</summary>
    /// <exception cref="ArgumentException">The path has no drive and no leading <c>/</c> or <c>\\</c>.</exception>
    public static string Windows(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (path.StartsWith('/'))
        {
            return path;
        }

        string value = path.StartsWith(ExtendedPrefix, StringComparison.Ordinal) ? path[ExtendedPrefix.Length..] : path;
        bool unc = value.StartsWith(@"\\", StringComparison.Ordinal);
        bool drive = value.Length >= 2 && char.IsAsciiLetter(value[0]) && value[1] == ':';
        if (!unc && !drive)
        {
            throw new ArgumentException($"'{path}' is not a full path.", nameof(path));
        }

        return unc ? value : value.Replace('/', '\\');
    }
}
