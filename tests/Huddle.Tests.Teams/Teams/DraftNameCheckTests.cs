using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Ui;

namespace Agency.Huddle.Tests.Teams;

/// <summary>Tests for <see cref="DraftNameCheck"/>, the one check the Agent card's Save and the roster's rename in place share.</summary>
public sealed class DraftNameCheckTests
{
    private static readonly AliasedHumanIdentity Human = new("Zed Human", "zed");

    /// <summary>A free name passes, whatever spaces surround it.</summary>
    [Fact]
    public void Refusal_FreeName_IsNull()
    {
        Assert.Null(DraftNameCheck.Refusal("  Mira  ", Human, ["Ada", "Bo"]));
    }

    /// <summary>Nothing, blank and whitespace-only names all need a Name.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Refusal_Blank_NeedsAName(string? name)
    {
        Assert.Equal("An Agent needs a Name.", DraftNameCheck.Refusal(name, Human, []));
    }

    /// <summary>The Human's Name and Alias are refused, ignoring case, quoting the trimmed text typed.</summary>
    [Theory]
    [InlineData("zed human", "zed human")]
    [InlineData(" ZED ", "ZED")]
    public void Refusal_TheHumansNameOrAlias_IsRefused(string name, string quoted)
    {
        Assert.Equal($"'{quoted}' is your own name. Choose another for this Agent.", DraftNameCheck.Refusal(name, Human, []));
    }

    /// <summary>A name already in use is refused ignoring case.</summary>
    [Fact]
    public void Refusal_TakenName_IsRefusedIgnoringCase()
    {
        Assert.Equal("An Agent with that Name exists.", DraftNameCheck.Refusal("ADA", Human, ["Bo", "Ada"]));
    }

    /// <summary>The Human's name is judged before the taken list, so it keeps its own wording.</summary>
    [Fact]
    public void Refusal_HumanNameAlsoTaken_SaysItIsYours()
    {
        string? refusal = DraftNameCheck.Refusal("Zed Human", Human, ["Zed Human"]);

        Assert.Equal("'Zed Human' is your own name. Choose another for this Agent.", refusal);
    }
}
