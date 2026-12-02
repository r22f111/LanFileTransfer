using System;
using System.Drawing;
using AntdUI;

namespace LanFileTransfer
{
    /// <summary>Dark theme colours shared by the hand-drawn parts of the shell.</summary>
    internal static class Theme
    {
        public static readonly Color WindowBg = Color.FromArgb(24, 25, 28);
        public static readonly Color CardBg = Color.FromArgb(32, 34, 38);
        public static readonly Color CaptionBg = Color.FromArgb(34, 34, 34);
        public static readonly Color SubText = Color.FromArgb(150, 156, 168);
        public static readonly Color BodyText = Color.FromArgb(200, 206, 216);
        public static readonly Color OkGreen = Color.FromArgb(82, 196, 26);
        public static readonly Color ErrorRed = Color.FromArgb(255, 92, 92);
        public static readonly Color CaptionHover = Color.FromArgb(58, 62, 70);
        public static readonly Color CaptionCloseHover = Color.FromArgb(196, 43, 28);
    }
}
