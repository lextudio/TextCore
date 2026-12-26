using System;
using System.Collections.Generic;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// Lets a handler finish its answer after it returned; stands in for <c>Windows.Foundation.Deferral</c>.
    /// </summary>
    /// <remarks>
    /// The input methods this package talks to want their answer before the call returns, so nothing waits for a deferral.
    /// A request whose deferral is still open when its handlers have returned goes on without the answer and is canceled:
    /// its <c>IsCanceled</c> says so to the code that was going to answer. Complete the deferral before the handler
    /// returns, or answer without one.
    /// </remarks>
    public sealed class CoreTextDeferral : IDisposable
    {
        /// <summary>Marks the deferral as complete.</summary>
        public void Complete() => IsCompleted = true;

        /// <summary>Gets whether <see cref="Complete"/> has been called.</summary>
        public bool IsCompleted { get; private set; }

        /// <summary>The same as <see cref="Complete"/>.</summary>
        public void Dispose() => Complete();
    }

    /// <summary>The deferrals that the handlers of one request took.</summary>
    internal sealed class CoreTextDeferrals
    {
        private List<CoreTextDeferral>? _taken;

        /// <summary>Whether the request went on without an answer.</summary>
        public bool IsCanceled { get; private set; }

        public CoreTextDeferral Take()
        {
            var deferral = new CoreTextDeferral();
            (_taken ??= new()).Add(deferral);
            return deferral;
        }

        /// <summary>The handlers have returned, and the input method gets what there is now.</summary>
        public void Close() => IsCanceled = _taken?.Exists(static d => !d.IsCompleted) == true;
    }
}
