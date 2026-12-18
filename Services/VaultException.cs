using System;

namespace PassKeeper.Services;

/// <summary>A failure whose message can be shown to the user as is.</summary>
public sealed class VaultException(string message, Exception? inner = null) : Exception(message, inner);
