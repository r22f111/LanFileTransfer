using System;

namespace LanFileTransfer.Core
{
    /// <summary>Progress of a single file, raised from the I/O thread.</summary>
    public sealed class TransferProgressEventArgs : EventArgs
    {
        public TransferProgressEventArgs(
            string fileName,
            long bytesTransferred,
            long totalBytes,
            double bytesPerSecond,
            string remote = "")
        {
            FileName = fileName;
            BytesTransferred = bytesTransferred;
            TotalBytes = totalBytes;
            BytesPerSecond = bytesPerSecond;
            Remote = remote;
        }

        public string FileName { get; }

        public long BytesTransferred { get; }

        public long TotalBytes { get; }

        public double BytesPerSecond { get; }

        public string Remote { get; }

        /// <summary>0..1, never throws for empty files.</summary>
        public double Ratio => TotalBytes <= 0 ? 1.0 : Math.Min(1.0, (double)BytesTransferred / TotalBytes);

        public double MegabytesPerSecond => BytesPerSecond / (1024.0 * 1024.0);
    }

    /// <summary>A file was fully written to disk (receiver) or sent (sender).</summary>
    public sealed class TransferCompletedEventArgs : EventArgs
    {
        public TransferCompletedEventArgs(
            string fileName,
            string path,
            long bytes,
            double seconds,
            bool acknowledged,
            string remote)
        {
            FileName = fileName;
            Path = path;
            Bytes = bytes;
            Seconds = seconds;
            Acknowledged = acknowledged;
            Remote = remote;
        }

        public string FileName { get; }

        /// <summary>Local path: where the file was saved, or what was uploaded.</summary>
        public string Path { get; }

        public long Bytes { get; }

        public double Seconds { get; }

        /// <summary>True when the peer confirmed the payload with "OK".</summary>
        public bool Acknowledged { get; }

        public string Remote { get; }

        public double MegabytesPerSecond => ByteFormat.MegabytesPerSecond(Bytes, Seconds);
    }

    /// <summary>A transfer was rejected or broke halfway.</summary>
    public sealed class TransferFailedEventArgs : EventArgs
    {
        public TransferFailedEventArgs(string message, string remote = "")
        {
            Message = message;
            Remote = remote;
        }

        public string Message { get; }

        public string Remote { get; }
    }

    internal static class ByteFormat
    {
        public static double MegabytesPerSecond(long bytes, double seconds)
        {
            return seconds <= 0.001 ? 0.0 : bytes / (1024.0 * 1024.0) / seconds;
        }
    }
}
