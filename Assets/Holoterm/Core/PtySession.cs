using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Holoterm.Core
{
    /// <summary>ローカルシェル 1 本分の PTY。全メソッドは同じスレッドから呼ぶ。</summary>
    public sealed class PtySession : IDisposable
    {
        const string Lib = "holopty";

        [DllImport(Lib)] static extern int holopty_spawn(string path, string[] argv, string[] envp, string cwd, int cols, int rows, out int pid);
        [DllImport(Lib)] static extern int holopty_read(int fd, byte[] buf, int len);
        [DllImport(Lib)] static extern int holopty_write(int fd, byte[] buf, int len);
        [DllImport(Lib)] static extern int holopty_resize(int fd, int cols, int rows);
        [DllImport(Lib)] static extern void holopty_close(int fd, int pid);

        int fd = -1;
        int pid;
        readonly List<byte> pending = new List<byte>();

        public bool IsOpen => fd >= 0;

        public static PtySession StartLoginShell(int cols, int rows)
        {
            var shell = Environment.GetEnvironmentVariable("SHELL");
            if (string.IsNullOrEmpty(shell)) shell = "/bin/zsh";

            var env = new Dictionary<string, string>();
            foreach (DictionaryEntry e in Environment.GetEnvironmentVariables())
                env[(string)e.Key] = (string)e.Value;
            env["TERM"] = "xterm-256color";
            env["COLORTERM"] = "truecolor";
            env["TERM_PROGRAM"] = "holoterm";
            // Finder から起動した場合は LANG が無く、日本語が化ける
            if (!env.ContainsKey("LANG")) env["LANG"] = "ja_JP.UTF-8";

            var envp = new List<string>();
            foreach (var kv in env) envp.Add(kv.Key + "=" + kv.Value);
            envp.Add(null);

            // argv[0] を "-zsh" の形にするとログインシェルになる
            var argv = new[] { "-" + shell.Substring(shell.LastIndexOf('/') + 1), null };
            var home = Environment.GetEnvironmentVariable("HOME");

            var s = new PtySession();
            s.fd = holopty_spawn(shell, argv, envp.ToArray(), home, cols, rows, out s.pid);
            if (s.fd < 0) throw new InvalidOperationException("シェルを起動できません: " + shell);
            return s;
        }

        /// <summary>読めた分を返す。0 はデータなし、-1 はシェル終了。</summary>
        public int Read(byte[] buf)
        {
            if (fd < 0) return -1;
            Flush();
            return holopty_read(fd, buf, buf.Length);
        }

        public void Write(byte[] data)
        {
            if (fd < 0) return;
            pending.AddRange(data);
            Flush();
        }

        void Flush()
        {
            while (pending.Count > 0)
            {
                var chunk = pending.GetRange(0, Math.Min(pending.Count, 1024)).ToArray();
                int n = holopty_write(fd, chunk, chunk.Length);
                if (n <= 0) return;
                pending.RemoveRange(0, n);
            }
        }

        public void Resize(int cols, int rows)
        {
            if (fd >= 0) holopty_resize(fd, cols, rows);
        }

        public void Dispose()
        {
            if (fd < 0) return;
            holopty_close(fd, pid);
            fd = -1;
        }
    }
}
