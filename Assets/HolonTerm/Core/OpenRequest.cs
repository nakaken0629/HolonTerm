using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HolonTerm.Core
{
    /// <summary>
    /// Reads the notices that reach one terminal. So that the shell's redraw cannot land in the middle of them,
    /// background notices arrive as repeated "7777;token;id;+;chunk" closed by "7777;token;id;bg".
    /// </summary>
    public sealed class OpenRequestReader
    {
        const int PayloadLimit = 65536, PendingLimit = 32;
        readonly string token;
        readonly Dictionary<string, StringBuilder> pending = new Dictionary<string, StringBuilder>();

        public OpenRequestReader(string token) => this.token = token;

        /// <summary>Returns the request once the notice is complete, otherwise null.</summary>
        public OpenRequest Read(string osc)
        {
            var parts = osc.Split(';');
            if (parts.Length < 4 || parts[0] != "7777" || parts[1] != token) return null;
            var id = parts[2];
            if (parts.Length == 5 && parts[3] == "+")
            {
                if (!pending.TryGetValue(id, out var payload))
                {
                    if (pending.Count >= PendingLimit) pending.Clear();
                    pending[id] = payload = new StringBuilder();
                }
                if (payload.Length + parts[4].Length <= PayloadLimit) payload.Append(parts[4]);
                return null;
            }
            if (parts.Length == 4 && parts[3] == "bg")
            {
                if (!pending.TryGetValue(id, out var payload)) return null;
                pending.Remove(id);
                return OpenRequest.Parse("7777;" + token + ";" + id + ";" + payload + ";bg", token);
            }
            return OpenRequest.Parse(osc, token);
        }
    }

    /// <summary>A "please connect" notice from the ssh / telnet wrapper inside a shell.</summary>
    public sealed class OpenRequest
    {
        public string Id, Path, WorkingDirectory, AuthSock, SearchPath;
        public string[] Args;
        /// <summary>Run in the background. The caller does not wait for a reply and has already moved on.</summary>
        public bool Background;
        public string Name => System.IO.Path.GetExtension(Path).Equals(".exe", StringComparison.OrdinalIgnoreCase)
            ? System.IO.Path.GetFileNameWithoutExtension(Path) : System.IO.Path.GetFileName(Path);

        /// <summary>
        /// Null when the secret does not match, so that output from a server cannot run a local command.
        /// </summary>
        public static OpenRequest Parse(string osc, string token)
        {
            var parts = osc.Split(';');
            if (string.IsNullOrEmpty(token) || (parts.Length != 4 && !(parts.Length == 5 && parts[4] == "bg")) || parts[0] != "7777" || parts[1] != token) return null;
            if (!long.TryParse(parts[2], out _)) return null;

            string[] fields;
            try { fields = Encoding.UTF8.GetString(Convert.FromBase64String(parts[3])).Split('\0'); }
            catch (FormatException) { return null; }
            // Every field ends with NUL, which leaves one empty element at the end
            if (fields.Length < 5) return null;

            var args = new string[fields.Length - 5];
            Array.Copy(fields, 4, args, 0, args.Length);
            var r = new OpenRequest
            {
                Id = parts[2], Path = fields[0], WorkingDirectory = fields[1],
                AuthSock = fields[2], SearchPath = fields[3], Args = args, Background = parts.Length == 5
            };
            return r.Name == "ssh" || r.Name == "telnet" ? r : null;
        }

        /// <summary>True if the call opens an interactive shell. Otherwise it just runs in the calling window.</summary>
        public bool OpensShell()
        {
            if (Name == "telnet") return Array.Exists(Args, a => a.Length > 0 && a[0] != '-');
            var c = SshCommandLine.Parse(Args);
            return !c.NoShell && c.Destination != null && (!c.HasCommand || c.ForceTty);
        }

        /// <summary>Reply to the waiting wrapper. "pass" means "run it as it is".</summary>
        public static string Response(string id, string result) => "holonterm:" + id + ":" + result + "\r";
    }
}
