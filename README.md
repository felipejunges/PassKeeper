<p align="center">
  <img src="Assets/app_logo_square_centered.png" alt="PassKeeper logo" width="140">
</p>

# PassKeeper

A desktop password manager that keeps your passwords in an encrypted file on your own computer. It runs on Linux and Windows, with no account and no cloud sync.

> [!WARNING]
> **This app was created using Claude AI. Use it with care!**
>
> - It has not had an independent security audit.
> - Keep a [backup of your vault](#your-data-and-backups), and don't make PassKeeper the only place you store important passwords.
> - The master password **cannot be recovered**. If you forget it, your data is lost.
> - It comes with no warranty. Read the code and decide for yourself whether you trust it.

Suggestions are welcome! See [Suggestions and contributions](#suggestions-and-contributions).

## Features

- Store a title, group, username, email, password, website and notes for each item.
- Filter by title, ignoring case and accents, and organize items in groups.
- Copy a password with one click. The clipboard is cleared after 30 seconds.
- Lock automatically after 5 minutes without interaction (configurable).
- Restore deleted items for 90 days (configurable) before they are removed for good.
- Change the master password at any time.

## Installation

There are two ways to install PassKeeper, and both start from the source code: build an installer, or run the app directly. You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) for either one.

### Linux (Debian, Ubuntu, Mint and similar, x64)

Building the package also requires `dpkg-deb`, which these distributions already include. From the project folder:

```bash
packaging/build-installers.sh linux
sudo apt install ./artifacts/PassKeeper-2.0.0-linux-amd64.deb
```

Then open **PassKeeper** from the applications menu, or run `passkeeper` in a terminal.

To uninstall:

```bash
sudo apt remove passkeeper
```

### Windows (10/11, x64)

The installer is built by a Bash script that runs Inno Setup in [Docker](https://docs.docker.com/get-docker/), so you need both Bash and Docker. You can build it on Linux and copy the result to the Windows computer:

```bash
packaging/build-installers.sh windows
```

Run `artifacts/PassKeeper-2.0.0-win-x64-setup.exe` on Windows and follow the steps. The installer isn't code-signed, so Windows may show a SmartScreen warning.

To uninstall, use **Settings > Apps** in Windows.

Both installers include the .NET runtime, so the computer where you install PassKeeper doesn't need .NET. To build both at once, run the script with no arguments.

### Run from source

```bash
dotnet run -c Release
```

## Getting started

1. Open PassKeeper and create a master password with at least 12 characters. Several random words work well.
2. Select **New item**, fill in the details and save.
3. Select **Copy password** on an item to use it, or select the item itself to view or edit it.
4. Select **Lock** when you are done, or let the vault lock itself. Unsaved changes are lost when it locks.

The button next to the filter shows more options: **Show deleted items** and **Settings**, where you can change the auto-lock time, how long deleted items are kept, and the master password.

## Your data and backups

Everything is stored in one folder:

| System  | Folder                         |
|---------|--------------------------------|
| Linux   | `~/.local/share/PassKeeper/`   |
| Windows | `%LOCALAPPDATA%\PassKeeper\`   |

- `vault.dat` is your encrypted vault. **This is the file to back up.**
- `settings.json` holds your preferences. It is not encrypted and contains no secrets.

To back up, close PassKeeper and copy `vault.dat` somewhere safe. To restore, close PassKeeper and put the file back in the same folder. A backup opens with the master password that was in use when you made it.

Uninstalling PassKeeper does not delete this folder.

## Security

- The encryption key is derived from your master password with **Argon2id** (256 MiB of memory, 4 passes).
- The vault file is encrypted and authenticated with **AES-256-GCM**, using a fresh key and nonce on every save.
- While the vault is unlocked, passwords stay encrypted in memory until you copy them or open their item.

No password manager can protect you on a computer that is already compromised. Malware running under your user could, for example, record your master password as you type it or read the clipboard.

The file format is documented in [`Services/VaultCrypto.cs`](Services/VaultCrypto.cs).

## Development

PassKeeper is written in C# with [Avalonia](https://avaloniaui.net/), and uses [NSec](https://nsec.rocks/) (libsodium) and .NET's built-in cryptography.

| Folder                             | Contents                                           |
|------------------------------------|----------------------------------------------------|
| `Models/`                          | Vault items and protected secrets                  |
| `Services/`                        | Encryption, vault storage, clipboard and settings  |
| `ViewModels/`, `Views/`, `Styles/` | User interface                                     |
| `packaging/`                       | Installer scripts for Linux and Windows            |

A development build uses the same vault as the installed app, so back up `vault.dat` before you experiment.

## Suggestions and contributions

Suggestions, bug reports and code reviews are all welcome, especially about security. Open an issue or a pull request in this repository.

Never include your `vault.dat`, your master password or any real credentials in a report.
