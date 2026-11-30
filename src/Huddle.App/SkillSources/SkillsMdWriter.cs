using Agency.Huddle.App.Library;
using Agency.Huddle.SkillPacks.Reading;
using System.Text;

namespace Agency.Huddle.App.SkillSources;

/// <summary>Deletes a row's lines from SKILLS.md (§8.8): every other byte is written back as it was, through a temporary
/// file and a move. If the file changed between the read and the write (by length or write time), it starts again, at
/// most three times. Huddle never reformats SKILLS.md.</summary>
internal sealed class SkillsMdWriter(SkillSourcesSettings settings)
{
    private const int Attempts = 3;

    /// <summary>The full path of SKILLS.md.</summary>
    public string FilePath => Path.Combine(settings.Dir, RegistryReader.FileName);

    /// <summary>Removes every row that resolves to one of these files, all in one write: either all go or none does. A file
    /// listed in two rows loses both.</summary>
    public RemoveRowResult RemoveRows(IReadOnlyList<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        return this.Rewrite(bytes => this.RemoveAll(bytes, files));
    }

    /// <summary>The file's bytes without any of these rows, or null when none matches.</summary>
    private byte[]? RemoveAll(byte[] bytes, IReadOnlyList<string> files)
    {
        byte[]? edited = null;
        foreach (string file in files)
        {
            while (Remove(edited ?? bytes, file, settings.Dir, settings.ComputerName, PathContainment.Comparison) is { } next)
            {
                edited = next;
            }
        }

        return edited;
    }

    /// <summary>Writes what <paramref name="edit"/> makes of the file; null from it means there is nothing to remove.</summary>
    private RemoveRowResult Rewrite(Func<byte[], byte[]?> edit)
    {
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            if (!File.Exists(this.FilePath))
            {
                return RemoveRowResult.NotFound;
            }

            FileInfo before = new(this.FilePath);
            long length = before.Length;
            DateTime written = before.LastWriteTimeUtc;
            byte[] bytes = File.ReadAllBytes(this.FilePath);
            byte[]? edited = edit(bytes);
            if (edited is null)
            {
                return RemoveRowResult.NotFound;
            }

            FileInfo now = new(this.FilePath);
            if (now.Length != length || now.LastWriteTimeUtc != written)
            {
                continue;
            }

            AtomicFile.WriteBytes(this.FilePath, edited);
            return RemoveRowResult.Removed;
        }

        return RemoveRowResult.KeptChanging;
    }

    /// <summary>The file's bytes without the matching row's lines, or null when no row matches. Pure, for tests. Deleting
    /// is something this allows, so a caller passes the file system's <see cref="PathContainment.Comparison"/> as
    /// <paramref name="comparison"/>.</summary>
    public static byte[]? Remove(byte[] bytes, string resolvedFile, string registryDir, string computer, StringComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        string text = Encoding.UTF8.GetString(bytes);
        Registry registry = RegistryReader.Read(text, registryDir, computer);
        RegistryRow? row = registry.Catalogs.FirstOrDefault(row => row.LocalPath.Entries.Any(entry =>
            string.Equals(PathEntries.MakeFull(entry.Path, registryDir), Path.GetFullPath(resolvedFile), comparison)));
        if (row is null)
        {
            return null;
        }

        List<(int Start, int Length)> lines = SplitLines(bytes);
        int first = row.Span.FirstLine - 1;
        int last = row.Span.LastLine - 1;
        using MemoryStream output = new(bytes.Length);
        for (int i = 0; i < lines.Count; i++)
        {
            if (i < first || i > last)
            {
                output.Write(bytes, lines[i].Start, lines[i].Length);
            }
        }

        return output.ToArray();
    }

    /// <summary>The byte ranges of each line, each including its line ending (LF, CRLF or CR).</summary>
    private static List<(int Start, int Length)> SplitLines(byte[] bytes)
    {
        List<(int, int)> lines = [];
        int start = 0;
        for (int i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] == (byte)'\n' || (bytes[i] == (byte)'\r' && (i + 1 >= bytes.Length || bytes[i + 1] != (byte)'\n')))
            {
                lines.Add((start, i - start + 1));
                start = i + 1;
            }
        }

        if (start < bytes.Length)
        {
            lines.Add((start, bytes.Length - start));
        }

        return lines;
    }
}
