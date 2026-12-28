using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Holoterm.Core
{
    /// <summary>シェル内の ssh / telnet ラッパーから届く「接続したい」という通知。</summary>
    public sealed class OpenRequest
    {
        public string Id, Path, WorkingDirectory, AuthSock, SearchPath;
        public string[] Args;
        public string Name => System.IO.Path.GetFileName(Path);

        /// <summary>
        /// 合言葉が一致しない通知は null。サーバー側の出力で手元のコマンドを実行させないため。
        /// </summary>
        public static OpenRequest Parse(string osc, string token)
        {
            var parts = osc.Split(';');
            if (string.IsNullOrEmpty(token) || parts.Length != 4 || parts[0] != "7777" || parts[1] != token) return null;
            if (!long.TryParse(parts[2], out _)) return null;

            string[] fields;
            try { fields = Encoding.UTF8.GetString(Convert.FromBase64String(parts[3])).Split('\0'); }
            catch (FormatException) { return null; }
            // 各項目が NUL で終わるので、末尾に空要素が 1 つできる
            if (fields.Length < 5) return null;

            var args = new string[fields.Length - 5];
            Array.Copy(fields, 4, args, 0, args.Length);
            var r = new OpenRequest
            {
                Id = parts[2], Path = fields[0], WorkingDirectory = fields[1],
                AuthSock = fields[2], SearchPath = fields[3], Args = args
            };
            return r.Name == "ssh" || r.Name == "telnet" ? r : null;
        }

        /// <summary>対話シェルを開く呼び出しなら true。それ以外は元のウィンドウでそのまま実行する。</summary>
        public bool OpensShell()
        {
            if (Name == "telnet") return Array.Exists(Args, a => a.Length > 0 && a[0] != '-');

            const string withValue = "BbcDEeFIiJLlmOoPpQRSWw";
            const string noShell = "NfGVQOWTns";
            bool hasHost = false, hasCommand = false, forceTty = false, optionsEnded = false;
            for (int i = 0; i < Args.Length && !hasCommand; i++)
            {
                var a = Args[i];
                if (!optionsEnded && a == "--") optionsEnded = true;
                else if (!optionsEnded && a.Length > 1 && a[0] == '-')
                {
                    for (int k = 1; k < a.Length; k++)
                    {
                        if (noShell.IndexOf(a[k]) >= 0) return false;
                        if (a[k] == 't') forceTty = true;
                        if (withValue.IndexOf(a[k]) < 0) continue;
                        if (k == a.Length - 1) i++; // 値は次の引数
                        break;
                    }
                }
                else if (!hasHost) hasHost = true;
                else hasCommand = true;
            }
            return hasHost && (!hasCommand || forceTty);
        }

        public string Title => Name + " " + string.Join(" ", Args);

        public PtySession Start(int cols, int rows)
        {
            var env = PtySession.BaseEnvironment();
            if (SearchPath != "") env["PATH"] = SearchPath;
            if (AuthSock != "") env["SSH_AUTH_SOCK"] = AuthSock;
            var argv = new List<string> { Name };
            argv.AddRange(Args);
            var cwd = Directory.Exists(WorkingDirectory) ? WorkingDirectory : null;
            return PtySession.Start(Path, argv, env, cwd, cols, rows);
        }

        /// <summary>待っているラッパーへの返事。"pass" は「そのまま実行せよ」。</summary>
        public static string Response(string id, string result) => "holoterm:" + id + ":" + result + "\r";
    }
}
