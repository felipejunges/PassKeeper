# PassKeeper

PassKeeper is a proof-of-concept password manager built with .NET 10 and a GTK-based UI. It is designed to run on both Windows and Linux platforms. The main goal of this project is to explore secure password storage techniques in a cross-platform desktop application.

All data is saved in an encrypted LiteDB database, providing an extra layer of security for stored passwords.

## Project Objective

The objective of PassKeeper is to store users' passwords as securely as possible, using modern encryption and best practices available within the .NET ecosystem. The project demonstrates how to implement password management and encryption in a desktop application.

## Important Disclaimer

**This is NOT a professional or production-ready project.**

- Do NOT trust PassKeeper to store important, sensitive, or critical data.
- The application is intended for educational purposes and as a proof of concept only.
- There may be security flaws or limitations that make it unsuitable for real-world use.

## Contributions & Feedback

We welcome suggestions and feedback, especially regarding how to improve the security of the stored data. If you have ideas or recommendations, please open an issue or submit a pull request.

## Features

- Cross-platform: Runs on Windows and Linux
- GTK UI for a native desktop experience
- Password storage with encryption

- Encrypted LiteDB database for secure local storage

## Requirements

- .NET 10 SDK
- GTK libraries (for your platform)

## Getting Started

1. Clone the repository
2. Install the required dependencies
3. Build and run the application using your preferred .NET tools

## Building the installers

`packaging/build-installers.sh` builds self-contained installers into `artifacts/` (no .NET runtime needed on the target machine):

- `PassKeeper-<version>-linux-amd64.deb` for Debian, Ubuntu, Mint, ... It installs to `/opt/passkeeper`, adds the `passkeeper` command and an application menu entry.
- `PassKeeper-<version>-win-x64-setup.exe` for Windows 10/11. It adds Start Menu and desktop shortcuts and an uninstaller.

Requirements: .NET SDK, `dpkg-deb` (Linux package) and Docker (the Windows installer is compiled with Inno Setup in a container).

```bash
./packaging/build-installers.sh            # both
./packaging/build-installers.sh linux      # only the .deb
./packaging/build-installers.sh windows    # only the Windows installer

sudo apt install ./artifacts/PassKeeper-<version>-linux-amd64.deb
```

The version comes from `<Version>` in `PassKeeper.Gtk/PassKeeper.Gtk.csproj`.

## License

This project is open source and available under the MIT License.
