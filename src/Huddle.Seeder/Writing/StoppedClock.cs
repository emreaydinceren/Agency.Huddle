namespace Agency.Huddle.Seeder.Writing;

/// <summary>A clock stopped at one instant, in UTC, so a store that asks for "now" or "today" while seeding gets the seed time.</summary>
/// <param name="at">The instant it always reports.</param>
internal sealed class StoppedClock(DateTimeOffset at) : TimeProvider
{
    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => at;
}
