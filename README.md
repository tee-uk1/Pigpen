# Pigpen

Copy text from anything you can see. A small Windows tray app: press `Win+Shift+Q` (or click the pinned taskbar icon), drag a box, and the cleaned-up text is on your clipboard. Fully offline.

## Status

**v1.0.0** was submitted to the Microsoft Store on 1 December 2026 and is awaiting certification. It ships as an x64 + ARM64 MSIX bundle and needs Windows 11.

- Store name: Pigpen: Copy Text from Screen
- Package identity: `10xTrav.PigpenCopyTextfromScreen` (publisher 10xTrav)
- Listing text, screenshots, logos and privacy URL: [docs/store-listing.md](docs/store-listing.md)
- Planned for v1.1: handwriting support

## Layout

```
src/Pigpen/            WPF app (.NET 10, net10.0-windows10.0.19041.0 APIs, runs on Windows 11+)
  App.xaml(.cs)        tray, single instance (named mutex + "grab now" signal), startup flow
  Services/            hotkey, capture, OCR, clean-up, clipboard, settings, history, sound, theme
  Views/               capture overlay, toast pill, history, settings, welcome, prompt
  Debugging/           Debug-only Store screenshot generator
  Themes/              Brand.xaml (all colours), Light/Dark semantic brushes, shared styles
  Resources/Strings.resx  every UI string
src/Pigpen.Package/    MSIX packaging project (Package.appxmanifest, Images/)
tests/Pigpen.Tests/    xUnit tests for TextCleanup and OcrLayout
docs/privacy.md        privacy policy (published as a public gist, see store-listing.md)
docs/store-listing.md  paste-ready Partner Center text and asset list
art/                   icon source art and the 1024px Store image
art/store-screenshots/ the five 2560x1440 Store screenshots
art/store-logos/       Store poster art, box art and app tile icon
art/10xT/              10xT developer (publisher) logos, not for the app icon
```

## Build and run

```powershell
dotnet test tests/Pigpen.Tests
dotnet run --project src/Pigpen -p:Platform=x64
```

An unpackaged `dotnet run` keeps its data in `%LOCALAPPDATA%\Pigpen`, and "Start with Windows" is unavailable. The packaged app uses its LocalFolder instead.

### Store package

The Store identity is already in `src/Pigpen.Package/Package.appxmanifest` (copied from Partner Center > Product management > Product identity), so there is no need to sign in with Visual Studio's "Associate App with the Store".

Build the upload bundle from PowerShell with Visual Studio's MSBuild:

```powershell
$env:PATH = "C:\Program Files\dotnet;$env:PATH"; $env:DOTNET_ROOT = "C:\Program Files\dotnet"
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" src\Pigpen.Package\Pigpen.Package.wapproj -restore -m -nologo -v:m -p:Configuration=Release -p:Platform=x64 -p:AppxBundle=Always "-p:AppxBundlePlatforms=x64|arm64" -p:UapAppxPackageBuildMode=StoreUpload -p:AppxPackageSigningEnabled=false -p:AppxPackageDir=..\..\AppPackages\
```

The output is `AppPackages\Pigpen.Package_<version>_x64_arm64_bundle.msixupload` (gitignored). For a new release, bump `Version` in the appxmanifest (the fourth part must stay 0) and `<Version>` in `src/Pigpen/Pigpen.csproj`.

The package declares `runFullTrust`. Partner Center asks why under Submission options > Restricted capabilities; the justification used for v1.0 is in docs/store-listing.md.

### Store screenshots

A Debug build can regenerate the screenshots on the primary monitor (don't touch the mouse while it runs):

```powershell
dotnet build src/Pigpen -p:Platform=x64
src\Pigpen\bin\x64\Debug\net10.0-windows10.0.19041.0\Pigpen.exe --store-screenshots art\store-screenshots
```

## Notes

- The oink (`src/Pigpen/Assets/oink.wav`) is a 0.23 s clip trimmed from a freesound_community pig recording (Pixabay) and pitched up about 5 semitones. It is embedded in the exe.
- Clean-up rules live in `Services/TextCleanup.cs`, and each rule has a test.
