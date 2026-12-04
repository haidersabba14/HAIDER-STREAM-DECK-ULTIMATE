# HAIDER STREAM DECK ULTIMATE

Turn an iPhone, iPad, or browser into a secure local control deck for Windows.

## Repository layout
- `ios/HaiderStreamDeck`: SwiftUI iOS/iPadOS client.
- `windows/HaiderStreamDeck.Companion`: Windows companion and local WebSocket server.
- `web/`: responsive dashboard starter.
- `.github/workflows/`: Windows EXE and iOS IPA build workflows.

## Current foundation
This repository starts with a secure-pairing-oriented local-network foundation. The Windows companion exposes a local WebSocket endpoint and a one-time pairing code; the iOS app can connect to a companion by IP/port. Do not expose the companion port to the public internet.

## Build
### Windows
Open `windows/HaiderStreamDeck.sln` in Visual Studio 2022, or run:
```powershell
dotnet publish windows/HaiderStreamDeck.Companion/HaiderStreamDeck.Companion.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### iOS
Open `ios/HaiderStreamDeck/HaiderStreamDeck.xcodeproj` in Xcode on macOS. For a signed IPA, configure the repository secrets documented in `.github/workflows/build-ipa.yml`.

## GitHub Actions
- **Build Windows EXE** runs on push and can be started manually.
- **Build iOS IPA** requires Apple signing credentials and a macOS runner.

## Security
The starter intentionally limits remote commands to an explicit allowlist. Arbitrary CMD/PowerShell execution is not enabled. Add narrowly scoped, user-confirmed actions before expanding the command surface.
