using System.Reflection;
using Agency.Huddle.App.Data;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>A real directory whose lookup by Name waits for a gate, so a click can be held mid-send.</summary>
public class GatedDirectory : DispatchProxy
{
    /// <summary>The directory that answers.</summary>
    public object? Inner { get; set; }

    /// <summary>What a lookup by Name waits for.</summary>
    public Task Gate { get; set; } = Task.CompletedTask;

    /// <inheritdoc/>
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        return targetMethod.Name == nameof(ITeamDirectory.FindUserByNameAsync) && args is [string name, CancellationToken ct]
            ? this.FindAfterGateAsync(name, ct)
            : targetMethod.Invoke(this.Inner, args);
    }

    /// <summary>The real lookup, once the gate opens.</summary>
    private async Task<User?> FindAfterGateAsync(string name, CancellationToken ct)
    {
        await this.Gate;
        return this.Inner is ITeamDirectory directory ? await directory.FindUserByNameAsync(name, ct) : null;
    }
}
