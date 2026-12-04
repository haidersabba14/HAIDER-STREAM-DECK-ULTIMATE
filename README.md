# HAIDER STREAM DECK ULTIMATE

Turn an iPhone or iPad into a customizable local control deck for Windows.

## Features in this build
- Volume and media controls.
- Windows lock, Notepad, Calculator, File Explorer, default browser, Task Manager, and Settings shortcuts.
- Screenshot and show-desktop commands.
- Four built-in profiles: Basic, Gaming, Streaming, and Productivity.
- User-created macros built only from supported actions.
- Searchable command deck and six-digit local pairing.
- OBS launch shortcut when OBS Studio is installed.\n- OBS WebSocket v5 controls: start/stop recording, start/stop streaming, toggle Mic/Aux mute, switch scenes, and toggle Studio Mode.\n- OBS scene navigation reads the current scene list and selects the adjacent scene; it does not assume scene names.

## Repository layout
- `ios/HaiderStreamDeck`: SwiftUI iOS/iPadOS client.
- `windows/HaiderStreamDeck.Companion`: Windows companion and local WebSocket server.
- `web/`: responsive dashboard starter.
- `.github/workflows/`: Windows companion and unsigned iOS IPA builds.

## Build and install the IPA without a paid P12
The **Build unsigned iOS IPA for AltStore** workflow builds an unsigned IPA without certificate secrets. Download the artifact from GitHub Actions, then import it into AltStore or SideStore so it can be signed with your Apple ID. Free Apple ID signing normally requires refreshing about every 7 days. An unsigned IPA cannot be installed directly.

See [docs/INSTALL_WITH_ALTSTORE.md](docs/INSTALL_WITH_ALTSTORE.md) for complete installation and pairing steps.

## Windows companion
Open `windows/HaiderStreamDeck.sln` in Visual Studio 2022, or run:
```powershell
dotnet publish windows/HaiderStreamDeck.Companion/HaiderStreamDeck.Companion.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Download the Windows EXE artifact from the **Build Windows Companion** workflow.

## Integrations not yet implemented
- OBS scene switching, recording, and streaming controls require an OBS WebSocket integration.
- AI features require a provider API connection and secure key storage.
- The web dashboard remains a starter and is not yet a complete replacement for the native iOS client.

## Security
The companion exposes a local WebSocket endpoint on port 8765. The current transport is not encrypted. Use only on a trusted private Wi-Fi network; never expose the port to the public internet. The companion accepts a limited allowlist and does not execute arbitrary CMD or PowerShell commands.
