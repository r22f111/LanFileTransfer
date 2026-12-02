using System;
using System.IO;
using System.Text;

namespace LanFileTransfer.Core
{
    /// <summary>
    /// Result of trying to read a <see cref="FileHeader"/> from a stream.
    /// </summary>
    public enum HeaderStatus
    {
        Ok = 0,
        Truncated = 1,
        BadMagic = 2,
        BadFileNameLength = 3,
        BadFileSize = 4,
    }

    /// <summary>
    /// File name + payload length announced by the sender.
    /// </summary>
    public sealed class FileHeader
    {
        public FileHeader(string fileName, long fileSize)
        {
            FileName = fileName;
            FileSize = fileSize;
        }

        /// <summary>File name exactly as it arrived on the wire (not yet sanitized).</summary>
        public string FileName { get; }

        /// <summary>Number of payload bytes that follow the header.</summary>
        public long FileSize { get; }
    }

    /// <summary>
    /// Wire format of LFT1, the transfer protocol used by 局域网快传.
    /// <code>
    /// +--------+-----------+------------------+-------------------+
    /// | "LFT1" | nameLen   | name (UTF-8)     | size (int64)      |
    /// | 4 B    | int32 LE  | nameLen bytes    | 8 B little endian |
    /// +--------+-----------+------------------+-------------------+
    /// | payload ...                                                |
    /// +------------------------------------------------------------+
    /// receiver replies with ASCII "OK" once the payload is written |
    /// </code>
    /// Integers are little endian so the layout matches
    /// <see cref="BinaryWriter"/> output byte for byte.
    /// </summary>
    public static class Protocol
    {
        /// <summary>Stream marker. Doubles as the protocol version.</summary>
        public const string Magic = "LFT1";

        public const int DefaultPort = 50505;

        /// <summary>Socket and file buffer size: 1 MiB.</summary>
        public const int BufferSize = 1024 * 1024;

        /// <summary>Upper bound for the UTF-8 encoded file name.</summary>
        public const int MaxFileNameBytes = 4096;

        /// <summary>Acknowledgement written back after a payload is persisted.</summary>
        public static readonly byte[] Ack = Encoding.ASCII.GetBytes("OK");

        private static readonly byte[] MagicBytes = Encoding.ASCII.GetBytes(Magic);

        /// <summary>
        /// Writes the fixed header. Always little endian.
        /// </summary>
        public static void WriteHeader(Stream stream, string fileName, long fileSize)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (string.IsNullOrEmpty(fileName))
            {
                throw new ArgumentException("File name must not be empty.", nameof(fileName));
            }

            if (fileSize < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(fileSize), "File size must be >= 0.");
            }

            var nameBytes = Encoding.UTF8.GetBytes(fileName);
            if (nameBytes.Length > MaxFileNameBytes)
            {
                throw new ArgumentException(
                    "UTF-8 encoded file name exceeds " + MaxFileNameBytes + " bytes.", nameof(fileName));
            }

            stream.Write(MagicBytes, 0, MagicBytes.Length);
            WriteInt32(stream, nameBytes.Length);
            stream.Write(nameBytes, 0, nameBytes.Length);
            WriteInt64(stream, fileSize);
            stream.Flush();
        }

        /// <summary>
        /// Reads and validates a header. Never throws on malformed input: the
        /// caller gets a status plus a human readable reason instead.
        /// </summary>
        public static HeaderStatus TryReadHeader(Stream stream, out FileHeader? header, out string? error)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            header = null;
            error = null;

            var magic = new byte[MagicBytes.Length];
            if (ReadExact(stream, magic, 0, magic.Length) != magic.Length)
            {
                error = "连接在握手阶段就断开了";
                return HeaderStatus.Truncated;
            }

            for (var i = 0; i < magic.Length; i++)
            {
                if (magic[i] != MagicBytes[i])
                {
                    error = "magic 不匹配，对方不是 LFT1 客户端";
                    return HeaderStatus.BadMagic;
                }
            }

            var lengthBytes = new byte[4];
            if (ReadExact(stream, lengthBytes, 0, 4) != 4)
            {
                error = "读取文件名长度失败";
                return HeaderStatus.Truncated;
            }

            var nameLength = ToInt32(lengthBytes, 0);
            if (nameLength <= 0 || nameLength > MaxFileNameBytes)
            {
                error = "文件名长度异常: " + nameLength;
                return HeaderStatus.BadFileNameLength;
            }

            var nameBuffer = new byte[nameLength];
            if (ReadExact(stream, nameBuffer, 0, nameLength) != nameLength)
            {
                error = "读取文件名失败";
                return HeaderStatus.Truncated;
            }

            var sizeBytes = new byte[8];
            if (ReadExact(stream, sizeBytes, 0, 8) != 8)
            {
                error = "读取文件大小失败";
                return HeaderStatus.Truncated;
            }

            var size = ToInt64(sizeBytes, 0);
            if (size < 0)
            {
                error = "文件大小异常: " + size;
                return HeaderStatus.BadFileSize;
            }

            header = new FileHeader(Encoding.UTF8.GetString(nameBuffer), size);
            return HeaderStatus.Ok;
        }

        /// <summary>
        /// Reads until <paramref name="count"/> bytes are consumed or the peer closes.
        /// </summary>
        /// <returns>Number of bytes actually read.</returns>
        public static int ReadExact(Stream stream, byte[] buffer, int offset, int count)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            var total = 0;
            while (total < count)
            {
                var read = stream.Read(buffer, offset + total, count - total);
                if (read <= 0)
                {
                    break;
                }

                total += read;
            }

            return total;
        }

        private static void WriteInt32(Stream stream, int value)
        {
            var buffer = new byte[4];
            buffer[0] = (byte)value;
            buffer[1] = (byte)(value >> 8);
            buffer[2] = (byte)(value >> 16);
            buffer[3] = (byte)(value >> 24);
            stream.Write(buffer, 0, buffer.Length);
        }

        private static void WriteInt64(Stream stream, long value)
        {
            var buffer = new byte[8];
            for (var i = 0; i < 8; i++)
            {
                buffer[i] = (byte)(value >> (8 * i));
            }

            stream.Write(buffer, 0, buffer.Length);
        }

        private static int ToInt32(byte[] buffer, int offset)
        {
            return buffer[offset]
                | (buffer[offset + 1] << 8)
                | (buffer[offset + 2] << 16)
                | (buffer[offset + 3] << 24);
        }

        private static long ToInt64(byte[] buffer, int offset)
        {
            long value = 0;
            for (var i = 0; i < 8; i++)
            {
                value |= (long)buffer[offset + i] << (8 * i);
            }

            return value;
        }
    }
}
