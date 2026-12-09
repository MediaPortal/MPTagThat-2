# MPTagThat WiX 7 + Burn setup

This replaces the old NSIS setup (`Setup/setup.nsi`).

## WiX EULA / OSMF

WiX v7 requires accepting the Open Source Maintenance Fee (OSMF) EULA. That is configured in
`Setup/Wix/Directory.Build.props`:

```xml
<AcceptEula>wix7</AcceptEula>
```

The OSMF fee applies only to users/organizations with annual gross revenue of US$10,000 or more.
If you are below that threshold (or otherwise exempt), there is no fee, but the EULA acceptance is
still required. Verify your eligibility at <https://docs.firegiant.com/wix/osmf/>.

Alternative acceptance methods: run `wix eula accept wix7` once, or pass `-acceptEula wix7` to
`wix build`.

## Layout

- `MPTagThat.Installer.Package` — MSI package (per-machine, x64).
- `MPTagThat.Installer.Bundle` — Burn bootstrapper that installs the .NET 10 Desktop Runtime (x64) if needed, then the MSI.

## Build

1. Build the application in Release so the distribution folder `MPTagThat/Bin` is populated:

   ```powershell
   dotnet build MPTagThat/Source/MPTagThat/MPTagThat.csproj -c Release
   ```

2. Download the .NET Desktop Runtime installer used by Burn:

   ```powershell
   pwsh MPTagThat/Setup/Wix/Download-NetDesktopRuntime.ps1
   ```

   The version is `10.0.15` by default. If you change it, also update:
   - `MPTagThat.Installer.Bundle/MPTagThat.Installer.Bundle.wixproj` (`RuntimeInstaller` constant)
   - the `Download-NetDesktopRuntime.ps1` default

3. Build the bundle:

   ```powershell
   dotnet build MPTagThat/Setup/Wix/MPTagThat.Installer.Bundle/MPTagThat.Installer.Bundle.wixproj -c Release
   ```

   Output: `MPTagThat/Setup/Wix/MPTagThat.Installer.Bundle/bin/Release/MPTagThat_setup.exe`

## What the installer does

- Installs `MPTagThat/Bin` as-is to `%ProgramFiles%\Team Media Portal\MPTagThat2`
  (the app expects its libraries in the `Bin` subfolder).
- Installs `Docs` next to the executable.
- Installs default scripts, file icons and config to `%APPDATA%\MPTagThat2`.
- Creates Start Menu and Desktop shortcuts.
- Adds the Explorer folder context-menu entry `Open folder in MPTagThat2`.
- Writes the app path to `HKLM\SOFTWARE\Team Media Portal\MPTagThat2\Path`.
- Detects the .NET 10 Desktop Runtime via WiX's `DotNetCoreSearch` and installs it first if missing.

## Installer options

The MSI uses `WixUI_FeatureTree`, so the installer shows a feature-selection page with these
optional features (selected by default):

- Start Menu shortcut
- Desktop shortcut
- Explorer folder context menu

The MSI UI is displayed on a fresh install (`bal:DisplayInternalUICondition="not WixBundleInstalled"`).

The old NSIS MusicBrainz database download option is not in the installer. MPTagThat already
has a "Download MusicBrainz Database" command in the application; the installer option was
redundant. If you want it in the bootstrapper, it needs a custom Burn bootstrapper application
or an optional `ExePackage`/custom action.

## Changing icons

- **Setup EXE icon**: `Bundle/@IconSourceFile` in `MPTagThat.Installer.Bundle/Bundle.wxs`
  (currently `$(var.SetupDir)\MPTagThat.ico`).
- **Add/Remove Programs + shortcut icon**: the `Icon Id="MPTagThatIcon"` element in
  `MPTagThat.Installer.Package/Package.wxs` and `ARPPRODUCTICON`; shortcuts reference it via
  `Icon="MPTagThatIcon"`.
- **Application EXE icon**: `<ApplicationIcon>` in `MPTagThat/Source/MPTagThat/MPTagThat.csproj`.

Point these at a new `.ico` (multi-resolution recommended) or replace the existing
`MPTagThat/Setup/MPTagThat.ico`. If Windows keeps showing the old icon, change the icon file
name or clear the Windows icon cache.

## Notes

- The old NSIS script does not handle the .NET 10 runtime and assumes the old flat output layout.
  You can delete `Setup/setup.nsi` and `Setup/DotNetChecker.nsh` once you no longer need them.
- The MSI intentionally leaves `%APPDATA%\MPTagThat2` (user settings, scripts, generated config)
  in place on uninstall. The per-user file components and the per-user directory cleanup checks
  (ICE38/ICE64/ICE91) are suppressed for that reason.
- The bundle embeds the .NET Desktop Runtime installer, so the resulting setup is ~100 MB.
  If you prefer a smaller bundle, change the `ExePackage` to use `DownloadUrl`/`Compressed="no"`
  instead of embedding it.
- The optional MusicBrainz database download from the old NSIS script is not included in this
  bundle yet.
- Build the app in **Release** before packaging; a Debug distribution would include `.pdb` files.
