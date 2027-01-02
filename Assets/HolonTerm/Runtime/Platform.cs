using UnityEngine;

namespace HolonTerm
{
    /// <summary>What differs between macOS, Windows and Linux in the user interface.</summary>
    static class Platform
    {
        public static readonly bool Windows = Application.platform == RuntimePlatform.WindowsPlayer ||
                                              Application.platform == RuntimePlatform.WindowsEditor;

        public static readonly bool Mac = Application.platform == RuntimePlatform.OSXPlayer ||
                                          Application.platform == RuntimePlatform.OSXEditor;

        // The first installed font is used. DejaVu and Liberation are what Linux distributions come with
        public static readonly string[] Fonts =
        {
            "Menlo", "Consolas", "DejaVu Sans Mono", "Liberation Mono", "Hiragino Sans", "MS Gothic", "Meiryo",
            "Noto Sans Mono CJK JP", "Noto Sans CJK JP",
        };

        /// <summary>
        /// The modifier of every operation of the application: Cmd, or Ctrl+Shift because Ctrl alone belongs to the shell.
        /// </summary>
        public static bool Shortcut(Event e) => (Mac ? e.command : e.control && e.shift) && !e.alt;

        public static string ShortcutName => Mac ? "Cmd" : "Ctrl+Shift";

        /// <summary>Text size is the exception: Ctrl with + - 0 is what browsers and terminals use.</summary>
        public static bool ZoomShortcut(Event e) => Mac ? e.command : e.control && !e.alt;
    }
}
