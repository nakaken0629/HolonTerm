using System.Collections.Generic;

namespace HolonTerm.Core
{
    /// <summary>Reads ssh arguments.</summary>
    public sealed class SshCommandLine
    {
        const string WithValue = "BbcDEeFIiJLlmOoPpQRSWw";
        const string NoShellFlags = "NfGVQOWTns";
        const string Forwarding = "LRD";

        public string Destination;
        public bool HasCommand, ForceTty, NoShell;
        /// <summary>The arguments without port forwarding, for connecting to the same destination again.</summary>
        public readonly List<string> WithoutForwarding = new List<string>();

        public static SshCommandLine Parse(IReadOnlyList<string> args)
        {
            var c = new SshCommandLine();
            bool optionsEnded = false;
            for (int i = 0; i < args.Count; i++)
            {
                var a = args[i];
                if (c.HasCommand) c.WithoutForwarding.Add(a);
                else if (!optionsEnded && a == "--") { optionsEnded = true; c.WithoutForwarding.Add(a); }
                else if (!optionsEnded && a.Length > 1 && a[0] == '-')
                {
                    int k = 1;
                    for (; k < a.Length; k++)
                    {
                        if (NoShellFlags.IndexOf(a[k]) >= 0) c.NoShell = true;
                        if (a[k] == 't') c.ForceTty = true;
                        if (WithValue.IndexOf(a[k]) >= 0) break;
                    }
                    bool takesValue = k < a.Length;
                    bool separate = takesValue && k == a.Length - 1 && i + 1 < args.Count;
                    if (takesValue && Forwarding.IndexOf(a[k]) >= 0)
                    {
                        if (k > 1) c.WithoutForwarding.Add(a.Substring(0, k));
                    }
                    else
                    {
                        c.WithoutForwarding.Add(a);
                        if (separate) c.WithoutForwarding.Add(args[i + 1]);
                    }
                    if (separate) i++; // the value is the next argument
                }
                else
                {
                    if (c.Destination == null) c.Destination = a;
                    else c.HasCommand = true;
                    c.WithoutForwarding.Add(a);
                }
            }
            return c;
        }
    }
}
