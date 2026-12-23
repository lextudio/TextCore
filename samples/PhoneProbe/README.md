# PhoneProbe

A phone application that draws its own text and takes it from the on-screen keyboard through `CoreTextEditContext`. It has
three editors in one view:

- Prose: the keyboard sees the text and may suggest, correct and capitalize.
- Code: the keyboard sees only what it composes itself; Return starts a new line.
- Password.

Tap an editor to type, and tap inside its text to move the caret. The text being composed is underlined. Every change is
logged as a line starting with `PHONEPROBE`.

```bash
dotnet build samples/PhoneProbe -f net10.0-android -t:Install
dotnet build samples/PhoneProbe -f net10.0-ios
xcrun simctl install booted samples/PhoneProbe/bin/Debug/net10.0-ios/iossimulator-arm64/PhoneProbe.app
```
