# Install HAIDER STREAM DECK without a paid certificate

This repository builds an **unsigned IPA**. It does not need a paid P12 certificate in GitHub Actions. An unsigned IPA is not directly installable: AltStore or SideStore must sign it with your Apple ID before installation.

## 1. Download the IPA

1. Open the repository's **Actions** tab.
2. Select **Build unsigned iOS IPA for AltStore**.
3. Open the latest successful run.
4. Under **Artifacts**, download `HAIDER-STREAM-DECK-ULTIMATE-UNSIGNED-IPA`.
5. Save the IPA to the iPhone using Files, AirDrop, or another trusted transfer method.

## 2. Sign and install with AltStore

1. Install AltServer on a supported Mac or Windows PC and install AltStore on the iPhone, following the official AltStore instructions.
2. Make sure the iPhone and computer can communicate on the same trusted Wi-Fi network, or use the supported wired setup.
3. In AltStore on iPhone, open **My Apps**, tap **+**, and select the downloaded IPA.
4. Sign in with your Apple ID when AltStore requests it. The Apple ID is used by Apple's free developer signing process.
5. Wait for installation to finish.

Free Apple ID signing normally expires after 7 days. Refresh the app through AltStore before expiry. This is not permanent signing.

## 3. Connect to the Windows companion

1. Download and run the latest **HAIDER-STREAM-DECK-COMPANION-WINDOWS** artifact from the Windows build workflow.
2. Keep the companion window open. It displays a six-digit pairing code.
3. Find the Windows PC's local IPv4 address with `ipconfig` in Command Prompt.
4. Connect the iPhone and PC to the same trusted Wi-Fi network.
5. Enter the PC IPv4 address, port `8765`, and the six-digit pairing code in the iPhone app, then tap **اتصال**.

## Current feature set

- Volume up/down/mute and media play/pause/next/previous.
- Lock Windows, open Notepad, Calculator, File Explorer, browser, Task Manager, and Windows Settings.
- Print Screen and show desktop.
- Four built-in profiles: Basic, Gaming, Streaming, and Productivity.
- Custom macros made from supported allowlisted actions.
- Searchable command deck and local pairing status.
- OBS launch shortcut, when OBS Studio is installed.

## Important limitations and safety

- The current OBS integration launches OBS only. Scene switching, recording controls, and streaming controls require a separately configured OBS WebSocket integration.
- The AI section is an integration placeholder. ChatGPT/Gemini features require an API connection and a secure way to store the API key; do not commit secrets to this repository.
- The companion uses a local WebSocket endpoint without TLS. Use it only on a trusted private network. Do not port-forward it or expose port 8765 to the internet.
- The six-digit pairing code is intended for local pairing, not as a substitute for encrypted transport.
- The companion deliberately does not execute arbitrary CMD or PowerShell commands.
