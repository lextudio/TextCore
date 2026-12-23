using CoreGraphics;
using Foundation;
using LeXtudio.UI.Text.Core;
using UIKit;

UIApplication.Main(args, null, typeof(AppDelegate));

[Register("AppDelegate")]
public sealed class AppDelegate : UIApplicationDelegate
{
}

[Register("SceneDelegate")]
public sealed class SceneDelegate : UIResponder, IUIWindowSceneDelegate
{
    [Export("window")]
    public UIWindow? Window { get; set; }

    [Export("scene:willConnectToSession:options:")]
    public void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        var controller = new UIViewController();
        controller.View!.BackgroundColor = UIColor.White;
        controller.View.AddSubview(new ProbeView
        {
            Frame = controller.View.Bounds,
            AutoresizingMask = UIViewAutoresizing.FlexibleDimensions,
        });
        Window = new UIWindow((UIWindowScene)scene) { RootViewController = controller };
        Window.MakeKeyAndVisible();
    }
}

public sealed class ProbeView : UIView
{
    private const float Left = 16;
    private const float Top = 100;
    private const float Row = 60;
    private readonly ProbeEditors _editors;
    private readonly UIStringAttributes _font = new() { Font = UIFont.SystemFontOfSize(20), ForegroundColor = UIColor.Black };

    public ProbeView()
    {
        BackgroundColor = UIColor.White;
        ContentMode = UIViewContentMode.Redraw;
        CoreTextEditContext context = CoreTextServicesManager.GetForCurrentView().CreateEditContext();
        _editors = new ProbeEditors(context, SetNeedsDisplay);
        context.AttachToView(this);
    }

    private nfloat Width(string text) => new NSString(text).GetSizeUsingAttributes(_font).Width;

    public override void TouchesEnded(NSSet touches, UIEvent? evt)
    {
        CGPoint point = ((UITouch)touches.AnyObject!).LocationInView(this);
        int row = (int)Math.Floor((point.Y - Top) / Row);
        if (row >= 0 && row < _editors.Items.Length)
        {
            ProbeEditor editor = _editors.Items[row];
            int caret = 0;
            while (caret < editor.Display.Length && Left + Width(editor.Display[..(caret + 1)]) <= point.X)
            {
                caret++;
            }

            _editors.Tap(editor, caret);
        }
    }

    public override void Draw(CGRect rect)
    {
        for (int i = 0; i < _editors.Items.Length; i++)
        {
            ProbeEditor editor = _editors.Items[i];
            float y = Top + i * Row;
            new NSString(editor.Name).DrawString(new CGPoint(Left, y), new UIStringAttributes { Font = UIFont.SystemFontOfSize(11), ForegroundColor = UIColor.Gray });
            new NSString(editor.Display).DrawString(new CGPoint(Left, y + 16), _font);
            nfloat start = Left + Width(editor.Display[..editor.CompositionStart]);
            UIColor.Blue.SetFill();
            UIGraphics.RectFill(new CGRect(start, y + 42, Left + Width(editor.Display[..editor.CompositionEnd]) - start, 2));
            if (editor == _editors.Current)
            {
                nfloat caret = Left + Width(editor.Display[..editor.End]);
                UIColor.Red.SetFill();
                UIGraphics.RectFill(new CGRect(caret, y + 16, 2, 26));
                _editors.Context.NotifyCaretRectChanged(caret, y + 16, 2, 26);
            }
        }
    }
}
