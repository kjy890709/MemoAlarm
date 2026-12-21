using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MemoAlarm
{
    public static class Icons
    {
        // 노란 메모지 + 빨간 알람 점
        public static Bitmap App(int s)
        {
            var b = new Bitmap(s, s);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float u = s / 32f;
                using (var p = Round(new RectangleF(1 * u, 3 * u, 28 * u, 28 * u), 5 * u))
                using (var br = new SolidBrush(Palette.Brand)) g.FillPath(br, p);
                using (var pen = new Pen(Palette.Ink, Math.Max(1.4f, 2.6f * u)))
                {
                    g.DrawLine(pen, 7 * u, 13 * u, 22 * u, 13 * u);
                    g.DrawLine(pen, 7 * u, 19 * u, 22 * u, 19 * u);
                    if (s >= 24) g.DrawLine(pen, 7 * u, 25 * u, 16 * u, 25 * u);
                }
                using (var br = new SolidBrush(Palette.Accent)) g.FillEllipse(br, 20 * u, 0, 12 * u, 12 * u);
            }
            return b;
        }

        public static Icon AppIcon(int s) { return Icon.FromHandle(App(s).GetHicon()); }

        public static Bitmap Swatch(Color c)
        {
            var b = new Bitmap(14, 14);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var br = new SolidBrush(c)) g.FillEllipse(br, 1, 1, 12, 12);
                using (var pen = new Pen(Color.FromArgb(90, 0, 0, 0))) g.DrawEllipse(pen, 1, 1, 12, 12);
            }
            return b;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    public static class Native
    {
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FLASHWINFO f);

        [StructLayout(LayoutKind.Sequential)]
        struct FLASHWINFO { public uint cbSize; public IntPtr hwnd; public uint dwFlags; public uint uCount; public uint dwTimeout; }

        public static void Flash(IntPtr h)
        {
            var f = new FLASHWINFO { hwnd = h, dwFlags = 3 | 12, uCount = 0, dwTimeout = 0 }; // FLASHW_ALL | FLASHW_TIMERNOFG
            f.cbSize = (uint)Marshal.SizeOf(f);
            FlashWindowEx(ref f);
        }

        public static void DragWindow(Form f)
        {
            ReleaseCapture();
            SendMessage(f.Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN, HTCAPTION
        }

        public static void Cue(TextBox t, string text) { SendMessage(t.Handle, 0x1501, (IntPtr)1, text); }

        public static Point Pt(IntPtr lp)
        {
            long v = lp.ToInt64();
            return new Point((short)(v & 0xFFFF), (short)((v >> 16) & 0xFFFF));
        }
    }

    // 메모 머리띠의 작은 그림 버튼
    public class IconButton : Control
    {
        public readonly string Kind;
        public bool Active;
        bool hover;

        public IconButton(string kind, string tip, ToolTip tt)
        {
            Kind = kind;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.Transparent;
            Width = 26;
            Cursor = Cursors.Hand;
            TabStop = false;
            AccessibleName = tip;
            if (tt != null) tt.SetToolTip(this, tip);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (hover) using (var br = new SolidBrush(Color.FromArgb(38, 0, 0, 0))) g.FillRectangle(br, 1, 3, Width - 2, Height - 6);
            Color c = Active ? Palette.Accent : Color.FromArgb(hover ? 235 : 140, Palette.Ink);
            float cx = Width / 2f, cy = Height / 2f;
            using (var pen = new Pen(c, 1.8f))
            using (var br = new SolidBrush(c))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                switch (Kind)
                {
                    case "plus":
                        g.DrawLine(pen, cx - 5, cy, cx + 5, cy);
                        g.DrawLine(pen, cx, cy - 5, cx, cy + 5);
                        break;
                    case "close":
                        g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4);
                        g.DrawLine(pen, cx + 4, cy - 4, cx - 4, cy + 4);
                        break;
                    case "menu":
                        for (int i = -1; i <= 1; i++) g.FillEllipse(br, cx + i * 5 - 1.6f, cy - 1.6f, 3.2f, 3.2f);
                        break;
                    case "bell":
                        using (var p = new GraphicsPath())
                        {
                            p.AddArc(cx - 5, cy - 7, 10, 10, 180, 180);
                            p.AddLine(cx + 5, cy - 2, cx + 6, cy + 3);
                            p.AddLine(cx + 6, cy + 3, cx - 6, cy + 3);
                            p.AddLine(cx - 6, cy + 3, cx - 5, cy - 2);
                            p.CloseFigure();
                            if (Active) g.FillPath(br, p); else g.DrawPath(pen, p);
                        }
                        g.FillEllipse(br, cx - 1.8f, cy + 4f, 3.6f, 3.6f);
                        break;
                    case "pin":
                        if (Active) g.FillEllipse(br, cx - 4, cy - 7, 8, 8); else g.DrawEllipse(pen, cx - 4, cy - 7, 8, 8);
                        g.DrawLine(pen, cx, cy + 1, cx, cy + 7);
                        break;
                }
            }
        }
    }

    // 메모 본문 둘레 (오른쪽 아래 모서리는 크기 조절 손잡이)
    public class GripPanel : Panel
    {
        public GripPanel()
        {
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x84)
            {
                Point p = PointToClient(Native.Pt(m.LParam));
                if (p.X >= Width - 16 && p.Y >= Height - 16) m.Result = (IntPtr)(-1); // HTTRANSPARENT → 창이 크기 조절 처리
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var br = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                for (int x = 0; x < 3; x++)
                    for (int y = 0; y < 3 - x; y++)
                        e.Graphics.FillRectangle(br, Width - 6 - x * 4, Height - 6 - y * 4, 2, 2);
        }
    }

    // 전역 단축키 Ctrl+Alt+M
    public class HotkeyWindow : NativeWindow, IDisposable
    {
        readonly Action callback;
        public readonly bool Ok;

        public HotkeyWindow(Action cb)
        {
            callback = cb;
            CreateHandle(new CreateParams());
            Ok = Native.RegisterHotKey(Handle, 1, 0x0001 | 0x0002 | 0x4000, (uint)Keys.M); // ALT | CONTROL | NOREPEAT
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) callback();
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero) { Native.UnregisterHotKey(Handle, 1); DestroyHandle(); }
        }
    }
}
