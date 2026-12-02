using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using AntdUI;

// AntdUI ships its own Button / Label, which collide with the WinForms names.
using Button = AntdUI.Button;
using Label = AntdUI.Label;
using Panel = AntdUI.Panel;

namespace LanFileTransfer
{
    public partial class MainForm
    {
        /// <summary>
        /// Builds the whole layout in code: no designer file, so the diff of a
        /// layout change is readable in review.
        /// </summary>
        private void BuildUi()
        {
            Text = "局域网快传";
            ClientSize = new Size(880, 700);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer,
                true);
            Font = new Font("Microsoft YaHei UI", 9.5f);
            BackColor = Theme.WindowBg;
            AllowDrop = true;

            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;

            var icon = LoadAppIcon();
            if (icon != null)
            {
                Icon = icon;
                ShowIcon = true;

                var avatar = new Avatar
                {
                    Location = new Point(24, 56),
                    Size = new Size(54, 54),
                    Radius = 14,
                    EnableHover = false,
                    Image = icon.ToBitmap(),
                };
                Controls.Add(avatar);
            }

            Controls.Add(new Label
            {
                Text = "局域网快传",
                Location = new Point(92, 60),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold),
            });

            Controls.Add(new Label
            {
                Text = $"USB 2.5G 直连 · 端口 {DefaultPort} · 支持拖放",
                Location = new Point(92, 94),
                AutoSize = true,
                ForeColor = Theme.SubText,
            });

            lblListen = new Label
            {
                Text = "● 正在接收",
                Location = new Point(716, 72),
                AutoSize = true,
                ForeColor = Theme.OkGreen,
            };
            Controls.Add(lblListen);

            Controls.Add(new Divider
            {
                Location = new Point(24, 128),
                Width = 830,
                Height = 2,
            });

            Controls.Add(new Label
            {
                Text = "本机地址",
                Location = new Point(24, 146),
                AutoSize = true,
                ForeColor = Theme.SubText,
            });

            txtLocalIp = new Input
            {
                Location = new Point(24, 168),
                Size = new Size(260, 42),
                ReadOnly = true,
                Radius = 10,
            };
            Controls.Add(txtLocalIp);

            var btnCopy = new Button
            {
                Text = "复制",
                Location = new Point(296, 168),
                Size = new Size(84, 42),
                Radius = 10,
            };
            btnCopy.Click += (sender, e) =>
            {
                if (string.IsNullOrEmpty(txtLocalIp.Text))
                {
                    return;
                }

                try
                {
                    Clipboard.SetText(txtLocalIp.Text);
                }
                catch (Exception)
                {
                    // Another process may hold the clipboard; the copy is best effort.
                }

                lblSpeed.Text = "已复制 " + txtLocalIp.Text;
            };
            Controls.Add(btnCopy);

            var btnOpenDir = new Button
            {
                Text = "打开接收目录",
                Location = new Point(650, 168),
                Size = new Size(206, 42),
                Radius = 10,
            };
            btnOpenDir.Click += (sender, e) =>
            {
                try
                {
                    Process.Start("explorer.exe", _recvDir);
                }
                catch (Exception)
                {
                    // Explorer can be missing on locked-down machines.
                }
            };
            Controls.Add(btnOpenDir);

            var sendCard = new Panel
            {
                Location = new Point(24, 228),
                Size = new Size(832, 128),
                Back = Theme.CardBg,
                Radius = 12,
                Shadow = 0,
            };

            txtTarget = new Input
            {
                Location = new Point(16, 36),
                Size = new Size(300, 46),
                PlaceholderText = "目标 IP，例如 10.0.25.2",
                Radius = 10,
            };
            sendCard.Controls.Add(txtTarget);

            btnSend = new Button
            {
                Text = "选择文件并发送",
                Location = new Point(332, 36),
                Size = new Size(180, 46),
                Type = TTypeMini.Primary,
                Radius = 10,
            };
            btnSend.Click += OnSendClick;
            sendCard.Controls.Add(btnSend);

            sendCard.Controls.Add(new Label
            {
                Text = "也可以把文件直接拖进窗口 —— 接收方无需任何操作",
                Location = new Point(18, 94),
                AutoSize = true,
                ForeColor = Theme.SubText,
            });

            Controls.Add(sendCard);

            bar = new Progress
            {
                Location = new Point(24, 372),
                Size = new Size(832, 20),
                Value = 0f,
                Radius = 10,
                ShowTextDot = 0,
            };
            Controls.Add(bar);

            lblSpeed = new Label
            {
                Text = "就绪",
                Location = new Point(24, 400),
                AutoSize = true,
                ForeColor = Theme.SubText,
            };
            Controls.Add(lblSpeed);

            var logCard = new Panel
            {
                Location = new Point(24, 434),
                Size = new Size(832, 232),
                Back = Theme.CardBg,
                Radius = 12,
                Shadow = 0,
            };

            txtLog = new TextBox
            {
                Location = new Point(14, 14),
                Size = new Size(804, 176),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.CardBg,
                ForeColor = Theme.BodyText,
                Font = new Font("Consolas", 9f),
                WordWrap = false,
            };
            logCard.Controls.Add(txtLog);

            var btnClear = new Button
            {
                Text = "清空日志",
                Location = new Point(720, 196),
                Size = new Size(96, 30),
                Radius = 8,
                Ghost = true,
            };
            btnClear.Click += (sender, e) => txtLog.Clear();
            logCard.Controls.Add(btnClear);

            Controls.Add(logCard);
        }
    }
}
