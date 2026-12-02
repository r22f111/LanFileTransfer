using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using AntdUI;
using LanFileTransfer.Core;

// AntdUI ships its own Button / Label, which collide with the WinForms names.
using Button = AntdUI.Button;
using Label = AntdUI.Label;

namespace LanFileTransfer
{
    /// <summary>
    /// Shell window: shows the local address, accepts drag&amp;drop, and hosts
    /// the embedded <see cref="TransferServer"/>.
    /// </summary>
    public partial class MainForm : Form
    {
        private const int DefaultPort = Protocol.DefaultPort;

        private readonly string _recvDir;
        private readonly TransferServer _server;
        private bool _sending;

        private Input txtLocalIp;
        private Input txtTarget;
        private TextBox txtLog;
        private Button btnSend;
        private Progress bar;
        private Label lblSpeed;
        private Label lblListen;

        public MainForm()
        {
            _recvDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "LanRecv");

            _server = new TransferServer(DefaultPort, _recvDir);

            BuildUi();
            LoadLocalIps();
            StartServer();
        }

        private void StartServer()
        {
            _server.ProgressChanged += (sender, e) => Ui(() =>
            {
                bar.Value = (float)e.Ratio;
                lblSpeed.Text = $"接收中 {e.Ratio * 100:N0}%  {e.MegabytesPerSecond:N1} MB/s";
            });

            _server.TransferCompleted += (sender, e) =>
            {
                Log($"[{e.Remote}] 收到 {e.FileName}  {FileNames.Human(e.Bytes)}  {e.MegabytesPerSecond:N1} MB/s");
                Ui(() =>
                {
                    bar.Value = 1f;
                    lblSpeed.Text = $"接收完成 · {e.MegabytesPerSecond:N1} MB/s";
                });
            };

            _server.TransferFailed += (sender, e) => Log(
                string.IsNullOrEmpty(e.Remote) ? e.Message : $"[{e.Remote}] {e.Message}");

            try
            {
                _server.Start();
                lblListen.Text = "● 正在接收 · " + DefaultPort;
                Log($"已开始监听 0.0.0.0:{DefaultPort}，保存到 {_recvDir}");
            }
            catch (Exception ex)
            {
                lblListen.Text = "● 监听失败";
                lblListen.ForeColor = Theme.ErrorRed;
                Log("监听失败: " + ex.Message);
            }
        }

        private void LoadLocalIps()
        {
            var candidates = new List<string>();

            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (unicast.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            candidates.Add(unicast.Address.ToString());
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Interfaces can disappear mid-enumeration; the list stays partial.
            }

            candidates.Sort((a, b) => Rank(a).CompareTo(Rank(b)));

            string preferred = null;
            foreach (var ip in candidates)
            {
                if (ip.StartsWith("10.0.25.", StringComparison.Ordinal))
                {
                    preferred = ip;
                    break;
                }
            }

            if (preferred == null && candidates.Count > 0)
            {
                preferred = candidates[0];
            }

            txtLocalIp.Text = preferred ?? "--";

            if (preferred != null && preferred.StartsWith("10.0.25.", StringComparison.Ordinal))
            {
                txtTarget.Text = preferred.EndsWith(".1", StringComparison.Ordinal) ? "10.0.25.2" : "10.0.25.1";
            }
            else if (candidates.Count > 1)
            {
                txtTarget.Text = candidates[0];
            }
        }

        /// <summary>Direct USB / LAN links get sorted to the front of the list.</summary>
        private static int Rank(string ip)
        {
            if (ip.StartsWith("10.0.25.", StringComparison.Ordinal))
            {
                return 0;
            }

            if (ip.StartsWith("192.168.", StringComparison.Ordinal))
            {
                return 1;
            }

            if (ip.StartsWith("10.", StringComparison.Ordinal))
            {
                return 2;
            }

            return 3;
        }

        private void OnSendClick(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Multiselect = true;
                dialog.Title = "选择要发送的文件";
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    SendFiles(dialog.FileNames);
                }
            }
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                SendFiles(files);
            }
        }

        private async void SendFiles(string[] files)
        {
            if (_sending)
            {
                return;
            }

            var host = (txtTarget.Text ?? string.Empty).Trim();
            if (!IPAddress.TryParse(host, out _))
            {
                MessageBox.Show(this, "目标 IP 无效：" + host, "提示", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                return;
            }

            _sending = true;
            btnSend.Enabled = false;
            bar.Value = 0f;
            lblSpeed.Text = "准备发送...";

            var reporter = new System.Progress<TransferProgressEventArgs>(p =>
            {
                bar.Value = (float)p.Ratio;
                lblSpeed.Text = $"发送中 {p.Ratio * 100:N0}%  {p.MegabytesPerSecond:N1} MB/s";
            });

            var sent = 0;
            try
            {
                foreach (var file in files)
                {
                    var current = file;
                    try
                    {
                        var result = await Task.Run(() => TransferClient.SendFile(
                            host, DefaultPort, current, reporter));

                        Log($"已发送 {result.FileName} -> {host}:{DefaultPort}  " +
                            $"{FileNames.Human(result.Bytes)}  {result.MegabytesPerSecond:N1} MB/s" +
                            (result.Acknowledged ? string.Empty : "（对方未确认）"));
                        sent++;
                    }
                    catch (Exception ex)
                    {
                        Log($"发送失败 {Path.GetFileName(current)} -> {host}: {ex.Message}");
                    }
                }
            }
            finally
            {
                _sending = false;
                btnSend.Enabled = true;
                bar.Value = 1f;
                lblSpeed.Text = sent == files.Length ? "全部完成" : $"完成 {sent}/{files.Length}";
            }
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                foreach (var name in assembly.GetManifestResourceNames())
                {
                    if (!name.EndsWith("lan.ico", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    using (var stream = assembly.GetManifestResourceStream(name))
                    {
                        return stream == null ? null : new Icon(stream);
                    }
                }
            }
            catch (Exception)
            {
                // A missing icon must never stop the window from opening.
            }

            return null;
        }

        private void Log(string message)
        {
            Ui(() => txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + message + Environment.NewLine));
        }

        private void Ui(Action action)
        {
            try
            {
                if (!IsHandleCreated || IsDisposed)
                {
                    return;
                }

                if (InvokeRequired)
                {
                    BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch (Exception)
            {
                // Window is closing; the pending UI update is irrelevant now.
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _server.Dispose();
            base.OnFormClosing(e);
        }
    }
}
