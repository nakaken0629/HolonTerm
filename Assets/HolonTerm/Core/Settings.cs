using System;
using System.Globalization;
using System.IO;

namespace HolonTerm.Core
{
    /// <summary>What HolonTerm remembers between runs, in a file of "key = value" lines that can be edited by hand.</summary>
    public sealed class Settings
    {
        public const float MinFontScale = 0.5f, MaxFontScale = 2.5f;

        public float FontScale = 1;
        public bool FullScreen;

        /// <summary>The settings file of the current user. Windows uses the application data folder, others ~/.config.</summary>
        /// <param name="xdgConfigHome">XDG_CONFIG_HOME on Linux, else null. A relative path is ignored, as XDG says.</param>
        public static string PathFor(bool windows, string home, string appData, string xdgConfigHome)
        {
            if (windows) return Path.Combine(appData, "HolonTerm", "settings");
            var config = !string.IsNullOrEmpty(xdgConfigHome) && Path.IsPathRooted(xdgConfigHome)
                ? xdgConfigHome
                : Path.Combine(home, ".config");
            return Path.Combine(config, "holonterm", "settings");
        }

        /// <summary>A file that cannot be read, a line that makes no sense and a value out of range give the default.</summary>
        public static Settings Load(string path)
        {
            var settings = new Settings();
            string[] lines;
            try { lines = File.ReadAllLines(path); }
            catch (IOException) { return settings; }
            catch (UnauthorizedAccessException) { return settings; }

            foreach (var line in lines)
            {
                int equals = line.IndexOf('=');
                if (equals < 0) continue;
                string key = line.Substring(0, equals).Trim(), value = line.Substring(equals + 1).Trim();
                if (key == "font_scale" &&
                    float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float scale) &&
                    scale >= MinFontScale && scale <= MaxFontScale)
                    settings.FontScale = scale;
                else if (key == "window_mode" && (value == "window" || value == "fullscreen"))
                    settings.FullScreen = value == "fullscreen";
            }
            return settings;
        }

        /// <summary>Replaces the file, creating its folder. Throws when it cannot be written.</summary>
        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Written in place, so that a symbolic link to a dotfiles folder stays a link
            File.WriteAllText(path,
                "font_scale = " + FontScale.ToString("0.###", CultureInfo.InvariantCulture) + "\n" +
                "window_mode = " + (FullScreen ? "fullscreen" : "window") + "\n");
        }
    }
}
