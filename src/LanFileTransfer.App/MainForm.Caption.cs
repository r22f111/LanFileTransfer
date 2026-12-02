using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LanFileTransfer
{
    /// <summary>
    /// Borderless shell: the top 38 px strip is painted by hand and acts as the
    /// window caption, so the app keeps native drag / minimise / close behaviour
    /// without a system title bar.
    /// </summary>
    public partial class MainForm
    {
        private const int CaptionBarHeight = 38;
        private const int CaptionButtonWidth = 46;

        private const int WmNcHitTest = 0x0084;
        private const int WmPaint = 0x000F;
        private const int WmMouseMove = 0x0200;
        private const int WmLButtonDown = 0x0201;
        private const int WmLButtonUp = 0x0202;

        private const int HtClient = 1;
        private const int HtCaption = 2;

        private bool _hoverMin;
        private bool _hoverClose;
        private int _pressedButton;

        private Rectangle CloseRect()
        {
            return new Rectangle(ClientSize.Width - CaptionButtonWidth, 0, CaptionButtonWidth, CaptionBarHeight);
        }

        private Rectangle MinRect()
        {
            return new Rectangle(ClientSize.Width - (CaptionButtonWidth * 2), 0, CaptionButtonWidth, CaptionBarHeight);
        }

        private void PaintCaption(Graphics g)
        {
            using (var background = new SolidBrush(Theme.CaptionBg))
            {
                g.FillRectangle(background, 0, 0, ClientSize.Width, CaptionBarHeight);
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawCaptionButton(g, MinRect(), _hoverMin, danger: false, glyph: "—");
            DrawCaptionButton(g, CloseRect(), _hoverClose, danger: true, glyph: "✕");
        }

        private static void DrawCaptionButton(Graphics g, Rectangle bounds, bool hover, bool danger, string glyph)
        {
            if (hover)
            {
                using (var background = new SolidBrush(danger ? Theme.CaptionCloseHover : Theme.CaptionHover))
                {
                    g.FillRectangle(background, bounds);
                }
            }

            using (var font = new Font("Segoe UI", 9.75f))
            using (var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
            })
            using (var brush = new SolidBrush(hover && danger ? Color.White : Color.FromArgb(176, 182, 194)))
            {
                g.DrawString(glyph, font, brush, bounds, format);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            PaintCaption(e.Graphics);
        }

        private static Point PointFromLParam(IntPtr lParam)
        {
            var value = lParam.ToInt32();
            return new Point((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF));
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WmNcHitTest:
                    base.WndProc(ref m);
                    if ((int)m.Result == HtClient)
                    {
                        var point = PointToClient(PointFromLParam(m.LParam));
                        var onCaption = point.Y >= 0
                            && point.Y < CaptionBarHeight
                            && point.X >= 0
                            && point.X < ClientSize.Width - CaptionButtonWidth * 2;

                        if (onCaption)
                        {
                            m.Result = (IntPtr)HtCaption;
                        }
                    }

                    return;

                case WmLButtonDown:
                case WmLButtonUp:
                case WmMouseMove:
                    HandleCaptionMouse(ref m);
                    return;
            }

            base.WndProc(ref m);
        }

        private void HandleCaptionMouse(ref Message m)
        {
            var point = PointFromLParam(m.LParam);
            var onMin = MinRect().Contains(point);
            var onClose = CloseRect().Contains(point);

            if (m.Msg == WmLButtonDown && (onMin || onClose))
            {
                _pressedButton = onClose ? 2 : 1;
                return;
            }

            if (m.Msg == WmLButtonUp && _pressedButton != 0)
            {
                var released = onClose ? 2 : (onMin ? 1 : 0);
                var pressed = _pressedButton;
                _pressedButton = 0;

                if (pressed == released)
                {
                    if (released == 2)
                    {
                        Close();
                    }
                    else
                    {
                        WindowState = FormWindowState.Minimized;
                    }

                    return;
                }
            }

            if (m.Msg == WmMouseMove && (onMin != _hoverMin || onClose != _hoverClose))
            {
                _hoverMin = onMin;
                _hoverClose = onClose;
                Invalidate(new Rectangle(ClientSize.Width - CaptionButtonWidth * 2, 0, CaptionButtonWidth * 2, CaptionBarHeight));
            }
        }
    }
}
