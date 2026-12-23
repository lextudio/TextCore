using System;
using UIKit;

namespace LeXtudio.UI.Text.Core
{
    public sealed partial class CoreTextEditContext
    {
        /// <summary>
        /// Attach this context to the view that draws the text, so the on-screen keyboard and its input method edit it.
        /// Use it instead of <see cref="AttachToWindowHandle"/>. The adapter adds an invisible view to it that is the
        /// first responder between <see cref="NotifyFocusEnter"/> and <see cref="NotifyFocusLeave"/>; key presses and
        /// menu commands it does not take go on to <paramref name="view"/>. Caret positions are points relative to
        /// <paramref name="view"/>. All calls belong on the main thread, where the events are raised.
        /// </summary>
        /// <remarks>
        /// Call <see cref="NotifyFocusEnter"/> again, without <see cref="NotifyFocusLeave"/>, when the focus moves to
        /// another editor in the same view: the keyboard stays and adapts to it.
        /// </remarks>
        /// <returns>The invisible view, for what UIKit asks the first responder, such as its <c>TextInputMode</c>.</returns>
        public UIView AttachToView(UIView view)
        {
            ArgumentNullException.ThrowIfNull(view);
            _adapter.Dispose();
            var adapter = new IosTextInputAdapter(view, this);
            _adapter = adapter;
            return adapter.InputView;
        }
    }
}
