using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace PassKeeper.Views;

public static class Converters
{
    /// <summary>The first character of a title, for its badge. Handles emoji and combined accents.</summary>
    public static readonly FuncValueConverter<string?, string> Initial =
        new(title => StringInfo.GetNextTextElement(title ?? "").ToUpper(CultureInfo.CurrentCulture));

    public static readonly FuncValueConverter<DateTimeOffset?, string?> DeletedOn =
        new(date => date is { } value ? $"Deleted {value.ToLocalTime():d}" : null);
}
