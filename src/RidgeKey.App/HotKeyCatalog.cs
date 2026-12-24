using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace RidgeKey.App
{
    /// <summary>Supported global hotkey choices, in fallback order.</summary>
    internal static class HotKeyCatalog
    {
        public const string Default = "Ctrl+Alt+Shift+L";

        // Ctrl+Alt+L is kept as an option, but it is not the default: AMD Radeon software uses
        // it for performance logging on this laptop (and some OEM utilities claim it too).
        public static readonly string[] Options =
        {
            "Ctrl+Alt+Shift+L",
            "Ctrl+Alt+K",
            "Ctrl+Alt+Shift+K",
            "Ctrl+Alt+L"
        };

        private static readonly Dictionary<string, Tuple<uint, uint>> Map =
            new Dictionary<string, Tuple<uint, uint>>(StringComparer.OrdinalIgnoreCase)
            {
                { "Ctrl+Alt+L", Tuple.Create(Native.MOD_CONTROL | Native.MOD_ALT, (uint)Keys.L) },
                { "Ctrl+Alt+Shift+L", Tuple.Create(Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_SHIFT, (uint)Keys.L) },
                { "Ctrl+Alt+K", Tuple.Create(Native.MOD_CONTROL | Native.MOD_ALT, (uint)Keys.K) },
                { "Ctrl+Alt+Shift+K", Tuple.Create(Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_SHIFT, (uint)Keys.K) }
            };

        public static bool TryParse(string text, out uint modifiers, out uint virtualKey)
        {
            modifiers = 0;
            virtualKey = 0;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            Tuple<uint, uint> value;
            if (!Map.TryGetValue(text.Trim(), out value))
            {
                return false;
            }

            modifiers = value.Item1;
            virtualKey = value.Item2;
            return true;
        }

        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            string trimmed = text.Trim();
            foreach (string option in Options)
            {
                if (string.Equals(option, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return option;
                }
            }

            return null;
        }

        public static IEnumerable<string> Candidates(string preferred)
        {
            string normalized = Normalize(preferred) ?? Default;
            yield return normalized;
            foreach (string option in Options)
            {
                if (!string.Equals(option, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    yield return option;
                }
            }
        }
    }
}
