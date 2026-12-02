using System;
using System.IO;
using System.Text;
using LanFileTransfer.Core;
using Xunit;

namespace LanFileTransfer.Core.Tests
{
    public class ProtocolTests
    {
        [Fact]
        public void Header_RoundTrips()
        {
            using var stream = new MemoryStream();
            Protocol.WriteHeader(stream, "报告-2026.pdf", 1234567);

            stream.Position = 0;
            var status = Protocol.TryReadHeader(stream, out var header, out var error);

            Assert.Equal(HeaderStatus.Ok, status);
            Assert.Null(error);
            Assert.NotNull(header);
            Assert.Equal("报告-2026.pdf", header!.FileName);
            Assert.Equal(1234567, header.FileSize);
        }

        [Fact]
        public void Header_IsByteCompatibleWithBinaryWriter()
        {
            // The original 1.0 build used BinaryWriter, so the rebuilt sender must
            // produce exactly the same bytes or old peers stop understanding it.
            using var legacy = new MemoryStream();
            var name = Encoding.UTF8.GetBytes("a.bin");
            var writer = new BinaryWriter(legacy, Encoding.UTF8, leaveOpen: true);
            writer.Write(new byte[] { 76, 70, 84, 49 });
            writer.Write(name.Length);
            writer.Write(name);
            writer.Write(42L);
            writer.Flush();

            using var rebuilt = new MemoryStream();
            Protocol.WriteHeader(rebuilt, "a.bin", 42);

            Assert.Equal(legacy.ToArray(), rebuilt.ToArray());
        }

        [Fact]
        public void Header_RejectsForeignMagic()
        {
            using var stream = new MemoryStream(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n"));
            var status = Protocol.TryReadHeader(stream, out var header, out var error);

            Assert.Equal(HeaderStatus.BadMagic, status);
            Assert.Null(header);
            Assert.NotNull(error);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(Protocol.MaxFileNameBytes + 1)]
        public void Header_RejectsImpossibleNameLength(int declaredLength)
        {
            using var stream = new MemoryStream();
            var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(new byte[] { 76, 70, 84, 49 });
            writer.Write(declaredLength);
            writer.Flush();
            stream.Position = 0;

            var status = Protocol.TryReadHeader(stream, out _, out _);
            Assert.Equal(HeaderStatus.BadFileNameLength, status);
        }

        [Fact]
        public void Header_RejectsNegativeSize()
        {
            using var stream = new MemoryStream();
            var name = Encoding.UTF8.GetBytes("x");
            var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(new byte[] { 76, 70, 84, 49 });
            writer.Write(name.Length);
            writer.Write(name);
            writer.Write(-5L);
            writer.Flush();
            stream.Position = 0;

            var status = Protocol.TryReadHeader(stream, out _, out _);
            Assert.Equal(HeaderStatus.BadFileSize, status);
        }

        [Fact]
        public void Header_ReportsTruncationInsteadOfThrowing()
        {
            using var stream = new MemoryStream(new byte[] { 76, 70 });
            var status = Protocol.TryReadHeader(stream, out _, out var error);

            Assert.Equal(HeaderStatus.Truncated, status);
            Assert.NotNull(error);
        }

        [Fact]
        public void ReadExact_LoopsUntilBufferIsFull()
        {
            // A network stream is allowed to return one byte at a time.
            var source = new TrickleStream(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
            var buffer = new byte[8];

            var read = Protocol.ReadExact(source, buffer, 0, buffer.Length);

            Assert.Equal(8, read);
            Assert.Equal(source.Data, buffer);
        }

        [Fact]
        public void WriteHeader_RejectsOversizedName()
        {
            using var stream = new MemoryStream();
            var huge = new string('a', Protocol.MaxFileNameBytes + 1);

            Assert.Throws<ArgumentException>(() => Protocol.WriteHeader(stream, huge, 1));
        }

        private sealed class TrickleStream : Stream
        {
            private int _position;

            public TrickleStream(byte[] data)
            {
                Data = data;
            }

            public byte[] Data { get; }

            public override bool CanRead => true;

            public override bool CanSeek => false;

            public override bool CanWrite => false;

            public override long Length => Data.Length;

            public override long Position
            {
                get => _position;
                set => throw new NotSupportedException();
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_position >= Data.Length)
                {
                    return 0;
                }

                buffer[offset] = Data[_position++];
                return 1;
            }

            public override void Flush()
            {
            }

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

            public override void SetLength(long value) => throw new NotSupportedException();

            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }
}
