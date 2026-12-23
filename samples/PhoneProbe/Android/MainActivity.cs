using Android.App;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Views.InputMethods;
using LeXtudio.UI.Text.Core;

[Activity(Label = "PhoneProbe", MainLauncher = true, Exported = true, Name = "com.lextudio.textcore.phoneprobe.MainActivity",
    WindowSoftInputMode = SoftInput.AdjustResize, Theme = "@android:style/Theme.DeviceDefault.Light.NoActionBar")]
public sealed class MainActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        SetContentView(new ProbeView(this));
    }
}

public sealed class ProbeView : View
{
    private readonly ProbeEditors _editors;
    private readonly float _dip;
    private readonly Paint _text = new(PaintFlags.AntiAlias) { Color = Color.Black };
    private readonly Paint _small = new(PaintFlags.AntiAlias) { Color = Color.Gray };
    private readonly Paint _caret = new() { Color = Color.Red };
    private readonly Paint _underline = new() { Color = Color.Blue };

    public ProbeView(Context context)
        : base(context)
    {
        _dip = context.Resources!.DisplayMetrics!.Density;
        _text.TextSize = 20 * _dip;
        _small.TextSize = 11 * _dip;
        Focusable = true;
        FocusableInTouchMode = true;
        SetBackgroundColor(Color.White);
        CoreTextEditContext edit = CoreTextServicesManager.GetForCurrentView().CreateEditContext();
        _editors = new ProbeEditors(edit, Invalidate);
        edit.AttachToView(this);
    }

    private float Left0 => 16 * _dip;

    private float RowTop(int row) => (100 + row * 60) * _dip;

    public override bool OnCheckIsTextEditor() => _editors.Current.Name != "none";

    public override IInputConnection? OnCreateInputConnection(EditorInfo? outAttrs) => _editors.Context.CreateInputConnection(outAttrs);

    public override bool OnKeyDown(Keycode keyCode, KeyEvent? e)
    {
        string? command = keyCode switch
        {
            Keycode.Del => "deleteBackward:",
            Keycode.ForwardDel => "deleteForward:",
            Keycode.Enter => "insertNewline:",
            _ => null,
        };
        return command != null ? _editors.Execute(command) : base.OnKeyDown(keyCode, e);
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e?.Action == MotionEventActions.Up)
        {
            for (int row = 0; row < _editors.Items.Length; row++)
            {
                if (e.GetY() >= RowTop(row) && e.GetY() < RowTop(row + 1))
                {
                    ProbeEditor editor = _editors.Items[row];
                    int caret = 0;
                    while (caret < editor.Display.Length && Left0 + _text.MeasureText(editor.Display[..(caret + 1)]) <= e.GetX())
                    {
                        caret++;
                    }

                    _editors.Tap(editor, caret);
                }
            }
        }

        return true;
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        for (int row = 0; row < _editors.Items.Length; row++)
        {
            ProbeEditor editor = _editors.Items[row];
            float top = RowTop(row);
            canvas.DrawText(editor.Name, Left0, top + 12 * _dip, _small);
            canvas.DrawText(editor.Display, Left0, top + 36 * _dip, _text);
            canvas.DrawRect(Left0 + _text.MeasureText(editor.Display[..editor.CompositionStart]), top + 42 * _dip,
                Left0 + _text.MeasureText(editor.Display[..editor.CompositionEnd]), top + 44 * _dip, _underline);
            if (editor == _editors.Current)
            {
                float x = Left0 + _text.MeasureText(editor.Display[..editor.End]);
                canvas.DrawRect(x, top + 16 * _dip, x + 2 * _dip, top + 42 * _dip, _caret);
            }
        }
    }
}
