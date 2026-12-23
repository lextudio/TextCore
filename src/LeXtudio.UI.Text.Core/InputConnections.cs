using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>Which of the connections that a view gave to the Android keyboards may still edit.</summary>
    /// <remarks>
    /// Being the latest one is no criterion: when the user chooses another input method, Android asks for two connections
    /// and drops the second one without a word. The keyboard goes on with the first.
    /// </remarks>
    internal sealed class InputConnections
    {
        private Entry? _latest;
        private int _generation;

        /// <summary>A connection was made since the last <see cref="Disconnect"/>.</summary>
        public bool Any => _latest is not null;

        public Entry Open() => _latest = new Entry(this);

        /// <summary>The focus moves or the keyboard has to start again: late calls of the connections so far do nothing.</summary>
        public void Disconnect()
        {
            _generation++;
            _latest = null;
        }

        internal sealed class Entry
        {
            private readonly InputConnections _owner;
            private readonly int _generation;
            private bool _closed;

            internal Entry(InputConnections owner)
            {
                _owner = owner;
                _generation = owner._generation;
            }

            public bool IsOpen => !_closed && _generation == _owner._generation;

            /// <summary>
            /// Android closes the connection; <paramref name="close"/> is its own part, which ends the composition. The
            /// connection may do that only when no other one was made, as the input method may go on composing in that one.
            /// </summary>
            public void Close(Action close)
            {
                _closed = _closed || !ReferenceEquals(_owner._latest, this);
                try
                {
                    close();
                }
                finally
                {
                    _closed = true;
                }
            }
        }
    }
}
