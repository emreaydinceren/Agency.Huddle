namespace Agency.Huddle.App.Skills.Ui;

/// <summary>The guidance text of Settings › Skills (Skill Packs spec §6.9.12): the page's intro and the one sentence each button and menu
/// item carries. UI text, not model-facing text (ADR-0007). The one intro covers both of the page's tabs.</summary>
internal static class SkillGuide
{
    /// <summary>The page's intro, before <b>Learn more</b>.</summary>
    public const string SkillsIntro =
        "A Skill is a folder of instructions that an Agent reads when its work calls for it. "
        + "Installed lists those on this computer; giving one to an Agent copies it, so later changes reach it only when you apply an update. "
        + "Catalog lists what you can get: tick what you want and ask your Chief of Staff, who is told to say what it would download and wait for your yes. "
        + "Huddle itself never downloads Skills.";

    /// <summary>The one sentence for each button and menu item, by its label, shown as its tooltip and, in a dialog, as a
    /// caption under the row.</summary>
    public static IReadOnlyDictionary<string, string> ButtonSentences { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Ask Chief of Staff to install"] = "Sends one request for the ticked Skills of this repository to your Chief of Staff and opens that Room.",
        ["Ask Chief of Staff to add the new place"] = "Asks your Chief of Staff to list the Skills of the place this repository moved to, installing none, and opens that Room.",
        ["Add"] = "Asks your Chief of Staff to list the Skills of the repository behind this link, installing none, and opens that Room.",
        ["Ask Chief of Staff to update"] = "Asks your Chief of Staff to look for newer versions of this Source's downloaded Skills and opens that Room.",
        ["Ask Chief of Staff to remove"] = "Asks your Chief of Staff to delete this repository's downloaded Skills after your yes, and opens that Room. The repository stays listed and Agents' copies stay.",
        ["Reload"] = "Reads SKILLS.md and every file it points to again, right now, instead of waiting for a change.",
        ["Go to Catalog"] = "Opens the Catalog tab and puts the cursor in the repository link box.",
        ["Copy fix prompt"] = "Copies a prompt that names the row and the checks it failed, for your AI tool to repair.",
        ["Review update"] = "Shows what changed and which Agents are affected, and lets you apply it.",
        ["Hide"] = "Leaves it out of lists on this Huddle and any that shares the folder. Nothing is deleted and Agents who have it keep it.",
        ["Unhide"] = "Brings it back into lists on this Huddle and any that shares the folder.",
        ["Show hidden"] = "Includes what you hid, so you can unhide it.",
        ["Show in Library"] = "Opens the catalog file, read only, in the Library.",
        ["Show notes"] = "Opens the notes your AI tool kept for this Source, in the Library.",
        ["Remove"] = "Deletes this Source's rows, and its files and notes in Huddle's folder. Downloaded Skills and Agents' copies stay.",
        ["Change"] = "Chooses another Skill Sources folder, for example a synced one shared with another Huddle. It does not move files.",
        ["Use default"] = "Goes back to the folder from configuration.",
        ["Learn more"] = "Opens a help page in Huddle about this page; it takes you nowhere else.",
        ["Update"] = "Applies the update: copies the changed Skill files into Huddle's own copy.",
        ["Not now"] = "Closes without changing anything.",
        ["Restore default"] = "Deletes the edited copy of a built-in Skill so the shipped one is used again.",
    };

    /// <summary>The title of <c>SkillsHelpDialog</c>.</summary>
    public const string HelpTitle = "Skills";

    /// <summary>The Markdown <c>SkillsHelpDialog</c> shows (§6.9.12): the body of the matching subsection of the User Guide,
    /// word for word, so the two cannot drift (<c>SkillsHelpTests</c> checks it).</summary>
    public static string Help { get; } = $"""
        {SkillsIntro}

        **Installed** groups rows by source, showing each Skill's name, description, state and Agents; hover or focus a name for publisher, commit and licence. Search by name, filter by **State**, or turn on **Show hidden**. A row's **⋯** menu offers what applies, such as **Review update** or **Hide**. **Reload** reads the files again; **Problems** lists what failed a check.

        On **Catalog**, each repository is one row; open it for its Skills. An installed one says **Installed**; a hidden one is left out. The others start ticked for **Ask Chief of Staff to install**. **Add** asks the Chief of Staff to list a linked repository's Skills. Installing gives a Skill to no Agent: use the Agent's Edit card.

        An open row with downloads has **Ask Chief of Staff to update** and **Ask Chief of Staff to remove**, which keeps the listing and Agents' copies. A row's **⋯** menu has **Show notes** and **Remove**, which deletes its catalogs and notes. **Change…** beside **Skill Sources stored at** picks another folder, moving no files.
        """;
    /// <summary>The sentence for a control label.</summary>
    /// <exception cref="KeyNotFoundException">The label has no sentence; every control must have one.</exception>
    public static string For(string control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return ButtonSentences.TryGetValue(control, out string? sentence)
            ? sentence
            : throw new KeyNotFoundException($"The control '{control}' has no guidance sentence.");
    }
}
