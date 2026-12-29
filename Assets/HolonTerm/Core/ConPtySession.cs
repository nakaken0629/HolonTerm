using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace HolonTerm.Core
{
    /// <summary>A child process on a Windows pseudo console (ConPTY, Windows 10 1809 or later).</summary>
    public sealed class ConPtySession : IPty
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Coord { public short X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct StartupInfo
        {
            public int cb;
            public IntPtr lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct StartupInfoEx { public StartupInfo StartupInfo; public IntPtr lpAttributeList; }

        [StructLayout(LayoutKind.Sequential)]
        struct ProcessInformation { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

        const string Kernel = "kernel32.dll";
        const int ExtendedStartupInfo = 0x00080000, UnicodeEnvironment = 0x00000400, UseStdHandles = 0x00000100;
        static readonly IntPtr PseudoConsoleAttribute = (IntPtr)0x00020016;

        [DllImport(Kernel, SetLastError = true)] static extern bool CreatePipe(out IntPtr read, out IntPtr write, IntPtr attributes, int size);
        [DllImport(Kernel)] static extern int CreatePseudoConsole(Coord size, IntPtr input, IntPtr output, uint flags, out IntPtr console);
        [DllImport(Kernel)] static extern int ResizePseudoConsole(IntPtr console, Coord size);
        [DllImport(Kernel)] static extern void ClosePseudoConsole(IntPtr console);
        [DllImport(Kernel, SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
        [DllImport(Kernel, SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returned);
        [DllImport(Kernel)] static extern void DeleteProcThreadAttributeList(IntPtr list);
        [DllImport(Kernel, SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CreateProcessW(string application, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inherit, int flags, IntPtr environment, string directory, ref StartupInfoEx startup, out ProcessInformation info);
        [DllImport(Kernel, SetLastError = true)] static extern bool PeekNamedPipe(IntPtr pipe, IntPtr buffer, int size, IntPtr read, out int available, IntPtr left);
        [DllImport(Kernel, SetLastError = true)] static extern bool ReadFile(IntPtr file, byte[] buffer, int count, out int read, IntPtr overlapped);
        [DllImport(Kernel, SetLastError = true)] static extern bool WriteFile(IntPtr file, byte[] buffer, int count, out int written, IntPtr overlapped);
        [DllImport(Kernel)] static extern int WaitForSingleObject(IntPtr handle, int milliseconds);
        [DllImport(Kernel)] static extern bool GetExitCodeProcess(IntPtr process, out int code);
        [DllImport(Kernel)] static extern bool TerminateProcess(IntPtr process, int code);
        [DllImport(Kernel)] static extern bool CloseHandle(IntPtr handle);

        IntPtr console, input, output, process;
        int? exitCode;
        bool closingConsole, disposed;
        // Writing to a pipe can block, so it is done away from the main thread
        readonly BlockingCollection<byte[]> writes = new BlockingCollection<byte[]>();

        public static ConPtySession Start(string path, IEnumerable<string> argv, Dictionary<string, string> env,
                                          string cwd, int cols, int rows)
        {
            var s = new ConPtySession();
            if (!CreatePipe(out var inputRead, out s.input, IntPtr.Zero, 0) ||
                !CreatePipe(out s.output, out var outputWrite, IntPtr.Zero, 0))
                throw new InvalidOperationException("Could not create a pipe");
            int result = CreatePseudoConsole(Size(cols, rows), inputRead, outputWrite, 0, out s.console);
            CloseHandle(inputRead);
            CloseHandle(outputWrite);
            if (result != 0) throw new InvalidOperationException("Could not create a pseudo console: 0x" + result.ToString("x8"));

            var listSize = IntPtr.Zero;
            InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref listSize);
            var list = Marshal.AllocHGlobal(listSize);
            var block = Marshal.StringToHGlobalUni(EnvironmentBlock(env));
            try
            {
                if (!InitializeProcThreadAttributeList(list, 1, 0, ref listSize) ||
                    !UpdateProcThreadAttribute(list, 0, PseudoConsoleAttribute, s.console, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero))
                    throw new InvalidOperationException("Could not attach the pseudo console");

                var startup = new StartupInfoEx { lpAttributeList = list };
                startup.StartupInfo.cb = Marshal.SizeOf<StartupInfoEx>();
                // Null standard handles keep the child from using ours instead of the pseudo console
                startup.StartupInfo.dwFlags = UseStdHandles;

                var line = new StringBuilder(WindowsCommandLine.Join(argv));
                if (!CreateProcessW(path, line, IntPtr.Zero, IntPtr.Zero, false, ExtendedStartupInfo | UnicodeEnvironment,
                                    block, string.IsNullOrEmpty(cwd) ? null : cwd, ref startup, out var info))
                {
                    s.Dispose();
                    throw new InvalidOperationException("Could not start: " + path + " (" + Marshal.GetLastWin32Error() + ")");
                }
                CloseHandle(info.hThread);
                s.process = info.hProcess;
                DeleteProcThreadAttributeList(list);
            }
            finally
            {
                Marshal.FreeHGlobal(list);
                Marshal.FreeHGlobal(block);
            }
            new Thread(s.WriteLoop) { IsBackground = true }.Start();
            return s;
        }

        static Coord Size(int cols, int rows) => new Coord { X = (short)cols, Y = (short)rows };

        /// <summary>"name=value" entries sorted by name, each ended by NUL. Marshalling adds the final NUL.</summary>
        static string EnvironmentBlock(Dictionary<string, string> env) =>
            string.Concat(env.OrderBy(e => e.Key, StringComparer.OrdinalIgnoreCase).Select(e => e.Key + "=" + e.Value + "\0"));

        public int Read(byte[] buffer)
        {
            if (disposed) return -1;
            // The pipe stays open after the process exits, until the pseudo console is closed.
            // Closing waits for the output to be read, so it runs on another thread while we keep reading
            if (!closingConsole && WaitForSingleObject(process, 0) == 0) CloseConsole();

            if (!PeekNamedPipe(output, IntPtr.Zero, 0, IntPtr.Zero, out int available, IntPtr.Zero)) return -1;
            if (available == 0) return 0;
            return ReadFile(output, buffer, Math.Min(available, buffer.Length), out int read, IntPtr.Zero) ? read : -1;
        }

        public void Write(byte[] data)
        {
            if (!disposed) writes.Add((byte[])data.Clone());
        }

        void WriteLoop()
        {
            foreach (var data in writes.GetConsumingEnumerable())
            {
                var rest = data;
                while (rest.Length > 0)
                {
                    if (!WriteFile(input, rest, rest.Length, out int written, IntPtr.Zero) || written <= 0) return;
                    rest = rest.Skip(written).ToArray();
                }
            }
        }

        public void Resize(int cols, int rows)
        {
            if (!disposed && !closingConsole) ResizePseudoConsole(console, Size(cols, rows));
        }

        public int? TryGetExitCode()
        {
            if (exitCode == null && process != IntPtr.Zero && WaitForSingleObject(process, 0) == 0 &&
                GetExitCodeProcess(process, out int code))
                exitCode = code;
            return exitCode;
        }

        void CloseConsole()
        {
            if (closingConsole || console == IntPtr.Zero) return;
            closingConsole = true;
            var handle = console;
            new Thread(() => ClosePseudoConsole(handle)) { IsBackground = true }.Start();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            writes.CompleteAdding();
            if (process != IntPtr.Zero && WaitForSingleObject(process, 0) != 0) TerminateProcess(process, 129);
            // With our end of the output closed first, closing the console cannot wait for us
            CloseHandle(output);
            CloseConsole();
            CloseHandle(input);
            if (process != IntPtr.Zero) CloseHandle(process);
        }
    }
}
