using System;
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
            var c = SshCommandLine.Parse(Args);
            return !c.NoShell && c.Destination != null && (!c.HasCommand || c.ForceTty);
        }

        /// <summary>待っているラッパーへの返事。"pass" は「そのまま実行せよ」。</summary>
        public static string Response(string id, string result) => "holoterm:" + id + ":" + result + "\r";
    }
}
