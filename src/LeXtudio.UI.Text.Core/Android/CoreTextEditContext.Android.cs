using System;
using Android.Views;
using Android.Views.InputMethods;

namespace LeXtudio.UI.Text.Core
{
    public sealed partial class CoreTextEditContext
    {
        /// <summary>
        /// Attach this context to the view that draws the text, so the on-screen keyboard and its input method edit it.
        /// Use it instead of <see cref="AttachToWindowHandle"/>. The view must be focusable in touch mode, return true
        /// from <c>OnCheckIsTextEditor</c> while an editor in it has the focus, and return
        /// <see cref="CreateInputConnection"/> from <c>OnCreateInputConnection</c>. Keys without text arrive at the
        /// view's <c>OnKeyDown</c> and <c>OnKeyUp</c>. All events are raised on the view's thread.
        /// </summary>
        /// <remarks>
        /// Call <see cref="NotifyFocusEnter"/> again, without <see cref="NotifyFocusLeave"/>, when the focus moves to
        /// another editor in the same view: the keyboard stays and adapts to it.
        /// </remarks>
        public void AttachToView(View view)
        {
            ArgumentNullException.ThrowIfNull(view);
            _adapter.Dispose();
            _adapter = new AndroidTextInputAdapter(view, this);
        }

        /// <summary>The connection for the view's <c>OnCreateInputConnection</c>, or null while the context has no focus.</summary>
        public IInputConnection? CreateInputConnection(EditorInfo? outAttrs) =>
            (_adapter as AndroidTextInputAdapter)?.CreateInputConnection(outAttrs);
    }
}
