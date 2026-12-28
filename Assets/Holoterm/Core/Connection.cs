using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Holoterm.Core
{
    /// <summary>
    /// 子ウィンドウが開く接続。多段の場合は手元から順の経路 (Hops) を持つ。
    /// 手元で実行するのは常に最初の 1 段だけで、2 段目以降は引用してそのサーバー上で実行する。
    /// そのため、接続先から届いた内容が手元のコマンドの引数になることはない。
    /// </summary>
    public sealed class Connection
    {
        readonly List<OpenRequest> hops;

        /// <summary>接続先のラッパーが使う合言葉。ラッパーを仕込めない接続では null。</summary>
        public string Token { get; }
        public OpenRequest Last => hops[hops.Count - 1];

        Connection(List<OpenRequest> hops)
        {
            this.hops = hops;
            if (CanInstall(Last)) Token = ShellIntegration.NewToken();
        }

        public static Connection FromLocal(OpenRequest request) => new Connection(new List<OpenRequest> { request });

        /// <summary>この接続先で実行された ssh / telnet から、次の段の接続を作る。</summary>
        public Connection Next(OpenRequest request) => new Connection(new List<OpenRequest>(hops) { request });

        static bool CanInstall(OpenRequest hop) =>
            hop.Name == "ssh" && !SshCommandLine.Parse(hop.Args).HasCommand;

        public string Title => hops[0].Name + " " + string.Join(" > ", hops.Select(Destination));

        static string Destination(OpenRequest hop) =>
            (hop.Name == "ssh" ? SshCommandLine.Parse(hop.Args).Destination : string.Join(" ", hop.Args)) ?? "?";

        /// <summary>手元で実行するコマンドの引数 (argv[0] を除く)。</summary>
        public List<string> Arguments()
        {
            // 内側の段から組み立てる。remote は「そのサーバーで実行させるコマンド」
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

            // 途中の段は 2 本目の接続になるので、ポート転送は重ねて張らない
            var args = index < hops.Count - 1
                ? SshCommandLine.Parse(hop.Args).WithoutForwarding
                : new List<string>(hop.Args);
            args.Insert(0, "-t");
            args.Add(remote);
            return args;
        }

        /// <summary>
        /// どのログインシェルでも同じに解釈されるよう、スクリプトを base64 にした 1 行にする。
        /// 復号できない環境では、ふつうのログインシェルを開く。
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
