namespace Agency.Huddle.Seeder.Model;

/// <summary>
/// The built-in Chief of Staff, under a personal name and with a library picture. The seeder writes Huddle's own default text with
/// only <c>name</c> and <c>alias</c> changed, so on first start Huddle finds its marker, adopts the file and counts it as the current
/// version (the version hash ignores those two lines).
/// </summary>
/// <param name="Name">The Chief of Staff's Name; also its folder and file name.</param>
/// <param name="Gender">The gender <paramref name="Name"/> reads as; <paramref name="AvatarFile"/> must show the same.</param>
/// <param name="AvatarFile">The picture's bare file name in the bundled Avatar Library.</param>
internal sealed record SeedChiefOfStaff(string Name, SeedGender Gender, string AvatarFile)
{
    /// <summary>The Chief of Staff every scenario seeds unless it names another.</summary>
    public static SeedChiefOfStaff Default { get; } = new("Evelyn", SeedGender.Woman, "pixel-avatar_dark_f_14.png");

    /// <summary>The lower-case alias other Agents use to mention the Chief of Staff.</summary>
    internal string Alias => this.Name.ToLowerInvariant();
}
