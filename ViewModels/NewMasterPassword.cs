namespace PassKeeper.ViewModels;

/// <summary>The rules for choosing a master password, on creation and on change.</summary>
internal static class NewMasterPassword
{
    private const int MinimumLength = 12;

    /// <summary>Returns the problem to show to the user, or null if the password is acceptable.</summary>
    public static string? Check(string password, string confirmation) =>
        password.Length < MinimumLength ? $"Use at least {MinimumLength} characters. Several random words work well."
        : password != confirmation ? "The passwords do not match."
        : null;
}
