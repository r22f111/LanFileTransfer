using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LanFileTransfer.Core;
using Xunit;

namespace LanFileTransfer.Core.Tests
{
    public class TransferTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

        [Fact]
        public async Task ClientAndServer_MoveFileOverLoopback()
        {
            var receiveDir = CreateTempDirectory();
            var sourceDir = CreateTempDirectory();
            var port = GetFreePort();

            try
            {
                var payload = new byte[(3 * 1024 * 1024) + 7];
                new Random(20261202).NextBytes(payload);
                var source = Path.Combine(sourceDir, "photo.dump");
                File.WriteAllBytes(source, payload);

                using var server = new TransferServer(port, receiveDir);
                var completed = new TaskCompletionSource<TransferCompletedEventArgs>();
                var failed = new TaskCompletionSource<TransferFailedEventArgs>();
                server.TransferCompleted += (sender, e) => completed.TrySetResult(e);
                server.TransferFailed += (sender, e) => failed.TrySetResult(e);
                server.Start();

                var sent = TransferClient.SendFile("127.0.0.1", port, source);

                Assert.True(sent.Acknowledged, "receiver must answer OK");
                Assert.Equal(payload.Length, sent.Bytes);

                var received = await completed.Task.WaitAsync(Timeout);

                Assert.Equal("photo.dump", received.FileName);
                Assert.Equal(payload.Length, received.Bytes);
                Assert.Equal(Path.Combine(receiveDir, "photo.dump"), received.Path);
                Assert.Equal(payload, File.ReadAllBytes(received.Path));
                Assert.False(failed.Task.IsCompleted);
            }
            finally
            {
                Cleanup(receiveDir, sourceDir);
            }
        }

        [Fact]
        public void Receiver_KeepsBothCopiesWhenNamesCollide()
        {
            var receiveDir = CreateTempDirectory();
            var sourceDir = CreateTempDirectory();
            var port = GetFreePort();

            try
            {
                var first = Path.Combine(sourceDir, "same.txt");
                File.WriteAllText(first, "first");

                using var server = new TransferServer(port, receiveDir);
                var count = 0;
                using var allDone = new ManualResetEventSlim(false);
                server.TransferCompleted += (sender, e) =>
                {
                    if (Interlocked.Increment(ref count) == 2)
                    {
                        allDone.Set();
                    }
                };
                server.Start();

                TransferClient.SendFile("127.0.0.1", port, first);

                var second = Path.Combine(sourceDir, "second-copy.txt");
                File.WriteAllText(second, "second");
                // Same remote name on purpose: the receiver must not overwrite.
                File.WriteAllText(Path.Combine(sourceDir, "same.txt"), "second");

                TransferClient.SendFile("127.0.0.1", port, first);

                Assert.True(allDone.Wait(Timeout));
                var files = Directory.GetFiles(receiveDir).OrderBy(f => f).ToArray();
                Assert.Equal(2, files.Length);
                Assert.Contains(files, f => f.EndsWith("same.txt", StringComparison.Ordinal));
                Assert.Contains(files, f => f.EndsWith("same (1).txt", StringComparison.Ordinal));
            }
            finally
            {
                Cleanup(receiveDir, sourceDir);
            }
        }

        [Fact]
        public async Task Receiver_RejectsForeignProtocol()
        {
            var receiveDir = CreateTempDirectory();
            var port = GetFreePort();

            try
            {
                using var server = new TransferServer(port, receiveDir);
                var failed = new TaskCompletionSource<TransferFailedEventArgs>();
                server.TransferFailed += (sender, e) => failed.TrySetResult(e);
                server.Start();

                using (var client = new TcpClient())
                {
                    client.Connect(IPAddress.Loopback, port);
                    using var stream = client.GetStream();
                    var garbage = Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: x\r\n\r\n");
                    stream.Write(garbage, 0, garbage.Length);
                    stream.Flush();
                }

                await failed.Task.WaitAsync(Timeout);
                Assert.Empty(Directory.GetFiles(receiveDir));
            }
            finally
            {
                Cleanup(receiveDir);
            }
        }

        [Fact]
        public async Task Receiver_DropsTruncatedPayloadInsteadOfSavingIt()
        {
            var receiveDir = CreateTempDirectory();
            var port = GetFreePort();

            try
            {
                using var server = new TransferServer(port, receiveDir);
                var failed = new TaskCompletionSource<TransferFailedEventArgs>();
                server.TransferFailed += (sender, e) => failed.TrySetResult(e);
                server.Start();

                using (var client = new TcpClient())
                {
                    client.Connect(IPAddress.Loopback, port);
                    using var stream = client.GetStream();
                    Protocol.WriteHeader(stream, "half.bin", 1000);
                    stream.Write(new byte[100], 0, 100);
                    stream.Flush();
                }

                var failure = await failed.Task.WaitAsync(Timeout);
                Assert.StartsWith("传输中断", failure.Message);

                // Neither the finished file nor the .part scratch file may survive.
                Assert.Empty(Directory.GetFiles(receiveDir));
            }
            finally
            {
                Cleanup(receiveDir);
            }
        }

        [Fact]
        public async Task Receiver_StripsPathTraversalFromRemoteName()
        {
            var receiveDir = CreateTempDirectory();
            var port = GetFreePort();

            try
            {
                using var server = new TransferServer(port, receiveDir);
                var completed = new TaskCompletionSource<TransferCompletedEventArgs>();
                server.TransferCompleted += (sender, e) => completed.TrySetResult(e);
                server.Start();

                using (var client = new TcpClient())
                {
                    client.Connect(IPAddress.Loopback, port);
                    using var stream = client.GetStream();
                    Protocol.WriteHeader(stream, "..\\..\\..\\escaped.txt", 3);
                    stream.Write(new byte[] { 1, 2, 3 }, 0, 3);
                    stream.Flush();
                }

                var received = await completed.Task.WaitAsync(Timeout);
                Assert.Equal(Path.Combine(receiveDir, "escaped.txt"), received.Path);
                Assert.Single(Directory.GetFiles(receiveDir));
            }
            finally
            {
                Cleanup(receiveDir);
            }
        }

        [Fact]
        public void Client_ThrowsForMissingFile()
        {
            Assert.Throws<FileNotFoundException>(() =>
                TransferClient.SendFile("127.0.0.1", GetFreePort(), Path.Combine(Path.GetTempPath(), "nope-" + Guid.NewGuid() + ".bin")));
        }

        private static string CreateTempDirectory()
        {
            var path = Path.Combine(Path.GetTempPath(), "lft-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static void Cleanup(params string[] directories)
        {
            foreach (var directory in directories)
            {
                try
                {
                    if (Directory.Exists(directory))
                    {
                        Directory.Delete(directory, recursive: true);
                    }
                }
                catch (IOException)
                {
                    // A background receive thread may still hold a handle; the
                    // temp folder is reclaimed by the OS anyway.
                }
            }
        }

        private static int GetFreePort()
        {
            using var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }
    }
}
