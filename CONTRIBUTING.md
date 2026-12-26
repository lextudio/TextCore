# Contributing — Building from source

This project is distributed as a NuGet package for normal consumption. Building from source is an advanced workflow intended for contributors or integrators who need to modify the library or produce packages. The library is fully managed: it ships no native assets on any platform.

## As a source dependency (advanced)

You can include the project directly in your workspace and reference it from your application using a `ProjectReference`:

```xml
<ProjectReference Include="../path/to/src/LeXtudio.UI.Text.Core.csproj" />
```

If you prefer to keep the repository separate, add it as a submodule in your consumer repository:

```bash
git submodule add https://github.com/lextudio/TextCore.Uno.git external/coretext
git submodule update --init --recursive
```

## How each platform is reached

- Windows: IMM32 through P/Invoke, on the host's `HWND` (its window procedure is subclassed).
- macOS: the Objective-C runtime (`libobjc`) only. The adapter takes over the NSTextInputClient methods of the
  window's content view class, so it works with any toolkit whose view implements NSTextInputClient (GLFW, SDL,
  Uno Platform). No helper library is built or loaded.
- Linux/X11: `libX11` plus IBus over a managed D-Bus connection.
- Linux/Wayland: `libwayland-client` and the text-input-unstable-v3 protocol, on a private event queue of the
  host's `wl_display`.
- Browser (WebAssembly): `[JSImport]` into a script that is a string in `BrowserTextInputAdapter.cs`, imported as a
  `data:` module, so the package carries no static web asset. The assembly stays a plain `net10.0` one; the adapter
  is chosen at run time (`OperatingSystem.IsBrowser()`). A page whose Content-Security-Policy forbids `data:` scripts
  cannot load it.

- Android (`net10.0-android`, `Android/`): a `BaseInputConnection` for the host's view.
- iOS (`net10.0-ios`, `iOS/`): an invisible `UIView` that implements `UITextInput`.
- Both phones share `TouchKeyboardSession.cs`, which turns what a keyboard asks for into the context's events. It has no
  platform code, so `dotnet run --project tests/LeXtudio.UI.Text.Core.Tests` tests it anywhere.

The phone assemblies need the `android` and `ios` workloads; Linux builds without the iOS one. Without the workloads, build
with `-p:TextCoreDesktopOnly=true`. A release is packed on Windows, because the package contains all three assemblies.

Diagnostics: set `TEXTCORE_DEBUG_IME=1` (or call `ImeLogging.Enable()`) to log to `textcore_ime.log` in the
temporary directory.

## Staying close to Microsoft's API

The `CoreText*` types follow `Windows.UI.Text.Core` of the Windows SDK. `api-compat/check.sh` measures how closely: it
compares the public API with Microsoft's, member by member, writes the differences to `artifacts/api-compat/textcore-gap.md`
and fails when the score is lower than `api-compat/floor.txt`. It reads declarations only and says nothing about behaviour.

- Run it after a change to a public type. When the score rises, raise the floor to it.
- It needs the maintainers' `vseditor-apigap` tool (its folder is the script's argument) and the package
  `Microsoft.Windows.SDK.NET.Ref` in the version `api-compat/gap.json` names, in the NuGet cache. So it is a check to run
  by hand, not one of the workflow.
- `gap.json` also says which types stand in for Windows types outside that namespace, such as `CoreTextRect` for
  `Windows.Foundation.Rect`.

## Reporting issues and contributions

- Open issues and PRs against https://github.com/lextudio/TextCore.Uno.
- For contributor guidelines, coding style, and release process, follow the parent project's CONTRIBUTING.md (if present) or start a discussion in an issue.

Thank you for contributing!
