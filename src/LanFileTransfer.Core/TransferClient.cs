using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;

namespace LanFileTransfer.Core
{
    /// <summary>Client side of LFT1: pushes one file over a fresh TCP connection.</summary>
    public static class TransferClient
    {
        /// <summary>
        /// Sends <paramref name="filePath"/> to <paramref name="host"/>.
        /// </summary>
        /// <exception cref="IOException">The peer closed the connection early.</exception>
        /// <exception cref="SocketException">Connect or write failed.</exception>
        public static TransferCompletedEventArgs SendFile(
            string host,
            int port,
            string filePath,
            IProgress<TransferProgressEventArgs>? progress = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(host))
            {
                throw new ArgumentException("Host must not be empty.", nameof(host));
            }

            if (port <= 0 || port > 65535)
            {
                throw new ArgumentOutOfRangeException(nameof(port));
            }

            var info = new FileInfo(filePath);
            if (!info.Exists)
            {
                throw new FileNotFoundException("File not found.", filePath);
            }

            var meter = new SpeedMeter();

            using (var client = new TcpClient())
            {
                client.Connect(host, port);
                client.SendBufferSize = Protocol.BufferSize;

                using (var stream = client.GetStream())
                using (var file = new FileStream(
                    filePath, FileMode.Open, FileAccess.Read, FileShare.Read, Protocol.BufferSize))
                {
                    Protocol.WriteHeader(stream, info.Name, info.Length);

                    var buffer = new byte[Protocol.BufferSize];
                    int read;
                    while ((read = file.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        stream.Write(buffer, 0, read);

                        if (meter.Add(read))
                        {
                            progress?.Report(new TransferProgressEventArgs(
                                info.Name, meter.TotalBytes, info.Length, meter.BytesPerSecond, host));
                        }
                    }

                    stream.Flush();
                    meter.Complete();
                    progress?.Report(new TransferProgressEventArgs(
                        info.Name, meter.TotalBytes, info.Length, meter.BytesPerSecond, host));

                    var acknowledged = WaitForAck(stream);

                    return new TransferCompletedEventArgs(
                        info.Name,
                        filePath,
                        meter.TotalBytes,
                        meter.ElapsedSeconds,
                        acknowledged,
                        host);
                }
            }
        }

        private static bool WaitForAck(NetworkStream stream)
        {
            try
            {
                stream.ReadTimeout = 5000;
                var ack = new byte[Protocol.Ack.Length];
                return Protocol.ReadExact(stream, ack, 0, ack.Length) == ack.Length;
            }
            catch (Exception)
            {
                // Missing ack only means "peer did not confirm"; bytes were flushed.
                return false;
            }
        }
    }
}
