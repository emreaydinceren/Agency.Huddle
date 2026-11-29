using Agency.Huddle.App.Library;
using Agency.Huddle.App.Skills.Ui;
using Agency.Huddle.SkillPacks.Reading;
using Agency.Huddle.SkillPacks.Resolving;

namespace Agency.Huddle.App.SkillSources;

/// <summary>The remove and hide flows of §6.12. Huddle deletes only inside the Skill Sources folder and only what each flow
/// names; a downloaded Skill folder, a clone outside a removed Source's folder, a file outside the folder and a
/// <c>Skills/</c> copy are never deleted. Order is safest first, the rows, then the files, then notes, so a failure leaves
/// something re-runnable or named. A hide logs to the Source's <c>log.jsonl</c> when it has one; removing a Source deletes
/// that file, so it logs to the application log. Callers rebuild the registry afterwards.</summary>
internal sealed partial class SkillSourcesRemover(
    SkillRegistry registry,
    SkillSourcesSettings settings,
    SkillsMdWriter writer,
    HiddenStore hidden,
    SourceLog log,
    ILogger<SkillSourcesRemover> logger)
{
    /// <summary>The refusal for a Source id that resolves outside <c>sources/</c>.</summary>
    public const string OutsideSourcesRefusal = "That Source is not in the Skill Sources folder, so Huddle did not touch it.";

    /// <summary>The outcome when a Source's rows cannot be taken out of SKILLS.md.</summary>
    public const string NothingRemoved = "SKILLS.md could not be changed, so nothing was removed. Try again.";

    /// <summary>Whether <paramref name="path"/>, made full, lies inside <paramref name="folder"/> (§6.12.1 rule 2).</summary>
    public static bool IsInside(string path, string folder) => PathContainment.IsInside(path, folder, includeRoot: false, PathContainment.Comparison);

    /// <summary>What <see cref="RemoveSource"/> would do now, for the confirm to list.</summary>
    public SourceRemovalPlan Plan(string sourceId)
    {
        ArgumentNullException.ThrowIfNull(sourceId);
        ResolvedRegistry resolved = registry.Current.Resolved;
        IReadOnlyList<SourceRemovalItem> items =
        [
            .. resolved.CatalogsOfSource(sourceId).Select(catalog => this.Item(catalog.Title, catalog.FilePath)).OfType<SourceRemovalItem>(),
        ];
        string? folder = this.NotesFolder(sourceId);
        folder = folder is not null && Directory.Exists(folder) ? folder : null;
        return new SourceRemovalPlan(sourceId, items, folder)
        {
            SkillFolders = folder is null ? [] : SkillFoldersTouching(resolved, folder),
        };
    }

    /// <summary>Removes a Source: the rows of every catalog that names it, all in one write; then their files
    /// inside the folder; then the Source's notes folder (a reparse point inside is unlinked, never followed) and its empty
    /// parents up to <c>sources/</c>. A downloaded Skill folder in the notes folder stays, with the folders above it. A Source whose id breaks the rule has no folder, so only its rows and files go.
    /// A file or folder that cannot be deleted is named in the outcome, because nothing in Huddle lists it afterwards.
    /// It never deletes what <paramref name="confirmed"/> did not list: when a row or the folder has appeared since, nothing
    /// is removed and the outcome says so.</summary>
    /// <param name="confirmed">The <see cref="Plan"/> the Human was shown.</param>
    public RemovalOutcome RemoveSource(SourceRemovalPlan confirmed)
    {
        ArgumentNullException.ThrowIfNull(confirmed);
        string sourceId = confirmed.SourceId;
        SourceRemovalPlan plan = this.Plan(sourceId);
        if (plan.Items.Count == 0 && this.NotesFolder(sourceId) is null)
        {
            return new RemovalOutcome(false, OutsideSourcesRefusal);
        }

        if (plan.Items.Except(confirmed.Items).Any()
            || (plan.Folder is not null && !string.Equals(plan.Folder, confirmed.Folder, StringComparison.Ordinal))
            || confirmed.SkillFolders.Except(plan.SkillFolders, StringComparer.OrdinalIgnoreCase).Any(Directory.Exists))
        {
            return new RemovalOutcome(false, $"{sourceId} changed while you were deciding, so nothing was removed. Choose Remove again to see what it deletes now.");
        }

        if (!this.TryRemoveRows([.. plan.Items.Select(static item => item.File)]))
        {
            return new RemovalOutcome(false, NothingRemoved);
        }

        List<string> left =
        [
            .. plan.Items.Where(item => this.DeleteIfInside(item.File).Failure is not null)
                .Select(static item => item.File)
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];
        if (plan.Folder is { } folder && !this.TryDeleteNotes(folder, plan.SkillFolders))
        {
            left.Add(folder);
        }

        LogSourceRemoved(logger, sourceId, plan.Items.Count);
        if (left.Count == 0)
        {
            return new RemovalOutcome(true, $"{sourceId} removed. Downloaded Skills and Agents' copies stay.");
        }

        string them = left.Count == 1 ? "it" : "them";
        return new RemovalOutcome(false, $"{sourceId} was removed from SKILLS.md, but Huddle could not delete {SkillStateText.AndList(left)}. Delete {them} yourself.");
    }

    /// <summary>Hides or unhides a Skill in <c>hidden.json</c> and logs it in its Source's log (§6.12.4).</summary>
    /// <returns>The written result; <see cref="HiddenWriteResult.Refused"/> leaves a malformed file as it is.</returns>
    public HiddenWriteResult SetHidden(string name, string? sourceId, bool hide)
    {
        ArgumentNullException.ThrowIfNull(name);
        HiddenWriteResult result = hide ? hidden.Hide(name) : hidden.Unhide(name);
        if (result == HiddenWriteResult.Written && sourceId is not null)
        {
            log.Append(sourceId, new LogLine(hide ? "hidden" : "unhidden", $"skill:{name}"));
        }

        return result;
    }

    /// <summary>The folders, on disk now, that a catalog of any Source names as a downloaded Skill and that lie
    /// in <paramref name="folder"/> or hold it. Every computer's path counts, and case is ignored: what this finds is
    /// kept, so matching too much is the safe direction.</summary>
    private static IReadOnlyList<string> SkillFoldersTouching(ResolvedRegistry resolved, string folder)
    {
        IEnumerable<(string? File, PathEntries? Path)> listed = resolved.Catalogs.SelectMany(static catalog => catalog.File?.Skills.Select(skill => (catalog.FilePath, (PathEntries?)skill.Path)) ?? []);
        HashSet<string> found = new(StringComparer.OrdinalIgnoreCase);
        foreach ((string? file, PathEntries? path) in listed)
        {
            if (path is null || Path.GetDirectoryName(file) is not { } directory)
            {
                continue;
            }

            foreach (PathEntry entry in path.Entries.Where(static entry => entry.Path.Length > 0))
            {
                string full = Path.TrimEndingDirectorySeparator(PathEntries.MakeFull(entry.Path, directory));
                if (Directory.Exists(full) && (IsAtOrBelow(full, folder) || IsAtOrBelow(folder, full)))
                {
                    _ = found.Add(full);
                }
            }
        }

        return [.. found.Order(StringComparer.Ordinal)];
    }

    /// <summary>Whether <paramref name="path"/> is <paramref name="root"/> or lies below it, ignoring case.</summary>
    private static bool IsAtOrBelow(string path, string root) => PathContainment.IsInside(path, root, includeRoot: true, StringComparison.OrdinalIgnoreCase);

    /// <summary>Deletes a directory tree except the <paramref name="kept"/> folders and the folders that lead to them,
    /// unlinking a reparse point instead of following it.</summary>
    private static void DeleteTree(DirectoryInfo directory, IReadOnlyList<string> kept)
    {
        if (kept.Any(folder => IsAtOrBelow(directory.FullName, folder)))
        {
            return;
        }

        bool holdsKept = kept.Any(folder => IsAtOrBelow(folder, directory.FullName));
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            if (!holdsKept)
            {
                directory.Delete(recursive: false);
            }

            return;
        }

        foreach (FileSystemInfo entry in directory.EnumerateFileSystemInfos())
        {
            if (entry is DirectoryInfo child)
            {
                DeleteTree(child, kept);
            }
            else
            {
                entry.Attributes = FileAttributes.Normal;
                entry.Delete();
            }
        }

        if (!holdsKept || !directory.EnumerateFileSystemInfos().Any())
        {
            directory.Delete(recursive: false);
        }
    }

    /// <summary>Deletes the empty folders above <paramref name="folder"/>, stopping at <paramref name="stop"/>.</summary>
    private static void DeleteEmptyParents(string folder, string stop)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(stop));
        DirectoryInfo? parent = new DirectoryInfo(folder).Parent;
        while (parent is not null && IsInside(parent.FullName, root) && parent.Exists && !parent.EnumerateFileSystemInfos().Any())
        {
            parent.Delete();
            parent = parent.Parent;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Source {SourceId} removed with {Rows} rows")]
    private static partial void LogSourceRemoved(ILogger logger, string sourceId, int rows);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete the Source folder {Folder}")]
    private static partial void LogNotesLeft(ILogger logger, string folder, Exception exception);

    /// <summary>The folder a Source's notes live in, whether or not it exists; null when the id does not put it under
    /// <c>sources/</c>.</summary>
    private string? NotesFolder(string sourceId)
    {
        string? folder = SourceId.IsValid(sourceId) ? SourceId.FolderOf(settings.Dir, sourceId) : null;
        return folder is not null && IsInside(folder, Path.Combine(settings.Dir, "sources")) ? folder : null;
    }

    /// <summary>The item for a row's file; null when the row has no path on this computer.</summary>
    private SourceRemovalItem? Item(string title, string? file) =>
        file is null ? null : new SourceRemovalItem(title, file, IsInside(file, settings.Dir));

    /// <summary>Deletes the notes folder, apart from the <paramref name="kept"/> folders, and its empty parents; false
    /// when something could not be deleted and the folder is still there.</summary>
    private bool TryDeleteNotes(string folder, IReadOnlyList<string> kept)
    {
        try
        {
            DeleteTree(new DirectoryInfo(folder), kept);
            DeleteEmptyParents(folder, Path.Combine(settings.Dir, "sources"));
            return true;
        }
        catch (IOException ex)
        {
            LogNotesLeft(logger, folder, ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            LogNotesLeft(logger, folder, ex);
        }

        return !Directory.Exists(folder);
    }

    /// <summary>Removes every row of these files in one write; false when SKILLS.md kept changing or could not be written,
    /// and then no row is gone.</summary>
    private bool TryRemoveRows(IReadOnlyList<string> files)
    {
        try
        {
            return writer.RemoveRows(files) != RemoveRowResult.KeptChanging;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Deletes a catalog file when it is inside the folder.</summary>
    private (bool Deleted, RemovalOutcome? Failure) DeleteIfInside(string file)
    {
        if (!IsInside(file, settings.Dir) || !File.Exists(file))
        {
            return (false, null);
        }

        try
        {
            File.Delete(file);
            return (true, null);
        }
        catch (IOException)
        {
            return (false, new RemovalOutcome(false, $"Removed the row, but could not delete {file}. Delete it yourself."));
        }
        catch (UnauthorizedAccessException)
        {
            return (false, new RemovalOutcome(false, $"Removed the row, but could not delete {file}. Delete it yourself."));
        }
    }
}
