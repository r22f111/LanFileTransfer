using System;
using System.Diagnostics;

namespace LanFileTransfer.Core
{
    /// <summary>
    /// Smoothed throughput counter. The UI is refreshed at most once per
    /// <see cref="ReportIntervalSeconds"/> so a 10 Gb/s link cannot flood the
    /// message loop with progress events.
    /// </summary>
    public sealed class SpeedMeter
    {
        private readonly Stopwatch _watch = Stopwatch.StartNew();
        private long _lastReportedBytes;
        private double _lastReportedSeconds;

        /// <summary>Bytes counted so far.</summary>
        public long TotalBytes { get; private set; }

        /// <summary>Exponentially smoothed instantaneous speed, bytes per second.</summary>
        public double BytesPerSecond { get; private set; }

        public double ElapsedSeconds => _watch.Elapsed.TotalSeconds;

        public double AverageBytesPerSecond => ByteFormat.MegabytesPerSecond(TotalBytes, ElapsedSeconds) * 1024 * 1024;

        /// <summary>Minimum gap between two progress reports.</summary>
        public double ReportIntervalSeconds { get; set; } = 0.12;

        /// <summary>Adds transferred bytes and returns true when the UI should be updated.</summary>
        public bool Add(long bytes)
        {
            TotalBytes += bytes;

            var now = _watch.Elapsed.TotalSeconds;
            var span = now - _lastReportedSeconds;
            if (span < ReportIntervalSeconds)
            {
                return false;
            }

            var deltaBytes = TotalBytes - _lastReportedBytes;
            var instantaneous = deltaBytes / Math.Max(0.0001, span);
            BytesPerSecond = BytesPerSecond <= 0 ? instantaneous : (BytesPerSecond * 0.6) + (instantaneous * 0.4);

            _lastReportedBytes = TotalBytes;
            _lastReportedSeconds = now;
            return true;
        }

        /// <summary>Forces the next report to include the latest numbers.</summary>
        public void Complete()
        {
            var now = _watch.Elapsed.TotalSeconds;
            var span = now - _lastReportedSeconds;
            if (span > 0.0001)
            {
                var instantaneous = (TotalBytes - _lastReportedBytes) / span;
                BytesPerSecond = BytesPerSecond <= 0 ? instantaneous : (BytesPerSecond * 0.4) + (instantaneous * 0.6);
            }

            _lastReportedBytes = TotalBytes;
            _lastReportedSeconds = now;
        }
    }
}
