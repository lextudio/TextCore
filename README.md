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
- On Android, it gives the view that draws the text the `InputConnection` the on-screen keyboard talks to.
- On iOS, it adds an invisible view that is the keyboard's first responder and answers `UITextInput` for the host's text.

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
  - `FormatUpdating` — on Android and iOS, the range of the text being composed, for the host to underline. An element that draws its own text can implement `ICoreTextCompositionTarget`, and the host passes it the length.
  - `CommandReceived` — receives platform command selectors (e.g. AppKit `doCommandBySelector:` strings).

Lifecycle methods:

- `bool AttachToWindowHandle(nint windowHandle, nint displayHandle = 0)` — attach to a native window. On macOS pass an `NSWindow*`; on Windows pass an `HWND`; on Linux/X11 pass the X11 Window id and the X11 Display pointer.
- `bool AttachToWaylandSurface(nint waylandDisplay, nint waylandSurface)` — on Linux, attach to a native Wayland window instead: the host's `wl_display*` and the window's `wl_surface*`.
- `Task<bool> AttachToBrowserElementAsync(string? elementSelector = null)` — in a browser, attach to the page instead:
  the selector finds the element the host draws into (its canvas), and caret positions are relative to it, in CSS
  pixels. See "In a browser" below.
- `void AttachToView(View view)` on Android and `UIView AttachToView(UIView view)` on iOS — attach to the view that draws
  the text. See "On Android and iOS" below.
- `void NotifyCaretRectChanged(double x, double y, double width, double height)` — the caret in window-relative logical coordinates (from the top left of the window's content); the input method places its candidate window there.
- `void NotifySelectionChanged(CoreTextRange range)` — the editor's selection, where the next composition starts. Call it whenever the caret moves: on macOS,
  Android and iOS a caret that leaves the text being composed ends the composition.
- `void NotifyTextChanged(CoreTextRange modifiedRange, int newLength, CoreTextRange newSelection)` — the host changed its
  text itself: an undo, a paste, a formatter.
- `bool EndComposition()` — end a composition where it is; the composed text stays. The adapters for Windows, Linux and the
  browser cannot do it yet and return `false`.
- `void NotifyFocusEnter()` / `void NotifyFocusLeave()`.
- `void Dispose()`.

- `bool IsReadOnly` — a read-only context has no input method and gets no `TextUpdating`.

A host that cannot apply an update leaves its text alone and sets `e.Result = CoreTextTextUpdatingResult.Failed`. The input
method then goes on from the text as it is.

The names and shapes are those of `Windows.UI.Text.Core`; `AttachTo…`, `NotifyCaretRectChanged`, `EndComposition`,
`CommandReceived` and the properties for on-screen keyboards are this package's own. One difference in behavior: nothing waits
for a deferral, so answer before the handler returns.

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

### On Android and iOS

```csharp
var ctx = CoreTextServicesManager.GetForCurrentView().CreateEditContext();
ctx.TextRequested += (s, e) => e.Request.Text = GetText();        // leave it out if the keyboard must not see the text
ctx.SelectionRequested += (s, e) => { e.Request.StartCaretPosition = start; e.Request.EndCaretPosition = end; };
ctx.SelectionUpdating += (s, e) => Select(e.NewStart, e.NewLength);
ctx.TextUpdating += (s, e) => ReplaceText(e.Range, e.NewText, e.NewSelection);
ctx.FormatUpdating += (s, e) => Underline(e.Range);
ctx.CommandReceived += (s, e) => e.Handled = Execute(e.Command);  // deleteBackward:, deleteForward:, insertNewline:
ctx.AttachToView(view);

ctx.InputScope = CoreTextInputScope.Text;                         // what an editor of the view wants, before its focus
ctx.IsTextPredictionEnabled = true;
ctx.AcceptsReturn = false;
ctx.NotifyFocusEnter();                                           // shows the keyboard
```

- One context serves all the editors a view draws. When the focus moves between them, set the properties and call
  `NotifyFocusEnter` again without `NotifyFocusLeave`: the keyboard stays and adapts.
- A keyboard corrects words only if it sees the text around the caret, so `TextRequested` decides that. Without it, or for
  `CoreTextInputScope.Password`, the keyboard knows only what it composes itself.
- `InputPaneDisplayPolicy.Manual` leaves showing and hiding the keyboard to the host.
- On Android the view must be focusable in touch mode, return true from `OnCheckIsTextEditor` while an editor has the
  focus, and return `ctx.CreateInputConnection(outAttrs)` from `OnCreateInputConnection`.
- On iOS the caret rectangle is in points relative to the view.
- Hardware keys, the edit menu and selection handles stay with the host.
- `samples/PhoneProbe` does all of this on both platforms.

## License

This project is licensed under the MIT License. See the [LICENSE](LICENSE) file for details.

## Copyright

(c) 2026 LeXtudio Inc. All rights reserved.
