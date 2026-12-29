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

        /// <summary>Copy, paste, close and paging. Ctrl alone belongs to the shell, so Windows and Linux add Shift.</summary>
        public static bool Shortcut(Event e) => Mac ? e.command : e.control && e.shift && !e.alt;

        public static bool ZoomShortcut(Event e) => Mac ? e.command : e.control && !e.alt;

        /// <summary>Linux desktops switch workspaces with Ctrl+Alt and arrows, so Linux uses Alt+Shift.</summary>
        public static bool SwitchShortcut(Event e) =>
            Mac ? e.command && e.alt : Windows ? e.control && e.alt : e.alt && e.shift && !e.control;

        public static string SwitchName => Mac ? "Cmd+Option" : Windows ? "Ctrl+Alt" : "Alt+Shift";
    }
}
