# iOS signing setup (IPA)

The iOS workflow signs and exports an ad-hoc IPA. Ad-hoc installation is limited to devices included in the provisioning profile. A paid Apple Developer membership alone does not make an arbitrary device eligible.

## Required GitHub Actions secrets

Open the repository on GitHub, then **Settings → Secrets and variables → Actions → New repository secret**.

Create these five secrets:

| Secret | Value |
|---|---|
| `IOS_CERTIFICATE_BASE64` | Base64 text of your Apple distribution `.p12` file |
| `IOS_CERTIFICATE_PASSWORD` | Password used to export that P12 |
| `IOS_PROVISIONING_PROFILE_BASE64` | Base64 text of the matching `.mobileprovision` file |
| `IOS_TEAM_ID` | Apple Developer Team ID |
| `IOS_BUNDLE_ID` | Bundle identifier included in the provisioning profile |

Do not paste certificate contents or passwords into chat, issues, commits, or source files.

## Convert files to Base64

On macOS or Linux:
```bash
base64 -i Distribution.p12 | tr -d '\n'
base64 -i App.mobileprovision | tr -d '\n'
```

On Windows PowerShell:
```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("Distribution.p12"))
[Convert]::ToBase64String([IO.File]::ReadAllBytes("App.mobileprovision"))
```

Copy each output directly into its matching GitHub secret. Never commit the original files.

## Run the build

Go to **Actions → Build iOS IPA → Run workflow**. If signing succeeds, download the artifact named `HAIDER-STREAM-DECK-ULTIMATE-IPA`.

## Important
- The P12 must contain a valid Apple Distribution certificate and private key.
- The provisioning profile must match the bundle ID and certificate.
- For ad-hoc distribution, register the target iPhone/iPad UDID in the Apple Developer portal and regenerate the profile.
- The current app connects over plain local-network WebSocket (`ws://`). Use only on a trusted private Wi-Fi network. It is not encrypted end-to-end.
