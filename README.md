# Pigpen

Copy text from anything you can see. A small Windows tray app: press `Win+Shift+Q` (or click the pinned taskbar icon), drag a box, and the cleaned-up text is on your clipboard. Fully offline.

## Layout

```
src/Pigpen/            WPF app (.NET 10, net10.0-windows10.0.19041.0 APIs, runs on Windows 11+)
  App.xaml(.cs)        tray, single instance (named mutex + "grab now" signal), startup flow
  Services/            hotkey, capture, OCR, clean-up, clipboard, settings, history, sound, theme
  Views/               capture overlay, toast pill, history, settings, welcome, prompt
  Themes/              Brand.xaml (all colours), Light/Dark semantic brushes, shared styles
  Resources/Strings.resx  every UI string
src/Pigpen.Package/    MSIX packaging project (Package.appxmanifest, Images/)
tests/Pigpen.Tests/    xUnit tests for TextCleanup and OcrLayout
docs/privacy.md        privacy policy text for the Store listing
art/                   icon source art and the 1024px Store image
art/10xT/              10xT developer (publisher) logos, not for the app icon
```

## Build and run

```powershell
dotnet test tests/Pigpen.Tests
dotnet run --project src/Pigpen -p:Platform=x64
```

An unpackaged `dotnet run` keeps its data in `%LOCALAPPDATA%\Pigpen`, and "Start with Windows" is unavailable. The packaged app uses its LocalFolder instead.

For MSIX: open `Pigpen.sln` in Visual Studio, set `Pigpen.Package` as the startup project, then use **Publish > Associate App with the Store** and **Publish > Create App Packages** (x64 + arm64 bundle). Run the Windows App Certification Kit on the output before you submit.

## Notes

- The oink (`src/Pigpen/Assets/oink.wav`) is a 0.23 s clip trimmed from a freesound_community pig recording (Pixabay) and pitched up about 5 semitones. It is embedded in the exe.
- Clean-up rules live in `Services/TextCleanup.cs`, and each rule has a test.
