# BrowserProbe

A page that tries `LeXtudio.UI.Text.Core` in a browser. It draws a one-line editor into a canvas, keeps the text and
the selection in C#, and gets typed and composed text from a `CoreTextEditContext` attached with
`AttachToBrowserElementAsync("#editor")`. The browser's console shows each event the context raises.

```bash
dotnet run --project samples/BrowserProbe
```

Open the address it prints, click the box and type. With an input method (pinyin, kana, hangul) the text being
composed is underlined, and the candidate window opens at the caret.

`?caret=start` makes the probe a host that puts the caret where it wants (it keeps it at the start) and reports it
with `NotifySelectionChanged` while it handles `TextUpdating`. Typing `abc` then gives `cba`: the context takes the
selection the host reports over the one it expected.
