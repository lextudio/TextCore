# Changelog

All notable changes to this project are documented in this file. This project follows the "Keep a Changelog" format.

## [Unreleased]

### 2.0: the shape of `Windows.UI.Text.Core`

The public types now follow Microsoft's in all but seven members (`api-compat/check.sh`: 95.9 %, before 24.1 %). Programs
compiled against 1.x must be compiled again.

- Breaking: `CoreTextRange` and `CoreTextRect` are structs, so a range on a property is set as a whole:
  `e.Request.Range = new(start, end)`. The numbers of `CoreTextInputScope` are those of Windows. The event arguments and
  requests are sealed.
- `CoreTextInputScope` has all values of Windows. Android, iOS and Wayland choose the keyboard by them; new are plain digits,
  PINs, private text and search. On Wayland, `Number` now asks for numbers instead of digits only.
- `Result` on `TextUpdating` and `SelectionUpdating`: a host that refuses an update sets `Failed`, and the input method goes
  on from the text as it is.
- `IsReadOnly`: no input method, no on-screen keyboard and no `TextUpdating` for a read-only context.
- `CompositionCompleted` tells what the composition left and what was typed for it (`CompositionSegments`).
- `LayoutBoundsVisualPixels`: a host can answer `LayoutRequested` relative to its window.
- New as well: `Name`, `NotifyFocusLeaveCompleted`, `Reason` and `Result` on `FormatUpdating`, `IsCanceled`, `GetDeferral`,
  `CoreTextServicesConstants.HiddenCharacter`.
- Input methods want their answer at once, so nothing waits for a deferral: a request with an open one goes on without the
  answer, and its `IsCanceled` is true.
- Not there: the input language, and the colors and the kind of underline of `FormatUpdating`.

### Earlier

- Added Android and iOS support through `CoreTextEditContext.AttachToView`, with composition, correction of words, passwords
  and the kinds of keyboard. New for it: `IsTextPredictionEnabled`, `AcceptsReturn`, `InputPaneDisplayPolicy`,
  `FormatUpdating`, `NotifyTextChanged` and `CoreTextInputScope.Password`. The package now has `net10.0-android` and
  `net10.0-ios` assemblies.
- macOS: a caret that leaves the text being composed ends the composition. Before, the composed text stayed and the chosen
  candidate was inserted at the new place as well. Hosts report the caret with `NotifySelectionChanged`.
- Added `EndComposition`, on macOS, Android and iOS.
- Added the interface `ICoreTextCompositionTarget`: a host tells an element whose text it does not know how much of the text
  before the caret is being composed, so that the element can underline it.
- macOS: several contexts can share a window. Of those with the focus, the last one attached gets the text. Before, only
  the last one attached was known, and once that was disposed the others got no text either.
- Wayland: leaving the focus ends the composition. Before, the next one started without `CompositionStarted`, and a host
  took its text for final.
- Android: typing goes on after the user chooses another input method. Before, the new one typed nothing until the focus had
  left the element and returned.
- Added browser (WebAssembly) support through `CoreTextEditContext.AttachToBrowserElementAsync`: a hidden `textarea`
  that takes the keyboard and the input method for a host that draws its own text.
- Added Wayland support (text-input-unstable-v3) through `CoreTextEditContext.AttachToWaylandSurface`.
- macOS no longer needs a native library: the adapter uses the Objective-C runtime on the window's own content view,
  so it works with any toolkit (GLFW, SDL, Uno Platform), not only inside an Uno Platform host.
- Diagnostics use `TEXTCORE_DEBUG_IME` and `textcore_ime.log` (`UNOEDIT_DEBUG_IME` is still read).

## [v1.1.0] - 2026-08-06

- Upgrade to Uno Platform 6.6.

## [v1.0.3] - 2026-07-26

- Fixed a crash in UnoEdit.

## [v1.0.2] - 2026-07-26

- Fixed a crash in UnoEdit.

## [v1.0.1] - 2026-07-26

- Applied a workaround for UnoEdit.

## [v1.0.0] - 2026-07-06

- Removed Uno dependency to allow core library usage in non-Uno projects.

## [v0.2.15] - 2026-06-09

- Add theme resource management.

## [v0.2.14] - 2026-05-27

- Removed wrong dependencies for WinUI 3.

## [v0.2.13] - 2026-05-27

- Restored WinUI 3 stub.

## [v0.2.12] - 2026-05-27

- Improved for UnoPropertyGrid theming.

## [v0.2.11] - 2026-05-17

- Enhanced formatting and command integration in text box.

## [v0.2.10] - 2026-05-17

- Added more text box properties.

## [v0.2.9] - 2026-05-17

- Fixed accelerator support.
- Added selection support.
- Fixed a native crash.

## [v0.2.8] - 2026-05-13

- Moved text box control out.

## [v0.2.7] - 2026-05-13

- Added a text box control.

## [v0.2.6] - 2026-04-30

- Downgraded to .NET 9 to widen reach.

## [v0.2.5] - 2026-04-17

- Refactored to better align with Core Text APIs for Windows.

## [v0.2.4] - 2026-04-16

- Fixed more methods.

## [v0.2.3] - 2026-04-16

- Fixed more methods.

## [v0.2.2] - 2026-04-16

- Revised a few methods to match Core Text APIs for Windows.

## [v0.2.1] - 2026-04-15

- Added missing native dependency.

## [v0.2.0] - 2026-04-14

- Added a quick sample with custom text box.

## [v0.1.0] - 2026-04-13

- Initial release.
