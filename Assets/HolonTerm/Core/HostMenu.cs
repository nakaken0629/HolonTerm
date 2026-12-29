using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HolonTerm.Core
{
    /// <summary>
    /// The starting screen on systems without a local shell: choose a server to connect to.
    /// It acts as the shell of the first window. Choosing a server sends the same notice as the ssh wrapper,
    /// so the connection opens like any other, and the reply brings the menu back.
    /// </summary>
    public sealed class HostMenu : IPty
    {
        const int RecentLimit = 5;

        public string Token { get; } = ShellIntegration.NewToken();
        public int Cols => cols;
        public int Rows => rows;

        readonly string ssh, historyFile;
        readonly List<string> recent = new List<string>(), configured;
        readonly Queue<byte> output = new Queue<byte>();
        string typed = "", message = "";
        int cols, rows, selected;
        long id;
        bool connecting, quit;

        /// <param name="ssh">Full path of the ssh program.</param>
        /// <param name="configFile">ssh config whose hosts are listed.</param>
        /// <param name="historyFile">Where recent destinations are kept.</param>
        public HostMenu(string ssh, string configFile, string historyFile, int cols, int rows)
        {
            this.ssh = ssh;
            this.historyFile = historyFile;
            this.cols = cols;
            this.rows = rows;
            configured = SshConfig.Hosts(configFile);
            try { if (File.Exists(historyFile)) recent.AddRange(File.ReadAllLines(historyFile).Where(l => l != "").Take(RecentLimit)); }
            catch (IOException) { }
            Draw();
        }

        /// <summary>Recent destinations first, then the configured hosts; narrowed by what has been typed.</summary>
        public List<string> Entries => recent.Concat(configured.Where(h => !recent.Contains(h)))
            .Where(h => h.IndexOf(typed, StringComparison.OrdinalIgnoreCase) >= 0).ToList();

        public int Read(byte[] buffer)
        {
            if (output.Count == 0) return quit ? -1 : 0;
            int n = Math.Min(buffer.Length, output.Count);
            for (int i = 0; i < n; i++) buffer[i] = output.Dequeue();
            return n;
        }

        public void Write(byte[] data)
        {
            var input = Encoding.UTF8.GetString(data);
            if (input.StartsWith("holonterm:")) { OnReply(input); return; }
            // Terminal reports and keys pressed while a connection is open are not for the menu
            if (connecting || quit) return;

            if (input == "\x1b[A" || input == "\x1bOA") selected--;
            else if (input == "\x1b[B" || input == "\x1bOB") selected++;
            else if (input == "\x1b") { if (typed == "") quit = true; typed = ""; selected = 0; }
            else if (input.StartsWith("\x1b[200~")) Type(input.Substring(6).Replace("\x1b[201~", ""));
            else if (input.StartsWith("\x1b")) return;
            else if (input == "\r") { Connect(); return; }
            else if (input == "\x7f") { if (typed != "") typed = typed.Substring(0, typed.Length - 1); selected = 0; }
            else Type(input);
            message = "";
            Draw();
        }

        void Type(string text)
        {
            typed += new string(text.Where(c => !char.IsControl(c)).ToArray());
            selected = 0;
        }

        void Connect()
        {
            var entries = Entries;
            // A typed destination with a space carries options, such as "-p 2222 me@host"
            var line = entries.Count > 0 && typed.IndexOf(' ') < 0 ? entries[Math.Max(0, Math.Min(selected, entries.Count - 1))] : typed.Trim();
            if (line == "") return;

            var fields = new List<string> { ssh, "", "", "" };
            fields.AddRange(line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\0", fields) + "\0"));
            connecting = true;
            Remember(line);
            Send("\x1b]7777;" + Token + ";" + (++id) + ";" + payload + "\x07");
        }

        void OnReply(string reply)
        {
            var parts = reply.TrimEnd('\r').Split(':');
            if (!connecting || parts.Length != 3 || parts[1] != id.ToString()) return;
            connecting = false;
            message = parts[2] == "pass" ? "Only connections that open a shell can be started here."
                    : parts[2] == "0" ? "" : "The connection ended with status " + parts[2] + ".";
            typed = "";
            selected = 0;
            Draw();
        }

        void Remember(string line)
        {
            recent.Remove(line);
            recent.Insert(0, line);
            if (recent.Count > RecentLimit) recent.RemoveAt(RecentLimit);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(historyFile));
                File.WriteAllLines(historyFile, recent);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void Draw()
        {
            var entries = Entries;
            selected = Math.Max(0, Math.Min(selected, entries.Count - 1));
            int height = Math.Max(1, rows - 8), top = Math.Max(0, selected - height + 1);

            var screen = new StringBuilder("\x1b[?25l\x1b[H\x1b[2J");
            screen.Append("\r\n  \x1b[1;36mSelect a server\x1b[0m\r\n\r\n");
            for (int i = top; i < entries.Count && i < top + height; i++)
                screen.Append(i == selected ? "  \x1b[7m> " : "    ").Append(Fit(entries[i])).Append("\x1b[0m\r\n");
            if (entries.Count == 0)
                screen.Append(typed == "" ? "    No hosts in ~/.ssh/config yet. Type user@host.\r\n"
                                          : "    Press Enter to connect to what you typed.\r\n");
            screen.Append("\r\n  \x1b[90mUp/Down: choose   Enter: connect   Esc: clear, then close\x1b[0m\r\n");
            if (message != "") screen.Append("  \x1b[33m").Append(Fit(message)).Append("\x1b[0m\r\n");
            screen.Append("\r\n  host> ").Append(Fit(typed)).Append("\x1b[?25h");
            Send(screen.ToString());
        }

        string Fit(string text) => text.Length <= cols - 8 ? text : text.Substring(0, Math.Max(0, cols - 8));

        void Send(string text)
        {
            foreach (var b in Encoding.UTF8.GetBytes(text)) output.Enqueue(b);
        }

        public void Resize(int cols, int rows)
        {
            this.cols = cols;
            this.rows = rows;
            if (!connecting) Draw();
        }

        public int? TryGetExitCode() => 0;
        public void Dispose() => quit = true;
    }
}
