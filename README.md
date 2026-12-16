<p align="center">
  <img src="site/images/logo.svg" width="96" alt="rdpNext logo">
</p>

<h1 align="center">rdpNext</h1>

<p align="center">
  <b>A fast, modern RDP and SSH client for macOS and Windows.</b><br>
  Every server in one tidy sidebar, every session in its own tab.
</p>

<p align="center">
  🔒 <b>No telemetry. No analytics. No accounts.</b><br>
  rdpNext only connects to the servers you add; nothing about you or your servers is sent anywhere else.
</p>

<p align="center">
  <a href="https://avvamobile.github.io/AvvaMobile.rdpNext/">Website</a> ·
  <a href="https://github.com/AvvaMobile/AvvaMobile.rdpNext/releases/latest">Download</a> ·
  <a href="https://github.com/AvvaMobile/AvvaMobile.rdpNext/issues">Issues</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/license-MIT-5b5bd6" alt="MIT license">
  <img src="https://img.shields.io/badge/macOS-Apple%20Silicon-1b1e2b" alt="macOS Apple Silicon">
  <img src="https://img.shields.io/badge/Windows-x64-3d6dfd" alt="Windows x64">
  <img src="https://img.shields.io/badge/telemetry-none-2e9e5b" alt="No telemetry">
</p>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="site/images/main-dark.png">
  <img src="site/images/main-light.png" alt="rdpNext main window with the server sidebar, RDP and SSH tabs and a remote Windows desktop">
</picture>

## Features

**Sidebar**
- All connections in one sidebar, grouped in folders and tagged with a color.
- Type to filter, press <kbd>Enter</kbd> to connect to the first match.
- Single click selects, double click connects; drag and drop to reorder.
- Right click to edit, duplicate or delete.

**Sessions**
- RDP to Windows, RDP to Linux desktops (xrdp) and SSH terminals, all as tabs in one window.
- The remote desktop fits the window and follows it as you resize; full screen for any session.
- Copy and paste text and files between your computer and the server.
- Remote audio plays on this computer.
- SSH with password or private key.

**VPN (macOS)**
- Give a server its FortiGate SSL VPN address; rdpNext opens the VPN before it connects, no separate VPN client needed.
- Sign in with SSO in a window inside the app, or with a user and password.
- Only that server's connection goes through the VPN; the rest of your Mac is not affected.
- Servers behind the same VPN share one sign-in.
- Needs two tools, installed once: `brew install openconnect ocproxy`

**Editing**
- Adding or editing a server opens a form in its own tab, no modal dialogs.
- Set user, password and domain once on a folder; servers inside inherit them.

**Import**
- Import your mRemoteNG `confCons.xml` with folders and passwords, master password supported.
- Export your list to a single file and import it on another machine (passwords are left out).

**Security and privacy**
- No telemetry, no analytics, no crash reporting: rdpNext talks only to the servers you add.
- Passwords are stored in the macOS Keychain or the Windows Credential Manager, never in rdpNext's own files.
- Unknown RDP certificates and SSH host keys are shown with their fingerprint and remembered once trusted.

**Looks**
- Light and dark themes, following your system by default.

## Screenshots

| | |
|---|---|
| ![SSH terminal tab](site/images/ssh-dark.png) | ![Server settings tab](site/images/editor-dark.png) |
| SSH terminal next to RDP tabs | Server settings with values inherited from the folder |
| ![Import settings](site/images/import-light.png) | ![Certificate prompt](site/images/certificate-light.png) |
| Import from rdpNext or mRemoteNG | Untrusted certificate prompt |
| ![VPN settings](site/images/vpn-dark.png) | |
| FortiGate VPN settings of a server | |

## Download

Get the latest build from the [Releases](https://github.com/AvvaMobile/AvvaMobile.rdpNext/releases/latest) page.

- **macOS:** Apple Silicon. FortiGate VPN also needs `brew install openconnect ocproxy`.
- **Windows:** 64-bit. The build is not code signed yet, so SmartScreen may ask you to confirm.

## Moving from mRemoteNG

1. Open **Settings** at the bottom of the sidebar and switch to **Import**.
2. Under **Import from mRemoteNG File**, enter your master password if you set one.
3. Click **Import** and choose your `confCons.xml`.

Your RDP and SSH connections are added under a new `mRemoteNG` folder. Entries you already have are skipped.

## Building from source

rdpNext is built with .NET 10, [Avalonia](https://avaloniaui.net) and [FreeRDP 3](https://www.freerdp.com).

**macOS**

```sh
brew install freerdp openconnect ocproxy
dotnet run --project src/RdpNext.App
```

The native FreeRDP wrapper in `native/rdpnext_shim` is compiled automatically on the first build (`native/build-mac.sh`).

**Windows** builds are cross-compiled from macOS with mingw-w64 and vcpkg; see `native/triplets`.

**Tests**

```sh
dotnet test
```

**Screenshots** on this page and the website are drawn headlessly with demo data:

```sh
dotnet run --project tools/Screenshots -- site/images
```

## Project layout

| Path | What it is |
|---|---|
| `src/RdpNext.App` | Avalonia desktop app |
| `src/RdpNext.Core` | Connection model, storage, secrets, mRemoteNG import |
| `src/RdpNext.Rdp` | RDP session on top of FreeRDP |
| `src/RdpNext.Ssh` | SSH session |
| `src/RdpNext.Vpn` | FortiGate SSL VPN with web sign-in, on top of openconnect and ocproxy (macOS) |
| `native/` | C wrapper around FreeRDP and build scripts |
| `site/` | Website served on GitHub Pages |
| `tools/Screenshots` | Generates the screenshots with demo data |

## License

[MIT](LICENSE) © 2026 Avva Mobile Enterprise Solutions
