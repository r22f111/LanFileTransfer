using System.IO;
using LanFileTransfer.Core;
using Xunit;

namespace LanFileTransfer.Core.Tests
{
    public class FileNamesTests
    {
        [Theory]
        [InlineData("..\\..\\evil.txt", "evil.txt")]
        [InlineData("../../etc/passwd", "passwd")]
        [InlineData("C:\\Windows\\System32\\drivers\\etc\\hosts", "hosts")]
        [InlineData("/tmp/dump.bin", "dump.bin")]
        [InlineData("folder/photo.jpg", "photo.jpg")]
        public void Sanitize_DropsEveryPathComponent(string raw, string expected)
        {
            Assert.Equal(expected, FileNames.Sanitize(raw));
        }

        [Theory]
        [InlineData("a<b>c:d\"e|f?g*h.txt", "abcdefgh.txt")]
        [InlineData("report\u0000\u0001.txt", "report.txt")]
        public void Sanitize_RemovesCharactersWindowsRejects(string raw, string expected)
        {
            Assert.Equal(expected, FileNames.Sanitize(raw));
        }

        [Theory]
        [InlineData("CON")]
        [InlineData("nul.txt")]
        [InlineData("COM3.log")]
        public void Sanitize_PrefixesWindowsDeviceNames(string raw)
        {
            Assert.StartsWith("_", FileNames.Sanitize(raw));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("..")]
        [InlineData("...")]
        [InlineData(null)]
        public void Sanitize_FallsBackForUnusableNames(string? raw)
        {
            var result = FileNames.Sanitize(raw);

            Assert.StartsWith("recv_", result);
        }

        [Fact]
        public void Sanitize_KeepsUnicodeNames()
        {
            Assert.Equal("合同 2026.pdf", FileNames.Sanitize("合同 2026.pdf"));
        }

        [Fact]
        public void Sanitize_TruncatesVeryLongNamesButKeepsExtension()
        {
            var result = FileNames.Sanitize(new string('x', 500) + ".txt");

            Assert.True(result.Length <= 180);
            Assert.EndsWith(".txt", result);
        }

        [Fact]
        public void MakeUnique_ReturnsOriginalWhenFree()
        {
            var directory = CreateTempDirectory();
            try
            {
                var path = Path.Combine(directory, "free.bin");
                Assert.Equal(path, FileNames.MakeUnique(path));
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [Fact]
        public void MakeUnique_NumbersCollisions()
        {
            var directory = CreateTempDirectory();
            try
            {
                var path = Path.Combine(directory, "dup.bin");
                File.WriteAllText(path, "first");

                var second = FileNames.MakeUnique(path);
                File.WriteAllText(second, "second");
                var third = FileNames.MakeUnique(path);

                Assert.Equal(Path.Combine(directory, "dup (1).bin"), second);
                Assert.Equal(Path.Combine(directory, "dup (2).bin"), third);
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [Theory]
        [InlineData(0, "0 B")]
        [InlineData(512, "512 B")]
        [InlineData(2048, "2.0 KB")]
        [InlineData(5 * 1024 * 1024, "5.0 MB")]
        public void Human_FormatsSizes(long bytes, string expected)
        {
            Assert.Equal(expected, FileNames.Human(bytes));
        }

        private static string CreateTempDirectory()
        {
            var path = Path.Combine(Path.GetTempPath(), "lft-tests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }
    }
}
