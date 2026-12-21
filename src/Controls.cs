using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MemoAlarm
{
    // 글꼴: Pretendard 가 있으면 사용, 없으면 맑은 고딕
    public static class UI
    {
        static string regular, bold;

        static void Pick()
        {
            if (regular != null) return;
            var names = new InstalledFontCollection().Families.Select(f => f.Name).ToList();
            if (names.Contains("Pretendard")) { regular = "Pretendard"; bold = names.Contains("Pretendard SemiBold") ? "Pretendard SemiBold" : "Pretendard"; }
            else { regular = "맑은 고딕"; bold = "맑은 고딕"; }
        }

        public static Font Font(float size, bool strong)
        {
            Pick();
            string fam = strong ? bold : regular;
            FontStyle st = strong && fam == regular ? FontStyle.Bold : FontStyle.Regular;
            return new Font(fam, size, st);
        }

        public static Font Font(float size) { return Font(size, false); }
    }

    public static class Icons
    {
        // 앱 아이콘: 보라→하늘 그라데이션 메모지 + 흰 줄 + 반짝이
        public static Bitmap App(int s)
        {
            var b = new Bitmap(s, s);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float u = s / 32f;
                var r = new RectangleF(1 * u, 1 * u, 30 * u, 30 * u);
                using (var p = Round(r, 8 * u))
                using (var br = new LinearGradientBrush(r, Color.FromArgb(0x8E, 0x7C, 0xFF), Color.FromArgb(0x6A, 0xA8, 0xFF), 45f))
                    g.FillPath(br, p);
                using (var pen = new Pen(Color.White, Math.Max(1.4f, 2.6f * u)))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, 8 * u, 13 * u, 18 * u, 13 * u);
                    g.DrawLine(pen, 8 * u, 19 * u, 22 * u, 19 * u);
                    if (s >= 24) g.DrawLine(pen, 8 * u, 25 * u, 15 * u, 25 * u);
                }
                Sparkle(g, 23.5f * u, 9 * u, 5.5f * u, Color.White);
            }
            return b;
        }

        public static Icon AppIcon(int s) { return Icon.FromHandle(App(s).GetHicon()); }

        // 네 갈래 반짝이 ✦
        public static void Sparkle(Graphics g, float cx, float cy, float r, Color c)
        {
            float k = r * 0.28f;
            using (var p = new GraphicsPath())
            {
                p.AddBezier(cx, cy - r, cx + k * 0.3f, cy - k, cx + k, cy - k * 0.3f, cx + r, cy);
                p.AddBezier(cx + r, cy, cx + k, cy + k * 0.3f, cx + k * 0.3f, cy + k, cx, cy + r);
                p.AddBezier(cx, cy + r, cx - k * 0.3f, cy + k, cx - k, cy + k * 0.3f, cx - r, cy);
                p.AddBezier(cx - r, cy, cx - k, cy - k * 0.3f, cx - k * 0.3f, cy - k, cx, cy - r);
                using (var br = new SolidBrush(c)) g.FillPath(br, p);
            }
        }

        public static Bitmap Swatch(string key)
        {
            var b = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(1, 1, 13, 13);
                using (var br = new LinearGradientBrush(r, Palette.HeadStart(key), Palette.HeadEnd(key), 45f)) g.FillEllipse(br, r);
                using (var pen = new Pen(Palette.LineStrong)) g.DrawEllipse(pen, r);
            }
            return b;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // 알약 모양 라벨
        public static void Pill(Graphics g, Rectangle r, string text, Font f, Color fill, Color fg, Color border)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Round(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), r.Height / 2f))
            {
                using (var br = new SolidBrush(fill)) g.FillPath(br, p);
                if (border.A > 0) using (var pen = new Pen(border)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, text, f, r, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public static class Native
    {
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

        public static void Cue(TextBox t, string text) { SendMessage(t.Handle, 0x1501, (IntPtr)1, text); }

        public static Point Pt(IntPtr lp)
        {
            long v = lp.ToInt64();
            return new Point((short)(v & 0xFFFF), (short)((v >> 16) & 0xFFFF));
        }
    }

    // 둥근 알약 버튼 (Primary = 보라 채움, 아니면 흰 바탕 + 연한 테두리)
    public class PillButton : Button
    {
        public bool Primary;
        bool hover, down;

        public PillButton(string text, bool primary)
        {
            Text = text;
            Primary = primary;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = UI.Font(10f, true);
            Cursor = Cursors.Hand;
            Height = 36;
            Width = TextRenderer.MeasureText(text, Font).Width + 34;
            Margin = new Padding(3);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            GradientPanel.PaintBehind(this, g, Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            Color fill, fg, border;
            if (Primary)
            {
                fill = down ? Palette.AccentDark : hover ? Color.FromArgb(0x6D, 0x5D, 0xEC) : Palette.Accent;
                fg = Color.White;
                border = Color.Empty;
            }
            else
            {
                fill = down ? Palette.AccentSoft : hover ? Palette.Page : Color.White;
                fg = Palette.Ink;
                border = hover ? Palette.LineStrong : Palette.Line;
            }
            if (!Enabled) { fill = Palette.Page; fg = Palette.Sub; border = Palette.Line; }
            using (var p = Icons.Round(r, r.Height / 2))
            {
                using (var br = new SolidBrush(fill)) g.FillPath(br, p);
                if (Focused && ShowFocusCues) using (var pen = new Pen(Palette.LineStrong, 2f)) g.DrawPath(pen, p);
                else if (!border.IsEmpty) using (var pen = new Pen(border)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    // 연보라→하늘 그라데이션 바탕 (반짝이 장식 포함)
    public class GradientPanel : Panel
    {
        public Color A = Color.FromArgb(0xD8, 0xD2, 0xFF), B = Color.FromArgb(0xE4, 0xF0, 0xFF);
        public bool Sparkles = true;

        public GradientPanel()
        {
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { Draw(e.Graphics); }

        // 자식 컨트롤이 자기 뒤 배경을 똑같이 그릴 때 사용
        public static void PaintBehind(Control child, Graphics g, Color fallback)
        {
            var gp = child.Parent as GradientPanel;
            if (gp == null) { g.Clear(child.Parent != null ? child.Parent.BackColor : fallback); return; }
            var st = g.Save();
            g.TranslateTransform(-child.Left, -child.Top);
            gp.Draw(g);
            g.Restore(st);
        }

        public void Draw(Graphics g)
        {
            var r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var br = new LinearGradientBrush(r, A, B, 20f)) g.FillRectangle(br, r);
            // 아래쪽은 흰색으로 부드럽게
            var fade = new Rectangle(0, r.Height * 2 / 3, r.Width, r.Height - r.Height * 2 / 3 + 1);
            using (var br = new LinearGradientBrush(fade, Color.FromArgb(0, 255, 255, 255), Color.FromArgb(150, 255, 255, 255), 90f)) g.FillRectangle(br, fade);
            if (Sparkles && r.Width > 120)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Icons.Sparkle(g, r.Width - 26, 18, 5, Color.FromArgb(220, 255, 255, 255));
                Icons.Sparkle(g, r.Width - 48, 40, 3, Color.FromArgb(180, 255, 255, 255));
            }
        }
    }

    // 둥근 흰 카드
    public class CardPanel : Panel
    {
        public Color Fill = Color.White, Border = Palette.Line;
        public float Radius = 14;

        public CardPanel()
        {
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            GradientPanel.PaintBehind(this, g, Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Icons.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius))
            {
                using (var br = new SolidBrush(Fill)) g.FillPath(br, p);
                using (var pen = new Pen(Border)) g.DrawPath(pen, p);
            }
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
            Size = new Size(28, 28);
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
            if (hover) using (var br = new SolidBrush(Color.FromArgb(170, 255, 255, 255))) g.FillEllipse(br, 1, 1, Width - 3, Height - 3);
            Color c = Active ? Palette.Accent : hover ? Palette.Ink : Color.FromArgb(0x6E, 0x70, 0x90);
            float cx = Width / 2f, cy = Height / 2f;
            using (var pen = new Pen(c, 1.7f))
            using (var br = new SolidBrush(c))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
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
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var br = new SolidBrush(Palette.LineStrong))
                for (int x = 0; x < 3; x++)
                    for (int y = 0; y < 3 - x; y++)
                        e.Graphics.FillEllipse(br, Width - 7 - x * 4, Height - 7 - y * 4, 2.4f, 2.4f);
        }
    }

    // 메모 뒤에 깔리는 투명 레이어: 부드러운(안티앨리어싱) 둥근 모서리, 테두리, 그림자를 그림
    // 메모 창 자체는 네모지만, 이 레이어의 둥근 카드 안쪽에 쏙 들어가서 모서리가 매끈하게 보임
    public class CardFrame : Form
    {
        public const int Shadow = 14, Inset = 5, Radius = 14;
        public const int Outer = Shadow + Inset;

        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SZ { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT pos, ref SZ size, IntPtr src, ref PT srcPos, int key, ref BLEND blend, int flags);

        public CardFrame()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "";
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                // LAYERED | TOOLWINDOW | NOACTIVATE | TRANSPARENT(클릭은 통과)
                cp.ExStyle |= 0x80000 | 0x80 | 0x08000000 | 0x20;
                return cp;
            }
        }

        public void Follow(Point notePos) { Location = new Point(notePos.X - Outer, notePos.Y - Outer); }

        public void Render(Rectangle note, Color headA, Color headB, Color body, int headH, bool active)
        {
            if (note.Width <= 0 || note.Height <= 0) return;
            using (var bmp = DrawCard(note.Size, headA, headB, body, headH, active)) Push(bmp, new Point(note.X - Outer, note.Y - Outer));
        }

        public static Bitmap DrawCard(Size note, Color headA, Color headB, Color body, int headH, bool active)
        {
            int w = note.Width + Outer * 2, h = note.Height + Outer * 2;
            var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    var card = new RectangleF(Shadow, Shadow, note.Width + Inset * 2, note.Height + Inset * 2);
                    // 부드러운 보랏빛 그림자 (여러 겹을 옅게 겹침)
                    for (int i = Shadow; i >= 1; i--)
                    {
                        float t = 1f - (float)i / Shadow;
                        int a = (int)(active ? 16 * t * t : 11 * t * t);
                        if (a <= 0) continue;
                        var r = new RectangleF(card.X - i, card.Y - i + 4, card.Width + i * 2, card.Height + i * 2);
                        using (var p = Icons.Round(r, Radius + i))
                        using (var br = new SolidBrush(Color.FromArgb(a, 70, 60, 160))) g.FillPath(br, p);
                    }
                    using (var p = Icons.Round(card, Radius))
                    {
                        using (var br = new SolidBrush(body)) g.FillPath(br, p);
                        var st = g.Save();
                        g.SetClip(p);
                        var head = new RectangleF(card.X, card.Y, card.Width, Inset + headH);
                        using (var br = new LinearGradientBrush(new RectangleF(card.X, card.Y, card.Width, head.Height + 1), headA, headB, 0f)) g.FillRectangle(br, head);
                        var fade = new RectangleF(card.X, card.Y + Inset + headH - 12, card.Width, 13);
                        using (var br = new LinearGradientBrush(fade, Color.FromArgb(0, body), body, 90f)) g.FillRectangle(br, fade);
                        g.Restore(st);
                        using (var pen = new Pen(active ? Palette.LineStrong : Color.FromArgb(0xD5, 0xD8, 0xEE), active ? 1.5f : 1f))
                        using (var bp = Icons.Round(new RectangleF(card.X + 0.5f, card.Y + 0.5f, card.Width - 1, card.Height - 1), Radius - 0.5f))
                            g.DrawPath(pen, bp);
                    }
                }
            }
            return bmp;
        }

        void Push(Bitmap bmp, Point at)
        {
            IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen), hbmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hbmp = bmp.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(mem, hbmp);
                var size = new SZ { W = bmp.Width, H = bmp.Height };
                var pos = new PT { X = at.X, Y = at.Y };
                var src = new PT();
                var blend = new BLEND { Op = 0, Flags = 0, Alpha = 255, Format = 1 }; // AC_SRC_OVER, AC_SRC_ALPHA
                UpdateLayeredWindow(Handle, screen, ref pos, ref size, mem, ref src, 0, ref blend, 2); // ULW_ALPHA
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screen);
                if (hbmp != IntPtr.Zero) { SelectObject(mem, old); DeleteObject(hbmp); }
                DeleteDC(mem);
            }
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
