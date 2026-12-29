using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace HolonTerm.Core
{
    /// <summary>The PTY of one child process. Call every method from the same thread.</summary>
    public sealed class PtySession : IPty
    {
        const string Lib = "holonpty";

        [DllImport(Lib)] static extern int holonpty_spawn(string path, string[] argv, string[] envp, string cwd, int cols, int rows, out int pid);
        [DllImport(Lib)] static extern int holonpty_read(int fd, byte[] buf, int len);
        [DllImport(Lib)] static extern int holonpty_write(int fd, byte[] buf, int len);
        [DllImport(Lib)] static extern int holonpty_resize(int fd, int cols, int rows);
        [DllImport(Lib)] static extern int holonpty_wait(int pid);
        [DllImport(Lib)] static extern void holonpty_close(int fd, int pid);

        int fd = -1;
        int pid;
        int exitCode;
        readonly List<byte> pending = new List<byte>();

        public bool IsOpen => fd >= 0;

        public static IPty StartLoginShell(int cols, int rows, ShellIntegration integration = null)
        {
            var shell = Environment.GetEnvironmentVariable("SHELL");
            if (string.IsNullOrEmpty(shell)) shell = IsMac ? "/bin/zsh" : "/bin/bash";
            var env = BaseEnvironment();
            integration?.Apply(env);

            // An argv[0] such as "-zsh" makes it a login shell
            var argv = new[] { "-" + shell.Substring(shell.LastIndexOf('/') + 1) };
            return Start(shell, argv, env, Environment.GetEnvironmentVariable("HOME"), cols, rows);
        }

        public static Dictionary<string, string> BaseEnvironment()
        {
            var env = new Dictionary<string, string>();
            foreach (DictionaryEntry e in Environment.GetEnvironmentVariables())
                env[(string)e.Key] = (string)e.Value;
            env["TERM"] = "xterm-256color";
            env["COLORTERM"] = "truecolor";
            env["TERM_PROGRAM"] = "holonterm";
            // There is no LANG when launched from Finder, which garbles non-ASCII text
            // C.UTF-8 exists on every Linux distribution, a language locale may not
            if (!env.ContainsKey("LANG")) env["LANG"] = IsMac ? "ja_JP.UTF-8" : "C.UTF-8";
            return env;
        }

        // Mono reports macOS and Linux alike as Unix
        static bool IsMac => System.IO.File.Exists("/System/Library/CoreServices/SystemVersion.plist");

        public static bool IsWindows => Environment.OSVersion.Platform == PlatformID.Win32NT;

        public static IPty Start(string path, IEnumerable<string> argv, Dictionary<string, string> env,
                                       string cwd, int cols, int rows)
        {
            if (IsWindows) return ConPtySession.Start(path, argv, env, cwd, cols, rows);

            var args = new List<string>(argv) { null };
            var envp = new List<string>();
            foreach (var kv in env) envp.Add(kv.Key + "=" + kv.Value);
            envp.Add(null);

            var s = new PtySession();
            s.fd = holonpty_spawn(path, args.ToArray(), envp.ToArray(), cwd, cols, rows, out s.pid);
            if (s.fd < 0) throw new InvalidOperationException("Could not start: " + path);
            return s;
        }

        /// <summary>Exit code once Read has returned -1. Null if the process has not exited yet.</summary>
        public int? TryGetExitCode()
        {
            if (pid > 0)
            {
                int code = holonpty_wait(pid);
                if (code < 0) return null;
                exitCode = code;
                pid = 0; // never signal a reaped pid again
            }
            return exitCode;
        }

        /// <summary>Returns what could be read. 0 means no data, -1 means the shell has exited.</summary>
        public int Read(byte[] buf)
        {
            if (fd < 0) return -1;
            Flush();
            return holonpty_read(fd, buf, buf.Length);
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
                int n = holonpty_write(fd, chunk, chunk.Length);
                if (n <= 0) return;
                pending.RemoveRange(0, n);
            }
        }

        public void Resize(int cols, int rows)
        {
            if (fd >= 0) holonpty_resize(fd, cols, rows);
        }

        public void Dispose()
        {
            if (fd < 0) return;
            holonpty_close(fd, pid);
            fd = -1;
        }
    }
}
