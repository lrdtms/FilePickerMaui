# FilePickerMaui

Minimal .NET MAUI (net11) demo of `IFilePicker.PickAsync(PickOptions)` with MVVM (CommunityToolkit.Mvvm).
Targets: Android and Windows only (iOS/MacCatalyst removed; no Mac host available).

Notes
- Windows: no setup needed. Android: READ_EXTERNAL_STORAGE (MaxSdk 32) and READ_MEDIA_* are declared in AndroidManifest.xml.
- iOS/MacCatalyst (not configured here): to use iCloud-backed files you need the iCloud entitlement/capability
  (Entitlements.plist) and a provisioning profile that includes it; MacCatalyst also needs the App Sandbox
  "User Selected File" entitlement.
- If you read contents, use `FileResult.OpenReadAsync()`, never `File.OpenRead(FullPath)` (FullPath may be a content:// URI on Android).
"# FilePickerMaui" 
