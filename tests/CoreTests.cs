using System;
using System.Text;
using System.Threading;
using Holoterm.Core;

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

        PtyRoundTrip();
        Console.WriteLine($"{total - failed}/{total} passed");
        return failed == 0 ? 0 : 1;
    }

    static void PtyRoundTrip()
    {
        Environment.SetEnvironmentVariable("SHELL", "/bin/sh");
        var t = new Terminal(80, 24);
        using var pty = PtySession.StartLoginShell(80, 24);
        t.Reply += r => pty.Write(Encoding.UTF8.GetBytes(r));
        pty.Write(Encoding.UTF8.GetBytes("clear; stty size; echo 日本語$((6*7)); exit\n"));
        var buf = new byte[4096];
        var seen = new StringBuilder();
        int n = 0;
        for (int i = 0; i < 500 && (n = pty.Read(buf)) >= 0; i++)
        {
            if (n == 0) { Thread.Sleep(10); continue; }
            t.Feed(buf, n);
        }
        for (int y = 0; y < 24; y++) seen.AppendLine(t.Screen.LineText(y));
        Check("pty size", true, seen.ToString().Contains("24 80"));
        Check("pty output", true, seen.ToString().Contains("日本語42"));
        Check("pty exit detected", -1, n);
    }
}
