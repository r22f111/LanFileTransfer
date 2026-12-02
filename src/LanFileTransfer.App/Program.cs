using System;
using System.Windows.Forms;
using AntdUI;

namespace LanFileTransfer
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // AntdUI global switches: dark palette + ClearType style text.
            Config.IsDark = true;
            Config.TextRenderingHighQuality = true;

            Application.Run(new MainForm());
        }
    }
}
