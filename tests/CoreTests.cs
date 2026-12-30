using System;
using System.IO;
using System.Text;
using System.Threading;
using HolonTerm.Core;

static class CoreTests
{
    static int failed, total;

    static void Check(string name, object expected, object actual)
    {
        total++;
        if (Equals(expected, actual)) return;
        failed++;
        Console.WriteLine($"FAIL {name}: expected [{expected}] actual [{actual}]");
    }

    static void Feed(Terminal t, string s)
    {
        var b = Encoding.UTF8.GetBytes(s);
        t.Feed(b, b.Length);
    }

    static Terminal New(string s, int cols = 10, int rows = 4)
    {
        var t = new Terminal(cols, rows);
        Feed(t, s);
        return t;
    }

    static string Select(Terminal t, int col, int row, int toCol, int toRow, SelectionUnit unit = SelectionUnit.Character, int offset = 0)
    {
        var s = new Selection(t, new TextPosition(t.LineId(row, offset), col), unit);
        s.Extend(new TextPosition(t.LineId(toRow, offset), toCol));
        return s.Text();
    }

    static void Selections()
    {
        var t = New("hello\r\nworld");
        Check("select in line", "ell", Select(t, 1, 0, 3, 0));
        Check("select backwards", "ell", Select(t, 3, 0, 1, 0));
        Check("select lines", "llo\nwor", Select(t, 2, 0, 2, 1));
        Check("select to end trims", "hello\nworld", Select(t, 0, 0, 9, 1));
        Check("select keeps inner space", "lo ", Select(t, 3, 0, 5, 0));
        Check("click selects nothing", "", new Selection(t, new TextPosition(t.LineId(0, 0), 1), SelectionUnit.Character).Text());

        Check("select wrapped", "0123456789abc", Select(New("0123456789abc"), 0, 0, 9, 1));
        Check("select exact width", "0123456789\nabc", Select(New("0123456789\r\nabc"), 0, 0, 9, 1));
        Check("select wide", "日本", Select(New("日本語"), 1, 0, 2, 0));
        Check("select wide wrap", "abcdefghi日", Select(New("abcdefghi日"), 0, 0, 9, 1));

        t = New("cd /tmp/a.txt;ls", 20);
        Check("select word", "/tmp/a.txt", Select(t, 6, 0, 6, 0, SelectionUnit.Word));
        Check("select words", "cd /tmp/a.txt", Select(t, 0, 0, 6, 0, SelectionUnit.Word));
        Check("select delimiter", ";", Select(t, 13, 0, 13, 0, SelectionUnit.Word));
        t = New("x http://example.com/y z");
        Check("select wrapped word", "http://example.com/y", Select(t, 1, 1, 1, 1, SelectionUnit.Word));
        Check("select wrapped line", "x http://example.com/y z", Select(t, 0, 1, 0, 1, SelectionUnit.Line));

        t = New("1\r\n2\r\n3\r\n4\r\n5\r\n6");
        Check("select history", "1\n2\n3", Select(t, 0, 0, 9, 2, SelectionUnit.Character, 2));
        var kept = new Selection(t, new TextPosition(t.LineId(0, 0), 0), SelectionUnit.Line);
        Feed(t, "\r\n7\r\n8");
        Check("selection follows scroll", "3", kept.Text());

        t = New("main1\r\n2\r\n3\r\n4\r\n5\x1b[?1049h\x1b[Halt");
        Check("select alt screen", "alt", Select(t, 0, 0, 9, 0, SelectionUnit.Line));
    }

    // Notices that arrive in pieces
    static void Chunks()
    {
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes("/usr/bin/ssh\0/tmp\0\0/bin\0host\0"));
        var reader = new OpenRequestReader("T");
        Check("chunk pending", null, reader.Read("7777;T;1;+;" + payload.Substring(0, 10)));
        Check("chunk other id", null, reader.Read("7777;T;2;bg"));
        Check("chunk wrong token", null, reader.Read("7777;X;1;bg"));
        reader.Read("7777;T;1;+;" + payload.Substring(10));
        var request = reader.Read("7777;T;1;bg");
        Check("chunk joined", "host/True", request == null ? null : string.Join(",", request.Args) + "/" + request.Background);
        Check("chunk used once", null, reader.Read("7777;T;1;bg"));
    }

    static void Windows()
    {
        Check("command line plain", "ssh -t host", WindowsCommandLine.Join(new[] { "ssh", "-t", "host" }));
        Check("command line space", "\"a b\" \"\"", WindowsCommandLine.Join(new[] { "a b", "" }));
        Check("command line quote", "\"say \\\"hi\\\"\"", WindowsCommandLine.Join(new[] { "say \"hi\"" }));
        Check("command line backslash", "C:\\a\\b \"C:\\a b\\\\\"", WindowsCommandLine.Join(new[] { "C:\\a\\b", "C:\\a b\\" }));
        var exe = new OpenRequest { Path = "/x/ssh.exe" };
        Check("exe name", "ssh", exe.Name);
    }

    static string ReadAll(IPty pty, Terminal terminal)
    {
        var buf = new byte[4096];
        int n;
        while ((n = pty.Read(buf)) > 0) terminal.Feed(buf, n);
        var sb = new StringBuilder();
        for (int y = 0; y < terminal.Rows; y++) sb.AppendLine(terminal.Screen.LineText(y));
        return sb.ToString();
    }

    static void Menu()
    {
        var dir = Path.Combine(Path.GetTempPath(), "holonterm-menu-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "conf.d"));
        File.WriteAllText(Path.Combine(dir, "config"), "Include conf.d/*\nHost web db\n  User me\nHost *.internal\n# Host hidden\n");
        File.WriteAllText(Path.Combine(dir, "conf.d", "a"), "host=build\n");
        var config = Path.Combine(dir, "config");
        Check("config hosts", "build,web,db", string.Join(",", SshConfig.Hosts(config)));
        Check("config missing", 0, SshConfig.Hosts(Path.Combine(dir, "none")).Count);

        var history = Path.Combine(dir, "state", "recent.txt");
        var menu = new HostMenu("/usr/bin/ssh", config, history, 80, 24);
        var t = new Terminal(80, 24);
        var reader = new OpenRequestReader(menu.Token);
        OpenRequest request = null;
        t.Osc += s => request = reader.Read(s) ?? request;
        void Press(string s) => menu.Write(Encoding.UTF8.GetBytes(s));

        Check("menu lists", true, ReadAll(menu, t).Contains("> build"));
        Press("\x1b[B");
        Check("menu moves", true, ReadAll(menu, t).Contains("> web"));
        Press("\r");
        ReadAll(menu, t);
        Check("menu connects", "ssh:web:True", request == null ? null : request.Name + ":" + string.Join(",", request.Args) + ":" + request.OpensShell());
        request = null;
        Press("x");
        Press("\r");
        ReadAll(menu, t);
        Check("menu ignores input while connected", null, request);
        Press(OpenRequest.Response("1", "255"));
        var screen = ReadAll(menu, t);
        Check("menu returns", true, screen.Contains("status 255") && screen.Contains("> web"));

        foreach (var c in "-p 2222 me@example") Press(c.ToString());
        Press("\r");
        ReadAll(menu, t);
        Check("menu typed with options", "-p,2222,me@example", request == null ? null : string.Join(",", request.Args));
        Press(OpenRequest.Response("2", "0"));
        Check("menu history", "-p 2222 me@example,web", string.Join(",", File.ReadAllLines(history)));
        Check("menu history first", "-p 2222 me@example", new HostMenu("ssh", config, history, 80, 24).Entries[0]);

        Press("d");
        Press("b");
        Check("menu filters", "db", string.Join(",", menu.Entries));
        Press("\x1b");
        Press("\x1b");
        ReadAll(menu, t);
        Check("menu quits", -1, menu.Read(new byte[16]));
        Directory.Delete(dir, true);
    }

    static int Main()
    {
        var t = New("ab\r\ncd");
        Check("print", "ab|cd", t.Screen.LineText(0) + "|" + t.Screen.LineText(1));
        Check("cursor", "2,1", t.CursorX + "," + t.CursorY);

        t = New("0123456789");
        Check("deferred wrap", "9,0", t.CursorX + "," + t.CursorY);
        Feed(t, "A");
        Check("wrap", "A", t.Screen.LineText(1));

        Check("scroll", "2", New("1\r\n2\r\n3\r\n4\r\n5").Screen.LineText(0));
        Check("wide", "日本a", New("日本a").Screen.LineText(0));
        Check("wide cursor", 5, New("日本a").CursorX);
        Check("wide overwrite", " x本", New("日本\x1b[1;2Hx").Screen.LineText(0));
        Check("erase line", "ab", New("abcd\x1b[1;3H\x1b[K").Screen.LineText(0));
        Check("delete chars", "ad", New("abcd\x1b[1;2H\x1b[2P").Screen.LineText(0));
        Check("insert chars", "a  bcd", New("abcd\x1b[1;2H\x1b[2@").Screen.LineText(0));

        t = New("1\r\n2\r\n3\r\n4\x1b[2;3r\x1b[3;1H\n");
        Check("scroll region", "1|3||4", string.Join("|", t.Screen.LineText(0), t.Screen.LineText(1), t.Screen.LineText(2), t.Screen.LineText(3)));

        t = New("main\x1b[?1049h\x1b[Halt");
        Check("alt", "alt", t.Screen.LineText(0));
        Feed(t, "\x1b[?1049l");
        Check("alt restore", "main", t.Screen.LineText(0));

        t = New("\x1b[31mr\x1b[38;5;200mp\x1b[38;2;1;2;3mt\x1b[0mn");
        Check("sgr 16", 1, t.Screen[0, 0].Style.Fg);
        Check("sgr 256", 200, t.Screen[1, 0].Style.Fg);
        Check("sgr rgb", Style.RgbFlag | 0x010203, t.Screen[2, 0].Style.Fg);
        Check("sgr reset", -1, t.Screen[3, 0].Style.Fg);

        Check("osc ignored", "ok", New("\x1b]0;title\x07ok").Screen.LineText(0));
        Check("osc st ignored", "ok", New("\x1b]7;file://x\x1b\\ok").Screen.LineText(0));

        t = new Terminal(10, 4);
        var bytes = Encoding.UTF8.GetBytes("あ");
        t.Feed(new[] { bytes[0] }, 1);
        t.Feed(new[] { bytes[1], bytes[2] }, 2);
        Check("split utf-8", "あ", t.Screen.LineText(0));

        string reply = null;
        t = new Terminal(10, 4);
        t.Reply += r => reply = r;
        Feed(t, "ab\x1b[6n");
        Check("cursor report", "\x1b[1;3R", reply);

        HistoryAndResize();
        Chunks();
        Windows();
        Menu();
        Selections();
        Requests();
        SettingsFile();
        PtyRoundTrip();
        Wrapper("/bin/zsh");
        Wrapper("/bin/bash");
        Connections();
        foreach (var shell in new[] { "/bin/sh", "/bin/bash", "/bin/zsh", "/bin/dash" }) Bootstrap(shell);
        var config = Environment.GetEnvironmentVariable("HOLONTERM_SSH_CONFIG");
        if (config != null) MultiHop(config);
        Console.WriteLine($"{total - failed}/{total} passed");
        return failed == 0 ? 0 : 1;
    }

    static string View(Terminal t, int offset)
    {
        var rows = new string[t.Rows];
        for (int y = 0; y < t.Rows; y++)
        {
            var sb = new StringBuilder();
            for (int x = 0; x < t.Cols; x++) sb.Append((char)t.ViewCell(x, y, offset).Ch);
            rows[y] = sb.ToString().TrimEnd();
        }
        return string.Join("|", rows);
    }

    static void HistoryAndResize()
    {
        var t = New("1\r\n2\r\n3\r\n4\r\n5\r\n6");
        Check("history count", 2, t.HistoryCount);
        Check("view bottom", "3|4|5|6", View(t, 0));
        Check("view back", "1|2|3|4", View(t, 2));
        Feed(t, "\x1b[3J");
        Check("history cleared", 0, t.HistoryCount);
        Check("screen kept", "3|4|5|6", View(t, 0));

        Check("no history on alt", 0, New("\x1b[?1049h1\r\n2\r\n3\r\n4\r\n5").HistoryCount);
        Check("no history in region", 0, New("\x1b[2;4r\x1b[4;1H\n\n").HistoryCount);
        Check("no history on delete line", 0, New("1\r\n2\x1b[H\x1b[M").HistoryCount);

        t = New("1\r\n2\r\n3\r\n4");
        t.Resize(10, 2);
        Check("shrink rows", "3|4", View(t, 0));
        Check("shrink history", 2, t.HistoryCount);
        Check("shrink cursor", "1,1", t.CursorX + "," + t.CursorY);
        t.Resize(10, 4);
        Check("grow rows", "1|2|3|4", View(t, 0));
        Check("grow cursor", "1,3", t.CursorX + "," + t.CursorY);

        t = New("abcdefgh");
        t.Resize(4, 4);
        Check("narrow", "abcd", t.Screen.LineText(0));
        Check("narrow cursor", 3, t.CursorX);
        t.Resize(10, 4);
        Check("widen restores", "abcdefgh", t.Screen.LineText(0));
        t.Resize(4, 4);
        Feed(t, "\x1b[2J");
        t.Resize(10, 4);
        Check("clear removes hidden", "", t.Screen.LineText(0));

        t = New("main\x1b[?1049halt");
        t.Resize(20, 6);
        Feed(t, "\x1b[?1049l");
        Check("resize on alt keeps main", "main", t.Screen.LineText(0));
        Check("resize on alt cursor", "4,0", t.CursorX + "," + t.CursorY);
    }

    static string Osc(string token, params string[] fields) =>
        "7777;" + token + ";12;" + Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\0", fields) + "\0"));

    static bool Opens(string name, params string[] args)
    {
        var fields = new System.Collections.Generic.List<string> { "/usr/bin/" + name, "/", "", "" };
        fields.AddRange(args);
        return OpenRequest.Parse(Osc("k", fields.ToArray()), "k").OpensShell();
    }

    static void Requests()
    {
        var r = OpenRequest.Parse(Osc("k", "/usr/bin/ssh", "/tmp", "/sock", "/bin", "-p", "22", "a b"), "k");
        Check("request", "/usr/bin/ssh|/tmp|-p,22,a b|12", r.Path + "|" + r.WorkingDirectory + "|" + string.Join(",", r.Args) + "|" + r.Id);
        Check("wrong token", null, OpenRequest.Parse(Osc("x", "/usr/bin/ssh", "/", "", "", "h"), "k"));
        Check("empty token", null, OpenRequest.Parse(Osc("", "/usr/bin/ssh", "/", "", "", "h"), ""));
        Check("other command", null, OpenRequest.Parse(Osc("k", "/bin/sh", "/", "", "", "-c"), "k"));
        Check("broken base64", null, OpenRequest.Parse("7777;k;12;!!", "k"));

        Check("ssh host", true, Opens("ssh", "host"));
        Check("ssh options", true, Opens("ssh", "-v", "-p", "22", "-i", "key", "u@host"));
        Check("ssh joined value", true, Opens("ssh", "-p22", "-oStrictHostKeyChecking=no", "host"));
        Check("ssh option after host", true, Opens("ssh", "host", "-p", "22"));
        Check("ssh command", false, Opens("ssh", "host", "ls", "-t"));
        Check("ssh tty command", true, Opens("ssh", "-t", "host", "tmux", "a"));
        Check("ssh forward only", false, Opens("ssh", "-fNL", "8080:localhost:80", "host"));
        Check("ssh version", false, Opens("ssh", "-V"));
        Check("ssh no args", false, Opens("ssh"));

        string osc = null;
        var t = new Terminal(10, 4);
        t.Osc += s => osc = s;
        Feed(t, "\x1b]7777;a\x1b\\");
        Check("osc event", "7777;a", osc);
    }

    // Install the wrappers into real shells and check the round trip with a fake ssh
    static void Wrapper(string shell)
    {
        var home = Path.Combine(Path.GetTempPath(), "holonterm test " + Guid.NewGuid().ToString("N"));
        var bin = Path.Combine(home, "bin");
        Directory.CreateDirectory(bin);
        File.WriteAllText(Path.Combine(bin, "ssh"), "#!/bin/sh\n" +
            "if [ \"$1\" = -G ]; then\n" +
            "  port=22; [ \"$2\" = -p ] && port=$3\n" +
            "  for a; do host=$a; done\n" +
            "  echo \"hostname $host\"; echo \"port $port\"; exit\n" +
            "fi\n" +
            "echo \"real:$*\"\n");
        System.Diagnostics.Process.Start("/bin/chmod", "+x \"" + Path.Combine(bin, "ssh") + "\"").WaitForExit();
        // Stand-ins for the commands that list this machine's addresses and look names up
        File.WriteAllText(Path.Combine(bin, "ip"), "#!/bin/sh\necho '    inet 192.0.2.7/24 scope global eth0'\necho '    inet6 2001:db8::7/64 scope global'\n");
        File.WriteAllText(Path.Combine(bin, "getent"), "#!/bin/sh\n[ \"$2\" = my-alias ] && echo '192.0.2.7 STREAM my-alias'\n");
        System.Diagnostics.Process.Start("/bin/chmod", "+x \"" + Path.Combine(bin, "ip") + "\" \"" + Path.Combine(bin, "getent") + "\"").WaitForExit();
        var rc = "PATH=\"$HOME/bin:$PATH\"\nPS1='$ '\nHISTFILE=/dev/null\n";
        File.WriteAllText(Path.Combine(home, ".zshrc"), rc);
        File.WriteAllText(Path.Combine(home, ".bash_profile"), rc);

        var integration = new ShellIntegration(Path.Combine(home, "shell"));
        var env = PtySession.BaseEnvironment();
        env["HOME"] = home;
        env.Remove("ZDOTDIR");
        integration.Apply(env);

        var t = new Terminal(200, 50);
        OpenRequest request = null;
        var reader = new OpenRequestReader(integration.Token);
        t.Osc += s => request = reader.Read(s) ?? request;
        using (var pty = PtySession.Start(shell, new[] { "-" + Path.GetFileName(shell) }, env, home, 200, 50))
        {
            Action<string> send = s => pty.Write(Encoding.UTF8.GetBytes(s));
            var buf = new byte[4096];
            Func<Func<bool>, bool> wait = done =>
            {
                for (int i = 0; i < 500 && !done(); i++)
                {
                    int n = pty.Read(buf);
                    if (n > 0) t.Feed(buf, n);
                    else Thread.Sleep(10);
                }
                return done();
            };
            Func<string> screen = () =>
            {
                var sb = new StringBuilder();
                for (int y = 0; y < 50; y++) sb.AppendLine(t.Screen.LineText(y));
                return sb.ToString();
            };

            wait(() => screen().Contains("$"));
            send("ssh -p 22 'my host'; echo code=$?\r");
            Check(shell + " request", true, wait(() => request != null));
            if (request == null) { Console.WriteLine(screen()); return; }
            Check(shell + " args", "-p,22,my host", string.Join(",", request.Args));
            Check(shell + " path", Path.Combine(bin, "ssh"), request.Path);
            send(OpenRequest.Response(request.Id, "7"));
            Check(shell + " exit code", true, wait(() => screen().Contains("code=7")));

            request = null;
            request = null;
            send("ssh -p 22 bghost &\r");
            Check(shell + " background request", true, wait(() => request != null && request.Background));
            if (request != null) Check(shell + " background args", "-p,22,bghost", string.Join(",", request.Args));
            request = null;
            send("ssh -l me -t bghost top &\r");
            Check(shell + " background tty command", true, wait(() => request != null && request.Background));
            request = null;
            send("ssh -o X=y bghost uptime &\r");
            Check(shell + " background command runs here", true, wait(() => screen().Contains("real:-o X=y bghost uptime")));
            Check(shell + " background command not requested", true, request == null);

            request = null;
            send("ssh host uptime\r");
            wait(() => request != null);
            if (request != null) send(OpenRequest.Response(request.Id, "pass"));
            Check(shell + " passthrough", true, wait(() => screen().Contains("real:host uptime")));

            request = null;
            send("ssh localhost\r");
            Check(shell + " self runs here", true, wait(() => screen().Contains("real:localhost")));
            send("ssh \"$(uname -n)\"; echo done=self\r");
            Check(shell + " own name runs here", true, wait(() => screen().Contains("done=self")));
            foreach (var self in new[] { "192.0.2.7", "2001:db8::7", "my-alias" })
            {
                send("ssh " + self + "\r");
                Check(shell + " own address " + self, true, wait(() => screen().Contains("real:" + self)));
            }
            Check(shell + " self not requested", null, request);
            send("ssh 192.0.2.70\r");
            Check(shell + " another address", true, wait(() => request != null));
            if (request != null) send(OpenRequest.Response(request.Id, "0"));
            request = null;
            send("ssh -p 2201 localhost\r");
            Check(shell + " other port on localhost", true, wait(() => request != null));
            if (request != null) send(OpenRequest.Response(request.Id, "0"));

            request = null;
            send("ssh piped | cat; echo token=[$HOLONTERM_TOKEN]\r");
            Check(shell + " pipe bypass", true, wait(() => screen().Contains("real:piped")));
            Check(shell + " token hidden", true, wait(() => screen().Contains("token=[]")));
            Check(shell + " no request", null, request);
        }
        Directory.Delete(home, true);
    }

    static OpenRequest Request(string name, params string[] args) => new OpenRequest
    {
        Id = "1", Path = "/usr/bin/" + name, WorkingDirectory = "/tmp", AuthSock = "", SearchPath = "", Args = args
    };

    static string Decode(string remote)
    {
        var b64 = remote.Substring(remote.IndexOf("echo ") + 5);
        return Encoding.UTF8.GetString(Convert.FromBase64String(b64.Substring(0, b64.IndexOf(' '))));
    }

    static void Connections()
    {
        var first = Connection.FromLocal(Request("ssh", "-p", "22", "-L", "1:h:2", "-AD9", "a"));
        var args = first.Arguments();
        Check("hop1 args", "-t,-p,22,-L,1:h:2,-AD9,a", string.Join(",", args.GetRange(0, args.Count - 1)));
        Check("hop1 installs", true, Decode(args[args.Count - 1]).Contains(first.Token));

        var evil = "x'; touch /tmp/pwned; '";
        var second = first.Next(Request("ssh", "-oProxyCommand=evil", evil));
        args = second.Arguments();
        Check("remote args stay remote", "-t,-p,22,-A,a", string.Join(",", args.GetRange(0, args.Count - 1)));
        var script = Decode(args[args.Count - 1]);
        var expected = "exec ssh '-t' '-oProxyCommand=evil' " + @"'x'\''; touch /tmp/pwned; '\''' " + "'exec /bin/sh";
        Check("quoted", true, script.Contains(expected));
        Check("title", "ssh a > b", first.Next(Request("ssh", "-v", "b")).Title);
        Check("new token per hop", false, first.Token == second.Token);

        var command = Connection.FromLocal(Request("ssh", "-t", "a", "tmux"));
        Check("no install with command", null, command.Token);
        Check("command untouched", "-t,a,tmux", string.Join(",", command.Arguments()));
    }

    sealed class Session : IDisposable
    {
        public readonly Terminal Terminal = new Terminal(200, 50);
        public OpenRequest Request;
        readonly IPty pty;
        readonly byte[] buf = new byte[4096];

        public Session(IPty pty, string token)
        {
            this.pty = pty;
            var reader = new OpenRequestReader(token);
            Terminal.Osc += s => Request = reader.Read(s) ?? Request;
            Terminal.Reply += Send;
        }

        public void Send(string s) => pty.Write(Encoding.UTF8.GetBytes(s));

        public string Screen
        {
            get
            {
                var sb = new StringBuilder();
                for (int y = 0; y < 50; y++) sb.AppendLine(Terminal.Screen.LineText(y));
                return sb.ToString();
            }
        }

        public bool Wait(Func<bool> done)
        {
            for (int i = 0; i < 1500 && !done(); i++)
            {
                int n = pty.Read(buf);
                if (n > 0) Terminal.Feed(buf, n);
                else Thread.Sleep(10);
            }
            if (!done()) Console.WriteLine(Screen.TrimEnd());
            return done();
        }

        public void Dispose() => pty.Dispose();
    }

    // Run the script for remote hosts in the local shells and check it
    static void Bootstrap(string shell)
    {
        if (!File.Exists(shell)) return;
        var home = Path.Combine(Path.GetTempPath(), "holonterm-remote-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(home);
        var rc = "PS1='$ '\nHISTFILE=/dev/null\nMARK=rc-loaded\n";
        foreach (var name in new[] { ".zshrc", ".profile", ".bash_profile" }) File.WriteAllText(Path.Combine(home, name), rc);

        var env = PtySession.BaseEnvironment();
        env["HOME"] = home;
        env["SHELL"] = shell;
        env["TMPDIR"] = home;
        env.Remove("ZDOTDIR");
        env.Remove("ENV");
        var token = ShellIntegration.NewToken();
        var argv = new[] { "sh", "-c", ShellIntegration.Bootstrap(token) };
        using (var s = new Session(PtySession.Start("/bin/sh", argv, env, home, 200, 50), token))
        {
            s.Wait(() => s.Screen.Contains("$"));
            s.Send("ssh bghost &\r");
            Check(shell + " remote background", true, s.Wait(() => s.Request != null && s.Request.Background));
            s.Request = null;
            s.Send("echo $MARK; ssh host2; echo code=$?\r");
            Check(shell + " remote request", true, s.Wait(() => s.Request != null));
            if (s.Request != null)
            {
                Check(shell + " remote args", "ssh:host2", s.Request.Name + ":" + string.Join(",", s.Request.Args));
                s.Send(OpenRequest.Response(s.Request.Id, "3"));
                Check(shell + " remote exit code", true, s.Wait(() => s.Screen.Contains("code=3")));
                Check(shell + " user rc", true, s.Screen.Contains("rc-loaded"));
            }
            Check(shell + " temp removed", 0, Directory.GetDirectories(home, "holonterm.*").Length);
        }
        Directory.Delete(home, true);
    }

    // Real connections to docker/ssh-lab. Runs only when HOLONTERM_SSH_CONFIG is set
    static void MultiHop(string config)
    {
        var request = Request("ssh", "-F", config, "container-1");
        var connections = new[] { Connection.FromLocal(request), null, null };
        var sessions = new Session[3];
        for (int i = 0; i < 3; i++)
        {
            var c = connections[i];
            sessions[i] = new Session(c.Start(200, 50), c.Token);
            var s = sessions[i];
            Check("hop " + (i + 1) + " prompt", true, s.Wait(() => s.Screen.Contains("container-" + (i + 1) + ":~$")));
            if (i == 2) break;
            s.Send("ssh container-" + (i + 2) + "; echo code=$?\r");
            Check("hop " + (i + 1) + " request", true, s.Wait(() => s.Request != null));
            if (s.Request == null) return;
            connections[i + 1] = c.Next(s.Request);
        }
        for (int i = 2; i > 0; i--)
        {
            var parent = sessions[i - 1];
            sessions[i].Send("exit " + i + "\r");
            sessions[i].Wait(() => sessions[i].Screen.Contains("logout") || sessions[i].Screen.Contains("exit " + i));
            parent.Send(OpenRequest.Response(parent.Request.Id, i.ToString()));
            Check("hop " + i + " resumes", true, parent.Wait(() => parent.Screen.Contains("code=" + i)));
        }
        foreach (var s in sessions) s.Dispose();
    }

    static void SettingsFile()
    {
        var home = Path.Combine(Path.GetTempPath(), "holonterm-settings-" + Guid.NewGuid());
        var path = Settings.PathFor(false, home, null, null);
        Check("settings path", Path.Combine(home, ".config", "holonterm", "settings"), path);
        Check("settings path XDG", Path.Combine("/xdg", "holonterm", "settings"), Settings.PathFor(false, home, null, "/xdg"));
        Check("settings path relative XDG", path, Settings.PathFor(false, home, null, "xdg"));
        Check("settings path Windows", Path.Combine("data", "HolonTerm", "settings"), Settings.PathFor(true, home, "data", null));

        Check("settings missing file", 1f, Settings.Load(path).FontScale);
        new Settings { FontScale = 1.21f, FullScreen = true }.Save(path);
        Check("settings file", "font_scale = 1.21\nwindow_mode = fullscreen\n", File.ReadAllText(path));
        Check("settings scale", 1.21f, Settings.Load(path).FontScale);
        Check("settings full screen", true, Settings.Load(path).FullScreen);
        new Settings().Save(path);
        Check("settings window", false, Settings.Load(path).FullScreen);

        File.WriteAllText(path, "# comment\n\nfont_scale=2\r\nunknown = 1\nwindow_mode = maximized\n");
        Check("settings hand edited", 2f, Settings.Load(path).FontScale);
        Check("settings invalid mode", false, Settings.Load(path).FullScreen);
        foreach (var value in new[] { "9", "0", "NaN", "big", "1,5", "" })
        {
            File.WriteAllText(path, "font_scale = " + value);
            Check("settings invalid scale " + value, 1f, Settings.Load(path).FontScale);
        }
        Directory.Delete(home, true);
    }

    static void PtyRoundTrip()
    {
        Environment.SetEnvironmentVariable("SHELL", "/bin/sh");
        var t = new Terminal(80, 24);
        using var pty = PtySession.StartLoginShell(80, 24);
        t.Reply += r => pty.Write(Encoding.UTF8.GetBytes(r));
        pty.Resize(91, 33);
        t.Resize(91, 33);
        pty.Write(Encoding.UTF8.GetBytes("clear; stty size; echo 日本語$((6*7)); exit\n"));
        var buf = new byte[4096];
        var seen = new StringBuilder();
        int n = 0;
        for (int i = 0; i < 500 && (n = pty.Read(buf)) >= 0; i++)
        {
            if (n == 0) { Thread.Sleep(10); continue; }
            t.Feed(buf, n);
        }
        for (int y = 0; y < 33; y++) seen.AppendLine(t.Screen.LineText(y));
        Check("pty size", true, seen.ToString().Contains("33 91"));
        Check("pty output", true, seen.ToString().Contains("日本語42"));
        Check("pty exit detected", -1, n);
        int? code = null;
        for (int i = 0; i < 100 && code == null; i++) { code = pty.TryGetExitCode(); Thread.Sleep(10); }
        Check("pty exit code", 0, code);
    }
}
