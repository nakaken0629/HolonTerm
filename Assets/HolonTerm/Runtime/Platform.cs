using UnityEngine;

namespace HolonTerm
{
    /// <summary>What differs between macOS and Windows in the user interface.</summary>
    static class Platform
    {
        public static readonly bool Windows = Application.platform == RuntimePlatform.WindowsPlayer ||
                                              Application.platform == RuntimePlatform.WindowsEditor;

        public static readonly string[] Fonts = { "Menlo", "Consolas", "Hiragino Sans", "MS Gothic", "Meiryo" };

        /// <summary>Copy, paste, close and paging. Ctrl alone belongs to the shell, so Windows adds Shift.</summary>
        public static bool Shortcut(Event e) => Windows ? e.control && e.shift && !e.alt : e.command;

        public static bool ZoomShortcut(Event e) => Windows ? e.control && !e.alt : e.command;

        public static bool SwitchShortcut(Event e) => (Windows ? e.control : e.command) && e.alt;

        public static string SwitchName => Windows ? "Ctrl+Alt" : "Cmd+Option";
    }
}
