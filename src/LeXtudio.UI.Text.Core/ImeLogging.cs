using System;
using System.IO;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// Controls IME diagnostics output for TextCore adapters.
    /// Logging is off by default. Turn it on at runtime with <see cref="Enable"/>, or before the process starts with
    /// the environment variable <c>TEXTCORE_DEBUG_IME=1</c> (<c>UNOEDIT_DEBUG_IME=1</c> is still read, for hosts that
    /// set the old name).
    /// </summary>
    public static class ImeLogging
    {
        /// <summary>The environment variable that turns logging on when set to <c>1</c>.</summary>
        public const string EnvironmentVariable = "TEXTCORE_DEBUG_IME";

        private const string LegacyEnvironmentVariable = "UNOEDIT_DEBUG_IME";

        private static readonly object s_lock = new();
        private static bool s_enabled = IsSet(EnvironmentVariable) || IsSet(LegacyEnvironmentVariable);

        public static bool Enabled
        {
            get => s_enabled;
            set => s_enabled = value;
        }

        /// <summary>The log file, <c>textcore_ime.log</c> in the user's temporary directory.</summary>
        public static string LogPath { get; } = Path.Combine(Path.GetTempPath(), "textcore_ime.log");

        public static void Enable() => Enabled = true;

        public static void Disable() => Enabled = false;

        public static void Reset()
        {
            lock (s_lock)
            {
                if (File.Exists(LogPath))
                {
                    File.Delete(LogPath);
                }
            }
        }

        /// <summary>Appends one line, stamped with the time and the part of TextCore that wrote it.</summary>
        internal static void Log(string source, string message)
        {
            if (!s_enabled)
            {
                return;
            }

            AppendLine($"{DateTime.Now:HH:mm:ss.fff} [{source}] {message}");
        }

        internal static void AppendLine(string line)
        {
            if (!s_enabled)
            {
                return;
            }

            try
            {
                lock (s_lock)
                {
                    File.AppendAllText(LogPath, line + Environment.NewLine);
                }
            }
            catch
            {
                // Diagnostics must never break text input.
            }
        }

        private static bool IsSet(string name) =>
            string.Equals(Environment.GetEnvironmentVariable(name), "1", StringComparison.Ordinal);
    }
}
