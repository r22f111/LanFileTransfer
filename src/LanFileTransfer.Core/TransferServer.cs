using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace LanFileTransfer.Core
{
    /// <summary>
    /// Accepts LFT1 connections and writes every payload into
    /// <see cref="SaveDirectory"/>. One instance per listening port.
    /// </summary>
    /// <remarks>
    /// Payloads are streamed to "&lt;name&gt;.part" and renamed only after the
    /// announced byte count is reached, so an interrupted transfer never leaves
    /// a truncated file that looks complete.
    /// </remarks>
    public sealed class TransferServer : IDisposable
    {
        private const string PartSuffix = ".part";
        private const int ReadTimeoutMs = 30000;

        private readonly int _port;
        private readonly string _saveDirectory;
        private TcpListener? _listener;
        private Thread? _acceptThread;
        private volatile bool _running;
        private bool _disposed;

        public TransferServer(int port, string saveDirectory)
        {
            if (port <= 0 || port > 65535)
            {
                throw new ArgumentOutOfRangeException(nameof(port));
            }

            if (string.IsNullOrWhiteSpace(saveDirectory))
            {
                throw new ArgumentException("Save directory must not be empty.", nameof(saveDirectory));
            }

            _port = port;
            _saveDirectory = saveDirectory;
        }

        public event EventHandler<TransferProgressEventArgs>? ProgressChanged;

        public event EventHandler<TransferCompletedEventArgs>? TransferCompleted;

        public event EventHandler<TransferFailedEventArgs>? TransferFailed;

        public int Port => _port;

        public string SaveDirectory => _saveDirectory;

        public bool IsRunning => _running;

        /// <summary>Binds the port and starts the accept loop. Throws on bind failure.</summary>
        public void Start()
        {
            if (_running)
            {
                return;
            }

            Directory.CreateDirectory(_saveDirectory);

            var listener = new TcpListener(IPAddress.Any, _port);
            listener.Start();
            _listener = listener;
            _running = true;

            _acceptThread = new Thread(AcceptLoop)
            {
                IsBackground = true,
                Name = "LFT-accept",
            };
            _acceptThread.Start();
        }

        public void Stop()
        {
            if (!_running)
            {
                return;
            }

            _running = false;

            try
            {
                _listener?.Stop();
            }
            catch (Exception)
            {
                // Listener already torn down.
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Stop();
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client;
                try
                {
                    client = _listener!.AcceptTcpClient();
                }
                catch (Exception)
                {
                    if (!_running)
                    {
                        return;
                    }

                    continue;
                }

                client.ReceiveBufferSize = Protocol.BufferSize;
                ThreadPool.QueueUserWorkItem(state => Receive((TcpClient)state!), client);
            }
        }

        private void Receive(TcpClient client)
        {
            var remote = "?";
            try
            {
                using (client)
                {
                    if (client.Client.RemoteEndPoint is IPEndPoint endpoint)
                    {
                        remote = endpoint.Address.ToString();
                    }

                    client.ReceiveTimeout = ReadTimeoutMs;

                    using (var stream = client.GetStream())
                    {
                        var status = Protocol.TryReadHeader(stream, out var header, out var error);
                        if (status != HeaderStatus.Ok || header == null)
                        {
                            RaiseFailed(error ?? "无效的数据包", remote);
                            return;
                        }

                        var safeName = FileNames.Sanitize(header.FileName);
                        var target = FileNames.MakeUnique(Path.Combine(_saveDirectory, safeName));
                        var partPath = target + PartSuffix;

                        var meter = new SpeedMeter();
                        var buffer = new byte[Protocol.BufferSize];
                        var remaining = header.FileSize;

                        using (var file = new FileStream(
                            partPath, FileMode.Create, FileAccess.Write, FileShare.None, Protocol.BufferSize))
                        {
                            while (remaining > 0)
                            {
                                var wanted = (int)Math.Min(buffer.Length, remaining);
                                var read = stream.Read(buffer, 0, wanted);
                                if (read <= 0)
                                {
                                    break;
                                }

                                file.Write(buffer, 0, read);
                                remaining -= read;

                                if (meter.Add(read))
                                {
                                    RaiseProgress(new TransferProgressEventArgs(
                                        safeName, meter.TotalBytes, header.FileSize, meter.BytesPerSecond, remote));
                                }
                            }
                        }

                        if (remaining > 0)
                        {
                            TryDelete(partPath);
                            RaiseFailed(
                                "传输中断，还差 " + FileNames.Human(remaining) + " 未收到（" + safeName + "）",
                                remote);
                            return;
                        }

                        meter.Complete();
                        File.Move(partPath, target);
                        RaiseProgress(new TransferProgressEventArgs(
                            safeName, header.FileSize, header.FileSize, meter.BytesPerSecond, remote));
                        TryAck(stream);
                        RaiseCompleted(new TransferCompletedEventArgs(
                            Path.GetFileName(target),
                            target,
                            header.FileSize,
                            meter.ElapsedSeconds,
                            acknowledged: true,
                            remote: remote));
                    }
                }
            }
            catch (Exception ex)
            {
                RaiseFailed("接收出错: " + ex.Message, remote);
            }
        }

        private static void TryAck(NetworkStream stream)
        {
            try
            {
                stream.Write(Protocol.Ack, 0, Protocol.Ack.Length);
                stream.Flush();
            }
            catch (Exception)
            {
                // The sender already has its bytes; a lost ack is not an error.
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                // Leftover .part is harmless and clearly labelled.
            }
        }

        private void RaiseProgress(TransferProgressEventArgs args)
        {
            ProgressChanged?.Invoke(this, args);
        }

        private void RaiseCompleted(TransferCompletedEventArgs args)
        {
            TransferCompleted?.Invoke(this, args);
        }

        private void RaiseFailed(string message, string remote)
        {
            TransferFailed?.Invoke(this, new TransferFailedEventArgs(message, remote));
        }
    }
}
