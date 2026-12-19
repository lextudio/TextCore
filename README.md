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
- In a browser (WebAssembly), it adds a hidden `textarea` to the page and turns that element's composition and input
  events into the context's events, for a host that draws its own text into a canvas. The script travels inside the
  assembly.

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
- `Task<bool> AttachToBrowserElementAsync(string? elementSelector = null)` — in a browser, attach to the page instead:
  the selector finds the element the host draws into (its canvas), and caret positions are relative to it, in CSS
  pixels. See "In a browser" below.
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

### In a browser

```csharp
var ctx = CoreTextServicesManager.GetForCurrentView().CreateEditContext();
ctx.TextUpdating += (s, e) => ReplaceText(e.Range, e.NewText);   // typed, composed and committed text
ctx.CompositionStarted += (s, e) => ShowCompositionUnderline();
ctx.CompositionCompleted += (s, e) => HideCompositionUnderline();
await ctx.AttachToBrowserElementAsync("#canvas");

ctx.NotifyFocusEnter();                       // a text field of yours got the focus: the textarea takes the keyboard
ctx.NotifySelectionChanged(selection);        // where the next text goes
ctx.NotifyCaretRectChanged(x, y, 1, height);  // CSS pixels from the canvas's top left
```

- While the context has the focus, the hidden textarea is the page's active element. Key events arrive on it and
  bubble to the document, so listen for `keydown` on the document or the window, not on the canvas.
- A key your `keydown` handler cancels (`preventDefault`) produces no text here. A key you let through arrives as
  `TextUpdating`, and Backspace, Delete and Enter as `CommandReceived` (`deleteBackward:`, `deleteForward:`,
  `insertNewline:`). Do not cancel a `keydown` whose `isComposing` is true or whose `key` is `Process`: it belongs
  to the input method.
- Paste, copy and cut stay the page's own `paste`, `copy` and `cut` events, which also arrive on the textarea.
- `FocusRemoved` is raised when the page takes the focus away (a click on another element, another tab).
- `samples/BrowserProbe` is a small page that does all of this: `dotnet run --project samples/BrowserProbe`.

## License

This project is licensed under the MIT License. See the [LICENSE](LICENSE) file for details.

## Copyright

(c) 2026 LeXtudio Inc. All rights reserved.
