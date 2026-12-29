using System;
using System.Collections.Generic;
using System.IO;

namespace HolonTerm.Core
{
    /// <summary>Reads the host names a user has set up in an ssh config file.</summary>
    public static class SshConfig
    {
        /// <summary>Names of the Host entries in order, without patterns. Include lines are followed.</summary>
        public static List<string> Hosts(string path)
        {
            var hosts = new List<string>();
            Read(path, Path.GetDirectoryName(path), hosts, 0);
            return hosts;
        }

        static void Read(string path, string baseDirectory, List<string> hosts, int depth)
        {
            string[] lines;
            try { lines = File.ReadAllLines(path); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }

            foreach (var line in lines)
            {
                var words = line.Split(new[] { ' ', '\t', '=', '"' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length < 2 || words[0].StartsWith("#")) continue;
                bool include = words[0].Equals("Include", StringComparison.OrdinalIgnoreCase);
                if (!include && !words[0].Equals("Host", StringComparison.OrdinalIgnoreCase)) continue;
                for (int i = 1; i < words.Length && !words[i].StartsWith("#"); i++)
                {
                    if (include) { if (depth < 4) Include(words[i], baseDirectory, hosts, depth + 1); }
                    else if (words[i].IndexOfAny(new[] { '*', '?', '!' }) < 0 && !hosts.Contains(words[i])) hosts.Add(words[i]);
                }
            }
        }

        static void Include(string pattern, string baseDirectory, List<string> hosts, int depth)
        {
            if (pattern.StartsWith("~/"))
                pattern = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), pattern.Substring(2));
            else if (!Path.IsPathRooted(pattern)) pattern = Path.Combine(baseDirectory, pattern);

            var directory = Path.GetDirectoryName(pattern);
            if (directory == null || !Directory.Exists(directory)) return;
            var files = Directory.GetFiles(directory, Path.GetFileName(pattern));
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var file in files) Read(file, baseDirectory, hosts, depth);
        }
    }
}
