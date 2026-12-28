using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Holoterm.Core
{
    /// <summary>
    /// The connection a child window opens. For nested connections it holds the route (Hops), starting from this machine.
    /// Only the first hop ever runs locally; later hops are quoted and run on that server.
    /// So nothing received from a remote host can become an argument of a local command.
    /// </summary>
    public sealed class Connection
    {
        readonly List<OpenRequest> hops;

        /// <summary>Secret used by the wrapper on the remote host. Null when the wrapper cannot be installed.</summary>
        public string Token { get; }
        public OpenRequest Last => hops[hops.Count - 1];

        Connection(List<OpenRequest> hops)
        {
            this.hops = hops;
            if (CanInstall(Last)) Token = ShellIntegration.NewToken();
        }

        public static Connection FromLocal(OpenRequest request) => new Connection(new List<OpenRequest> { request });

        /// <summary>Builds the next hop from an ssh / telnet run on this connection's host.</summary>
        public Connection Next(OpenRequest request) => new Connection(new List<OpenRequest>(hops) { request });

        static bool CanInstall(OpenRequest hop) =>
            hop.Name == "ssh" && !SshCommandLine.Parse(hop.Args).HasCommand;

        public string Title => hops[0].Name + " " + string.Join(" > ", hops.Select(Destination));

        static string Destination(OpenRequest hop) =>
            (hop.Name == "ssh" ? SshCommandLine.Parse(hop.Args).Destination : string.Join(" ", hop.Args)) ?? "?";

        /// <summary>Arguments of the command run locally (without argv[0]).</summary>
        public List<string> Arguments()
        {
            // Build from the innermost hop. remote is "the command for that server to run"
            string remote = Token == null ? null : RemoteCommand(ShellIntegration.Bootstrap(Token));
            for (int i = hops.Count - 1; i > 0; i--)
            {
                var hop = hops[i];
                var words = new List<string> { "exec", hop.Name };
                words.AddRange(HopArguments(i, remote).Select(Quote));
                remote = RemoteCommand("cd " + Quote(hop.WorkingDirectory) + " 2>/dev/null\n" + string.Join(" ", words));
            }
            return HopArguments(0, remote);
        }

        List<string> HopArguments(int index, string remote)
        {
            var hop = hops[index];
            if (remote == null) return new List<string>(hop.Args);

            // An intermediate hop is a second connection, so do not set up port forwarding twice
            var args = index < hops.Count - 1
                ? SshCommandLine.Parse(hop.Args).WithoutForwarding
                : new List<string>(hop.Args);
            args.Insert(0, "-t");
            args.Add(remote);
            return args;
        }

        /// <summary>
        /// Turns the script into one base64 line so that any login shell reads it the same way.
        /// Where it cannot be decoded, a plain login shell is opened.
        /// </summary>
        static string RemoteCommand(string script)
        {
            var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(script));
            return "exec /bin/sh -c 's=$(echo " + encoded + " | base64 -d) && eval \"$s\" || exec \"${SHELL:-/bin/sh}\" -l'";
        }

        static string Quote(string s) => "'" + s.Replace("'", "'\\''") + "'";

        public PtySession Start(int cols, int rows)
        {
            var first = hops[0];
            var env = PtySession.BaseEnvironment();
            if (first.SearchPath != "") env["PATH"] = first.SearchPath;
            if (first.AuthSock != "") env["SSH_AUTH_SOCK"] = first.AuthSock;
            var argv = new List<string> { first.Name };
            argv.AddRange(Arguments());
            var cwd = Directory.Exists(first.WorkingDirectory) ? first.WorkingDirectory : null;
            return PtySession.Start(first.Path, argv, env, cwd, cols, rows);
        }
    }
}
