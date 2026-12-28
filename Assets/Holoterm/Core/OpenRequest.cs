using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Holoterm.Core
{
    /// <summary>
    /// 1 つの端末に届く通知の読み取り。バックグラウンドの通知は、シェルの描き直しが途中に割り込まないように
    /// "7777;合言葉;番号;+;断片" を重ねて "7777;合言葉;番号;bg" で締める形で届く。
    /// </summary>
    public sealed class OpenRequestReader
    {
        const int PayloadLimit = 65536, PendingLimit = 32;
        readonly string token;
        readonly Dictionary<string, StringBuilder> pending = new Dictionary<string, StringBuilder>();

        public OpenRequestReader(string token) => this.token = token;

        /// <summary>通知がそろったら返す。それ以外は null。</summary>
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

    /// <summary>シェル内の ssh / telnet ラッパーから届く「接続したい」という通知。</summary>
    public sealed class OpenRequest
    {
        public string Id, Path, WorkingDirectory, AuthSock, SearchPath;
        public string[] Args;
        /// <summary>バックグラウンドで実行された。呼び出し元は返事を待たずに先へ進んでいる。</summary>
        public bool Background;
        public string Name => System.IO.Path.GetFileName(Path);

        /// <summary>
        /// 合言葉が一致しない通知は null。サーバー側の出力で手元のコマンドを実行させないため。
        /// </summary>
        public static OpenRequest Parse(string osc, string token)
        {
            var parts = osc.Split(';');
            if (string.IsNullOrEmpty(token) || (parts.Length != 4 && !(parts.Length == 5 && parts[4] == "bg")) || parts[0] != "7777" || parts[1] != token) return null;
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
                AuthSock = fields[2], SearchPath = fields[3], Args = args, Background = parts.Length == 5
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
