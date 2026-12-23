using System;
using CoreGraphics;
using UIKit;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// iOS adapter: a view that shows nothing, inside the view that draws the text, is the keyboard's first responder
    /// and answers UITextInput for it.
    /// </summary>
    internal sealed class IosTextInputAdapter : IPlatformTextInputAdapter
    {
        private readonly TouchKeyboardSession _session;
        private readonly IosTextInputView _input;
        private bool _focused;
        private bool _disposed;

        public IosTextInputAdapter(UIView view, CoreTextEditContext context)
        {
            _session = new TouchKeyboardSession(context);
            _input = new IosTextInputView(context, _session);
            view.AddSubview(_input);
        }

        public UIView InputView => _input;

        /// <summary>A view, not a window handle, takes the keyboard on iOS.</summary>
        public bool Attach(nint windowHandle, nint displayHandle, CoreTextEditContext context) => false;

        // In points from the top left of the host's view, where the input view's own origin is.
        public void NotifyCaretRectChanged(double x, double y, double width, double height, double scale) =>
            _input.Caret = new CGRect(x, y, Math.Max(1, width), Math.Max(1, height));

        public void NotifySelectionChanged(CoreTextRange range)
        {
            if (_focused)
            {
                _session.OnSelectionChanged(range);
            }
        }

        public void NotifyTextChanged()
        {
            if (_focused)
            {
                _session.OnHostChanged();
            }
        }

        public void NotifyFocusEnter()
        {
            if (_disposed)
            {
                return;
            }

            bool composing = _session.IsComposing;
            _session.Start();
            _focused = true;
            if (_input.IsFirstResponder)
            {
                // Another element of the same view. Text composed in the one before stays there; the keyboard would
                // type it again into this one.
                if (composing)
                {
                    _input.RestartKeyboard();
                }

                // The kind of keyboard is read when it attaches.
                _input.ReloadInputViews();
            }
            else
            {
                _input.TakesKeyboard = true;
                _input.BecomeFirstResponder();
            }
        }

        public void NotifyFocusLeave()
        {
            if (!_focused)
            {
                return;
            }

            _focused = false;
            _session.EndComposition();
            _input.TakesKeyboard = false;
            _input.ResignFirstResponder();
        }

        public bool EndComposition()
        {
            if (_session.IsComposing)
            {
                _session.EndComposition();
                _input.RestartKeyboard();
            }

            return true;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                NotifyFocusLeave();
                _disposed = true;
                _input.RemoveFromSuperview();
                _input.Dispose();
            }
        }
    }
}
