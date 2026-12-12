# TextCore — UI-agnostic Cross-Platform Core Text APIs

TextCore offers a small, stable set of CoreText/IME primitives editor hosts
can use to implement platform text input and IME support without depending on
Uno Platform, WPF, or any other UI framework. It exposes a managed `CoreText*`
API surface and uses different approaches for platform integration:

- On Windows, it uses the Win32 IME APIs (user32/imm32) via P/Invoke.
- On macOS, it talks to AppKit through the Objective-C runtime: it takes over the NSTextInputClient methods of the
  window's content view, so it works with GLFW, SDL, Uno Platform or any other view that implements NSTextInputClient.
  It ships no native helper library.
- On Linux, it uses `libX11` via P/Invoke for X11 calls and communicates with
  IBus over D-Bus using a built-in managed DBus-over-socket implementation
  (no libibus/libdbus P/Invoke).
- On Linux with a native Wayland window, it uses `libwayland-client` and the text-input-unstable-v3 protocol, through
  which GNOME, KDE, sway and other compositors pass on the session's input method.

The package has no dependency on Uno Platform. The repository keeps its historical name, `TextCore.Uno`.

## Quick start

- Install the NuGet package:

```bash
dotnet add package LeXtudio.UI.Text.Core
```

- Or add a `PackageReference` to your project file:

```xml
<PackageReference Include="LeXtudio.UI.Text.Core" Version="1.*" />
```

For advanced workflows (consuming from source, or producing packages) see `CONTRIBUTING.md`.

## API overview

- `CoreTextServicesManager.GetForCurrentView()` — factory; call `CreateEditContext()` to get a `CoreTextEditContext`.
- `CoreTextEditContext` — central event hub. Important events:
  - `TextRequested`
  - `TextUpdating`
  - `SelectionRequested`
  - `SelectionUpdating`
  - `LayoutRequested`
  - `CompositionStarted` / `CompositionCompleted` / `FocusRemoved`
  - `CommandReceived` — receives platform command selectors (e.g. AppKit `doCommandBySelector:` strings).

Lifecycle methods:

- `bool AttachToWindowHandle(nint windowHandle, nint displayHandle = 0)` — attach to a native window. On macOS pass an `NSWindow*`; on Windows pass an `HWND`; on Linux/X11 pass the X11 Window id and the X11 Display pointer.
- `bool AttachToWaylandSurface(nint waylandDisplay, nint waylandSurface)` — on Linux, attach to a native Wayland window instead: the host's `wl_display*` and the window's `wl_surface*`.
- `void NotifyCaretRectChanged(double x, double y, double width, double height)` — the caret in window-relative logical coordinates (from the top left of the window's content); the input method places its candidate window there.
- `void NotifySelectionChanged(CoreTextRange range)` — the editor's selection, where the next composition starts.
- `void NotifyFocusEnter()` / `void NotifyFocusLeave()`.
- `void Dispose()`.

### Minimal usage example

```csharp
var manager = CoreTextServicesManager.GetForCurrentView();
var ctx = manager.CreateEditContext();

ctx.TextRequested += (s, e) => e.Request.Text = GetDocumentText();
ctx.TextUpdating += (s, e) => ApplyEdit(e.NewText);
ctx.CommandReceived += (s, e) => {
  if (e.Command == "deleteBackward:") { Backspace(); e.Handled = true; }
};

ctx.AttachToWindowHandle(hwnd);
ctx.NotifyCaretRectChanged(x, y, w, h);
// ...
ctx.Dispose();
```

## License

This project is licensed under the MIT License. See the [LICENSE](LICENSE) file for details.

## Copyright

(c) 2026 LeXtudio Inc. All rights reserved.
