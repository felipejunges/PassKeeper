namespace PassKeeper.ViewModels;

/// <summary>A choice in the group filter. Null selects every item, and "" the items without a group.</summary>
public sealed record GroupOption(string Label, string? Group)
{
    public static readonly GroupOption All = new("All groups", null);
    public static readonly GroupOption Ungrouped = new("No group", "");
}
