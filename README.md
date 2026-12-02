# FilePickerMaui

A deliberately minimal **.NET MAUI** app that demonstrates one thing: calling
`IFilePicker.PickAsync(PickOptions)` from a view model, following **MVVM** and
**dependency injection**.

The user taps **Pick file**, the platform's native file dialog opens, and the app
shows the chosen file's name and content type (or "Cancelled" if the dialog was dismissed).
The app never reads the file's contents.

| | |
|---|---|
| Framework | .NET MAUI, `net11.0` |
| Targets | Android (`net11.0-android`) and Windows (`net11.0-windows10.0.19041.0`) |
| MVVM library | `CommunityToolkit.Mvvm` 8.4.2 (source generators) |
| Not targeted | iOS and Mac Catalyst (removed from `TargetFrameworks`; see [Apple platforms](#apple-platforms-not-configured)) |
| Windows packaging | Unpackaged (`WindowsPackageType=None`) |

---

## Table of contents

1. [How the app works](#how-the-app-works)
2. [Architecture](#architecture)
3. [Project layout](#project-layout)
4. [Component reference](#component-reference)
5. [Runtime flow](#runtime-flow)
6. [Design decisions](#design-decisions)
7. [Platform notes](#platform-notes)
8. [Build and run](#build-and-run)
9. [Extending the app](#extending-the-app)
10. [References](#references)

---

## How the app works

1. **Startup.** Each platform's entry point calls `MauiProgram.CreateMauiApp()`. That method builds the
   dependency injection (DI) container and registers the app's services, view model and page.
2. **First window.** `App.CreateWindow` returns a `Window` whose root page is the injected `MainPage`.
3. **Binding.** `MainPage` receives `MainViewModel` through its constructor and assigns it to `BindingContext`.
   The XAML binds to the view model's properties and command.
4. **Picking.** Tapping the button executes `PickFileCommand`. The view model calls
   `IFilePicker.PickAsync(new PickOptions { PickerTitle = "Choose a file" })`.
5. **Result.** The returned `FileResult` is mapped to two observable properties (`SelectedFileName`,
   `ContentType`). Because they raise change notifications, the labels update on their own.

Possible outcomes of a pick:

| Outcome | What `PickAsync` does | What the UI shows |
|---|---|---|
| User selects a file | Returns a `FileResult` | File name, and content type underneath |
| User cancels the dialog | Returns `null` | `Cancelled`, content type cleared |
| A second pick starts while the dialog is open | The first call's `Task` is cancelled (`TaskCanceledException`) | `Picker was already open; previous request cancelled` |
| Any platform failure | Throws a platform-specific exception | `Error: <message>` |

---

## Architecture

### Layers

```
+-----------------------------------------------------------------------------+
|                               VIEW  (XAML)                                  |
|   MainPage.xaml                         MainPage.xaml.cs                    |
|   - Button  Command={Binding PickFileCommand}   - ctor(MainViewModel vm)    |
|   - Label   Text={Binding SelectedFileName}     - BindingContext = vm       |
|   - Label   Text={Binding ContentType}          - no other logic            |
|   - x:DataType="vm:MainViewModel" (compiled bindings)                       |
+------------------------------------+----------------------------------------+
                                     |  data binding + ICommand
                                     v
+-----------------------------------------------------------------------------+
|                          VIEW MODEL  (presentation logic)                   |
|   MainViewModel : ObservableObject                                          |
|   - [ObservableProperty] SelectedFileName   (starts as "No file picked")    |
|   - [ObservableProperty] ContentType                                        |
|   - [RelayCommand] PickFileAsync()  ->  generates PickFileCommand           |
|   - depends on IFilePicker (constructor-injected), not on any UI type       |
+------------------------------------+----------------------------------------+
                                     |  IFilePicker.PickAsync(PickOptions)
                                     v
+-----------------------------------------------------------------------------+
|                    SERVICE ABSTRACTION  (MAUI Essentials)                   |
|   IFilePicker  <--  FilePicker.Default   (Microsoft.Maui.Storage)           |
+------------------------------------+----------------------------------------+
                                     |  platform implementation
                                     v
+-----------------------------------------------------------------------------+
|                         PLATFORM  (native dialog)                           |
|   Android: system file picker      Windows: WinUI file open picker          |
+-----------------------------------------------------------------------------+
```

MVVM roles in this app:

| Role | Class | Responsibility |
|---|---|---|
| **Model** | `FileResult` (from MAUI) | The picked file's handle, name and content type. There is no custom model class, because the framework type is enough. |
| **View** | `MainPage` (XAML and code-behind) | Layout and bindings only. |
| **ViewModel** | `MainViewModel` | State (`SelectedFileName`, `ContentType`), the command, and error handling. |

### Composition and startup (dependency injection)

```
Platform entry point (MainApplication.cs / Windows App.xaml.cs)
        |
        v
MauiProgram.CreateMauiApp()
        |  builder.UseMauiApp<App>()
        |  builder.Services.AddSingleton<IFilePicker>(FilePicker.Default)
        |  builder.Services.AddTransient<MainViewModel>()
        |  builder.Services.AddTransient<MainPage>()
        |  builder.Build()
        v
DI container resolves:

   App (ctor needs MainPage)
     \-- MainPage (ctor needs MainViewModel)
           \-- MainViewModel (ctor needs IFilePicker)
                 \-- IFilePicker  ==>  FilePicker.Default  (singleton instance)

App.CreateWindow()  ->  new Window(mainPage)
```

| Registration | Lifetime | Why |
|---|---|---|
| `IFilePicker` -> `FilePicker.Default` | Singleton | `FilePicker.Default` is already the framework's shared instance, so the container just hands it out. |
| `MainViewModel` | Transient | A fresh view model per page instance. |
| `MainPage` | Transient | A fresh page per resolution. |

> Microsoft's DI guidance is that every type involved must be registered: a page that takes a view model needs
> both registered, and a view model that takes a service needs that service registered too.
> This app has no Shell, so there is no route-based navigation to resolve pages automatically. Instead, `App`
> takes `MainPage` as a constructor argument and `CreateWindow` hands it to the `Window`.

### Binding and command pipeline (what the source generators produce)

```
[ObservableProperty]                     [RelayCommand]
public partial string SelectedFileName   private async Task PickFileAsync()
          |                                        |
   (source generator)                       (source generator)
          v                                        v
 property with INotifyPropertyChanged      IAsyncRelayCommand PickFileCommand
 change notifications                      (an ICommand the Button binds to)
          |                                        |
          +--------------- XAML bindings ----------+
                 compiled at build time (x:DataType)
```

- The `[RelayCommand]` method returns `Task`, so the toolkit generates an async command. The toolkit's
  analyzer warns (MVVMTK0039) if such a method is `async void`.
- Types that use these generators must be `partial`, which is why `MainViewModel` is declared `partial`.
- `x:DataType="vm:MainViewModel"` on the page turns on **compiled bindings**. Typos in binding paths become
  build errors or warnings instead of silent runtime failures.

---

## Project layout

```
FilePickerMaui/
|-- FilePickerMaui.csproj        Single-project MAUI config, target frameworks, packages
|-- MauiProgram.cs               Composition root: DI registrations, logging
|-- App.xaml / App.xaml.cs       Application class; CreateWindow() shows MainPage
|-- MainPage.xaml                The only screen (View)
|-- MainPage.xaml.cs             Receives the view model, sets BindingContext
|-- ViewModels/
|   \-- MainViewModel.cs         State + PickFileCommand (ViewModel)
|-- Platforms/
|   |-- Android/                 MainActivity, MainApplication, AndroidManifest.xml (permissions)
|   \-- Windows/                 WinUI app host (App.xaml, App.xaml.cs)
|-- Resources/
|   |-- Styles/                  Colors.xaml, Styles.xaml (template defaults)
|   |-- AppIcon/ , Splash/       App icon and splash resources
|-- Properties/                  Launch settings
\-- README.md
```

`bin/`, `obj/` and `.vs/` are build and IDE output. They are not source.

---

## Component reference

### `MauiProgram.cs`
The composition root. It registers `IFilePicker`, `MainViewModel` and `MainPage`, and adds debug logging in
`DEBUG` builds.

```csharp
builder.Services.AddSingleton<IFilePicker>(FilePicker.Default);
builder.Services.AddTransient<MainViewModel>();
builder.Services.AddTransient<MainPage>();
```

### `App.xaml.cs`
Receives `MainPage` through its constructor and returns `new Window(_mainPage)` from `CreateWindow`.
Creating the first window in `CreateWindow` (rather than setting `Application.MainPage`) is the current MAUI
pattern.

### `MainPage.xaml` / `MainPage.xaml.cs`
A `VerticalStackLayout` holding a `Button` and two `Label`s. The code-behind only does:

```csharp
public MainPage(MainViewModel viewModel)
{
    InitializeComponent();
    BindingContext = viewModel;
}
```

### `ViewModels/MainViewModel.cs`
Holds all behavior:

- `SelectedFileName` starts as `"No file picked"` and doubles as the status message
  (`Cancelled`, `Error: ...`, and so on).
- `ContentType` shows the MIME or content type of the chosen file.
- `PickFileAsync` (exposed as `PickFileCommand`) does the work:

```csharp
var result = await _filePicker.PickAsync(new PickOptions { PickerTitle = "Choose a file" });

if (result is null)            // user cancelled
{
    SelectedFileName = "Cancelled";
    ContentType = string.Empty;
    return;
}

SelectedFileName = result.FileName;
ContentType = result.ContentType ?? string.Empty;
```

Exceptions are handled in two tiers: `TaskCanceledException` (a second pick replaced the first) and a general
`Exception` fallback. Both write to `SelectedFileName`, so no dialog or alert service is needed.

### `Platforms/Android/AndroidManifest.xml`
Declares the storage permissions the picker needs (see [Platform notes](#platform-notes)).

---

## Runtime flow

```
User            MainPage / Button        MainViewModel               IFilePicker / OS
 |  tap "Pick file"  |                        |                             |
 |------------------>|  Execute(PickFileCommand)                            |
 |                   |----------------------->|                             |
 |                   |                        | PickAsync(PickOptions)      |
 |                   |                        |---------------------------->|
 |                   |                        |        native dialog opens  |
 |  choose / cancel  |                        |                             |
 |-------------------------------------------------------------------------->|
 |                   |                        |<----------------------------|
 |                   |                        |  FileResult  |  null        |
 |                   |                        |                             |
 |                   |                        | set SelectedFileName,       |
 |                   |                        | ContentType                 |
 |                   |<-- PropertyChanged ----|                             |
 |  labels update    |                        |                             |
```

All of this runs on the UI thread, because command handlers are invoked from the UI. Microsoft's file picker
docs require the picker to be called on the UI thread, since MAUI handles permission checks automatically.

---

## Design decisions

| Decision | Reason |
|---|---|
| Inject `IFilePicker` instead of calling `FilePicker.Default` in the view model | Keeps the view model free of static platform calls and lets it be unit-tested with a fake `IFilePicker`. |
| `CommunityToolkit.Mvvm` source generators | Removes the `INotifyPropertyChanged` and `ICommand` boilerplate, so the view model shows only the logic. |
| Compiled bindings (`x:DataType`) | Compile-time checking of binding paths and better runtime performance than reflection-based bindings. |
| Errors written to the status property | Barebones feedback without needing a dialog or navigation service. |
| No Shell, no navigation | The app has a single screen, so none of that infrastructure is needed. |
| iOS and Mac Catalyst removed | Building them needs a Mac build host, and there isn't one here. |

---

## Platform notes

### Android
The manifest declares:

```xml
<uses-permission android:name="android.permission.READ_EXTERNAL_STORAGE" android:maxSdkVersion="32" />
<uses-permission android:name="android.permission.READ_MEDIA_AUDIO" />
<uses-permission android:name="android.permission.READ_MEDIA_IMAGES" />
<uses-permission android:name="android.permission.READ_MEDIA_VIDEO" />
```

- Android 12 and lower use `READ_EXTERNAL_STORAGE`, so it is capped at SDK 32.
- Android 13 and higher use the granular `READ_MEDIA_*` permissions to access files that other apps created.
- `INTERNET` and `ACCESS_NETWORK_STATE` come from the project template, not from the file picker.
- `PickOptions.PickerTitle` appears on the initial prompt but not inside the picker dialog itself.
- When filtering by type, use MIME types.
- **Reading files:** `FileResult.FullPath` may be a `content://` URI, which `File.OpenRead` cannot open.
  If you read contents, always use `await result.OpenReadAsync()`.

### Windows
No setup is required. `PickerTitle` is not displayed. When filtering by type, use file extensions
including the dot (for example `.gif`).

### Apple platforms (not configured)
iOS and Mac Catalyst are not part of this project. If you add them back:
- Enable the iCloud capability (iCloud Documents in `Entitlements.plist`).
- A sandboxed Mac Catalyst app released to the Mac App Store needs extra entitlements, or the file picker won't open.
- Filter by type with UTType identifiers.

---

## Build and run

Prerequisites: the .NET SDK that provides `net11.0` and the .NET MAUI workload (`dotnet workload list` should show `maui`).

```powershell
# Windows
dotnet build -f net11.0-windows10.0.19041.0
dotnet build -f net11.0-windows10.0.19041.0 -t:Run

# Android (needs the Android SDK and an emulator or device)
dotnet build -f net11.0-android
dotnet build -f net11.0-android -t:Run
```

Visual Studio users can open the project and pick **Windows Machine** or an **Android Emulator** as the debug target.

Both the Windows and Android builds compiled cleanly when this project was created. The app itself has not been
launched or exercised end to end.

---

## Extending the app

Small, MVVM-friendly next steps:

- **Filter file types.** Set `PickOptions.FileTypes`. The built-ins are `FilePickerFileType.Images`, `Png` and
  `Videos`. Custom types use a `FilePickerFileType` built from a dictionary keyed by `DevicePlatform`, with a
  different filter format per platform (MIME types on Android, extensions on Windows).
- **Pick several files.** Use `PickMultipleAsync`. It returns an empty collection on cancel, not `null`.
- **Read the file.** Call `await result.OpenReadAsync()` and copy to your own storage if you need it later.
- **Test the view model.** Write a fake `IFilePicker` that returns a canned `FileResult` or `null`, then assert on
  `SelectedFileName` after executing `PickFileCommand`.
- **Wrap the picker.** If you want the view model to stay free of MAUI types, add your own `IFileService` and
  register it instead of `IFilePicker`.

---

## References

Microsoft Learn:
- File picker: https://learn.microsoft.com/dotnet/maui/platform-integration/storage/file-picker
- `IFilePicker.PickAsync`: https://learn.microsoft.com/dotnet/api/microsoft.maui.storage.ifilepicker.pickasync
- `IFilePicker.PickMultipleAsync`: https://learn.microsoft.com/dotnet/api/microsoft.maui.storage.ifilepicker.pickmultipleasync
- Dependency injection in .NET MAUI: https://learn.microsoft.com/dotnet/maui/fundamentals/dependency-injection
- Single project and app entry point: https://learn.microsoft.com/dotnet/maui/fundamentals/single-project
- Window and `CreateWindow`: https://learn.microsoft.com/dotnet/maui/user-interface/controls/window
- Compiled bindings: https://learn.microsoft.com/dotnet/maui/fundamentals/data-binding/compiled-bindings
- MVVM Toolkit source generators: https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/generators/overview
- `RelayCommand` attribute: https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/generators/relaycommand
