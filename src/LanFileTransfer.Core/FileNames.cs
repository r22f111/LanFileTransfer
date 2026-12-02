using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LanFileTransfer.Core
{
    /// <summary>
    /// Turns a remote supplied name into something safe to create on this machine.
    /// </summary>
    public static class FileNames
    {
        /// <summary>Windows device names that cannot be used as a file name.</summary>
        private static readonly HashSet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        private const int MaxNameLength = 180;

        /// <summary>
        /// Strips every path component and every character that is invalid on
        /// Windows, then guards against device names and overlong names.
        /// </summary>
        public static string Sanitize(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return FallbackName();
            }

            // Both separators are handled explicitly: a peer running on Linux may
            // send "..\..\evil.txt", which Path.GetFileName would keep intact.
            var name = raw!.Replace('\\', '/');
            var slash = name.LastIndexOf('/');
            if (slash >= 0)
            {
                name = name.Substring(slash + 1);
            }

            var builder = new StringBuilder(name.Length);
            foreach (var c in name)
            {
                if (c < 32 || c == 127)
                {
                    continue;
                }

                switch (c)
                {
                    case '<':
                    case '>':
                    case ':':
                    case '"':
                    case '/':
                    case '\\':
                    case '|':
                    case '?':
                    case '*':
                        continue;
                    default:
                        builder.Append(c);
                        break;
                }
            }

            var cleaned = builder.ToString().Trim(' ', '.');
            if (cleaned.Length == 0)
            {
                return FallbackName();
            }

            var stem = Path.GetFileNameWithoutExtension(cleaned);
            if (Reserved.Contains(stem))
            {
                cleaned = "_" + cleaned;
            }

            if (cleaned.Length > MaxNameLength)
            {
                var extension = Path.GetExtension(cleaned);
                if (extension.Length > 16)
                {
                    extension = string.Empty;
                }

                cleaned = cleaned.Substring(0, MaxNameLength - extension.Length) + extension;
            }

            return cleaned;
        }

        /// <summary>
        /// Returns <paramref name="path"/> or the first free "name (n).ext" variant.
        /// </summary>
        public static string MakeUnique(string path)
        {
            if (!File.Exists(path))
            {
                return path;
            }

            var directory = Path.GetDirectoryName(path) ?? string.Empty;
            var name = Path.GetFileNameWithoutExtension(path);
            var extension = Path.GetExtension(path);

            for (var i = 1; i < 10000; i++)
            {
                var candidate = Path.Combine(
                    directory,
                    name + " (" + i.ToString(CultureInfo.InvariantCulture) + ")" + extension);
                if (!File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return Path.Combine(
                directory,
                name + "_" + DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture) + extension);
        }

        /// <summary>Formats a byte count the way the UI shows it.</summary>
        public static string Human(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024)
            {
                return (bytes / (1024.0 * 1024 * 1024)).ToString("N2", CultureInfo.CurrentCulture) + " GB";
            }

            if (bytes >= 1024L * 1024)
            {
                return (bytes / (1024.0 * 1024)).ToString("N1", CultureInfo.CurrentCulture) + " MB";
            }

            if (bytes >= 1024L)
            {
                return (bytes / 1024.0).ToString("N1", CultureInfo.CurrentCulture) + " KB";
            }

            return bytes.ToString(CultureInfo.CurrentCulture) + " B";
        }

        private static string FallbackName()
        {
            return "recv_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        }
    }
}
