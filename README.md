# AdbApp

1. [Download from Play Store - AdbApp](https://play.google.com/store/apps/details?id=get.the.solution.AdbApp)
2. [dev.azure.com Pipeline](https://dev.azure.com/get-the-solution/get-the-solution/_build?definitionId=8)
3. [Privacy Policy](PRIVACY_POLICY.md)

## Android releases

[GitHub Actions](.github/workflows/dotnet.yml) builds the Android project on Ubuntu for
pull requests and pushes to `main`. Only a successful push build on `main` can sign and
release `get.the.solution.AdbApp` to **Google Play internal testing**. Internal builds
are not attached as public workflow artifacts. The separate legacy Azure pipeline
targets production.

Version codes use `VERSION_CODE_OFFSET + 100 × run number + attempt`. The initial
offset is 761, the highest Play code before migration. Attempts 1–99 are supported.
The display version is the UTC build date followed by the run and attempt, for example
`261218.1.1`. Recheck the offset against Play before resetting the workflow counter.
Publishing rejects codes that do not exceed the versions on existing tracks.

### Release configuration

Restrict the GitHub environment `store-signing` to the `main` branch.
Use a GitHub OIDC identity with subject `repo:mfe-@3492683/AdbApp@325836145:environment:store-signing`
and read access to the release secrets. Set the repository Actions variables
`AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_KEYVAULT_NAME`, `VERSION_CODE_OFFSET`
and `ANDROID_KEY_ALIAS`. The following variables hold secret **names** only.

| Variable | Key Vault secret contents |
| --- | --- |
| `ANDROID_KEYSTORE_SECRET_NAME` | Base64-encoded existing upload keystore |
| `ANDROID_STORE_PASSWORD_SECRET_NAME` | Keystore password |
| `ANDROID_KEY_PASSWORD_SECRET_NAME` | Private key password |
| `GOOGLE_PLAY_CREDENTIALS_SECRET_NAME` | Google service-account JSON with AdbApp read and testing release permissions |

## Hints

If compiling from source, you propably want to set a lower android api level in `AdbApp.Android/Properties/AndroidManifest.xml` like

`<uses-sdk android:minSdkVersion="yourlevel" android:targetSdkVersion="yourlevel" />`

Targeting newer android api versions are very restrictive regarding reading device information such as serialnumbers of the hardware. Newer api version forbid reading such information complete. You need than to target a lower api version.

For more information see for example https://developer.android.com/reference/android/os/Build#getSerial()

See also [Working with adb aka Android Debug Bridge](https://get-the-solution.net/blog/Working%20with%20adb%20aka%20Android%20Debug%20Bridge)
