using System;

namespace HolonTerm.Core
{
    /// <summary>What a terminal window talks to: a process on a pseudo terminal, or something acting like one.</summary>
    public interface IPty : IDisposable
    {
        /// <summary>Returns what could be read. 0 means no data, -1 means it has ended.</summary>
        int Read(byte[] buffer);
        void Write(byte[] data);
        void Resize(int cols, int rows);
        /// <summary>Exit code once Read has returned -1. Null if it has not exited yet.</summary>
        int? TryGetExitCode();
    }
}
