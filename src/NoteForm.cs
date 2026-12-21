using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace MemoAlarm
{
    // 바탕화면에 붙는 메모 한 장: 그라데이션 머리띠 + 흰 카드 본문
    public class NoteForm : Form
    {
        const int HeadH = 40, Edge = 5;
        public readonly Memo M;
        public bool Force;
        readonly MainContext app;
        readonly GripPanel wrap;
        readonly TextBox body;
        readonly IconButton[] buttons;
        readonly IconButton bBell, bPin;
        readonly Font pillFont = UI.Font(9f, true);
        readonly CardFrame frame = new CardFrame();
        bool closed;
        bool ready, active;

        public NoteForm(Memo m, MainContext app, ToolTip tt)
        {
            M = m;
            this.app = app;
            Text = "메모";
            Icon = app.BigIcon;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(190, 120);
            Padding = new Padding(Edge, HeadH, Edge, Edge);
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);

            var r = new Rectangle(m.X, m.Y, Math.Max(190, m.W), Math.Max(120, m.H));
            if (!Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(new Rectangle(r.X, r.Y, r.Width, 30))))
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                r.X = wa.Left + (wa.Width - r.Width) / 2;
                r.Y = wa.Top + (wa.Height - r.Height) / 2;
            }
            Bounds = r;
            Owner = frame; // 그림자 레이어가 항상 메모 바로 뒤에 붙어 다니게

            var bNew = new IconButton("plus", "새 메모 (Ctrl+N)", tt);
            bBell = new IconButton("bell", "알람 설정", tt);
            bPin = new IconButton("pin", "항상 위에 고정", tt);
            var bMenu = new IconButton("menu", "메뉴 (색상·완료·삭제)", tt);
            var bClose = new IconButton("close", "숨기기 (Ctrl+W)", tt);
            buttons = new[] { bNew, bBell, bPin, bMenu, bClose };
            foreach (var b in buttons) Controls.Add(b);

            // RichTextBox는 Pretendard 등 일부 글꼴에서 한글 조합이 풀려 보여서 표준 입력칸 사용
            body = new TextBox
            {
                Multiline = true, AcceptsReturn = true, AcceptsTab = true, WordWrap = true,
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
                ScrollBars = ScrollBars.Vertical, Font = UI.Font(11f), ForeColor = Palette.Ink
            };
            body.Text = (m.Text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
            wrap = new GripPanel { Dock = DockStyle.Fill, Padding = new Padding(10, 8, 4, 14) };
            wrap.Controls.Add(body);
            Controls.Add(wrap);
            Arrange();

            bNew.Click += delegate { app.NewMemo(this); };
            bBell.Click += delegate { app.EditAlarm(M, this); };
            bPin.Click += delegate { M.TopMost = !M.TopMost; Changed(false); };
            bClose.Click += delegate { app.HideMemo(M); };
            bMenu.Click += delegate { ShowMenu(bMenu, new Point(0, bMenu.Height)); };

            body.TextChanged += delegate
            {
                if (!ready) return;
                M.Text = body.Text.Replace("\r\n", "\n");
                Changed(true);
            };
            // http/https 주소를 클릭하면 브라우저로 열기 (글자를 고르는 중이면 무시)
            body.MouseUp += (s, e) =>
            {
                if (e.Button != MouseButtons.Left || body.SelectionLength > 0) return;
                string u = LinkAt(body.Text, body.GetCharIndexFromPosition(e.Location));
                if (u != null) try { Process.Start(u); } catch { }
            };
            body.KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.A) { e.SuppressKeyPress = true; body.SelectAll(); }
            };
            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.N) { e.SuppressKeyPress = true; app.NewMemo(this); }
                else if (e.Control && e.KeyCode == Keys.W) { e.SuppressKeyPress = true; app.HideMemo(M); }
            };
            LocationChanged += delegate { frame.Follow(Location); if (ready) { M.X = Left; M.Y = Top; app.Store.SaveSoon(); } };
            SizeChanged += delegate { DrawFrame(); if (ready) { M.W = Width; M.H = Height; app.Store.SaveSoon(); } };
            Activated += delegate { active = true; DrawFrame(); Invalidate(); };
            Deactivate += delegate { active = false; DrawFrame(); Invalidate(); };
            VisibleChanged += delegate
            {
                if (frame.IsDisposed || closed) return;
                if (Visible) { DrawFrame(); if (!frame.Visible) frame.Show(); }
                else frame.Hide();
            };
            FormClosed += delegate
            {
                if (closed) return;
                closed = true;
                if (!frame.IsDisposed) frame.Close(); // 그림자 레이어도 함께 닫기 (한 번만)
            };
            Shown += delegate { ready = true; };
            FormClosing += (s, e) =>
            {
                if (!Force && !app.Exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; app.HideMemo(M); }
            };
            Apply();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW: Alt+Tab 목록에서 빼기
                return cp;
            }
        }

        void Arrange()
        {
            int x = Width - 8;
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                x -= buttons[i].Width;
                buttons[i].Location = new Point(x, (HeadH - buttons[i].Height) / 2 + 1);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (buttons != null) Arrange();

        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Palette.Of(M.Color));
            var head = new Rectangle(0, 0, Width, HeadH);
            using (var br = new LinearGradientBrush(new Rectangle(-CardFrame.Inset, -CardFrame.Inset, Width + CardFrame.Inset * 2, HeadH + CardFrame.Inset + 1), Palette.HeadStart(M.Color), Palette.HeadEnd(M.Color), 0f)) g.FillRectangle(br, head);
            // 머리띠 아래를 흰색으로 살짝 풀어 주기
            var fade = new Rectangle(0, HeadH - 12, Width, 13);
            using (var br = new LinearGradientBrush(fade, Color.FromArgb(0, Palette.Of(M.Color)), Palette.Of(M.Color), 90f)) g.FillRectangle(br, fade);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DateTime? due = M.Due();
            string lab = M.AlarmLabel();
            if (M.Done) lab = "완료" + (lab.Length > 0 ? " · " + lab : "");
            int maxW = buttons[0].Left - 18;
            if (lab.Length > 0 && maxW > 40)
            {
                int w = Math.Min(TextRenderer.MeasureText(lab, pillFont).Width + 20, maxW);
                var r = new Rectangle(12, (HeadH - 24) / 2 + 1, w, 24);
                bool soon = due.HasValue && (due.Value - DateTime.Now).TotalMinutes < 60;
                if (M.Done) Icons.Pill(g, r, lab, pillFont, Color.FromArgb(200, 255, 255, 255), Palette.Sub, Color.Empty);
                else if (soon) Icons.Pill(g, r, lab, pillFont, Palette.Accent, Color.White, Color.Empty);
                else if (due.HasValue) Icons.Pill(g, r, lab, pillFont, Color.FromArgb(225, 255, 255, 255), Palette.AccentDark, Color.Empty);
                else Icons.Pill(g, r, lab, pillFont, Color.FromArgb(200, 255, 255, 255), Palette.Sub, Color.Empty);
            }
            else Icons.Sparkle(g, 20, HeadH / 2f + 1, 6, Color.FromArgb(230, 255, 255, 255));

        }

        // 머리띠는 끌어서 옮기고, 가장자리는 끌어서 크기 조절
        protected override void WndProc(ref Message msg)
        {
            if (msg.Msg == 0xA3) return; // 머리띠 더블클릭으로 최대화되지 않게
            if (msg.Msg == 0xA5 && (int)msg.WParam == 2) { ShowMenu(this, PointToClient(Cursor.Position)); return; } // 머리띠 오른쪽 클릭
            base.WndProc(ref msg);
            if (msg.Msg == 0x84 && (int)msg.Result == 1)
            {
                Point p = PointToClient(Native.Pt(msg.LParam));
                const int g = 6;
                if (p.X >= Width - 16 && p.Y >= Height - 16) { msg.Result = (IntPtr)17; return; }
                bool l = p.X < g, r = p.X >= Width - g, t = p.Y < g, b = p.Y >= Height - g;
                int hit = t && l ? 13 : t && r ? 14 : b && l ? 16 : b && r ? 17 : l ? 10 : r ? 11 : t ? 12 : b ? 15 : p.Y < HeadH ? 2 : 1;
                msg.Result = (IntPtr)hit;
            }
        }

        public void FocusBody()
        {
            body.Focus();
            body.SelectionStart = body.TextLength;
        }

        static string LinkAt(string s, int i)
        {
            if (string.IsNullOrEmpty(s) || i < 0 || i >= s.Length || char.IsWhiteSpace(s[i])) return null;
            int a = i, b = i;
            while (a > 0 && !char.IsWhiteSpace(s[a - 1])) a--;
            while (b < s.Length && !char.IsWhiteSpace(s[b])) b++;
            string w = s.Substring(a, b - a).TrimEnd('.', ',', ')', ']', '>', '"', '\'');
            int p = w.IndexOf("http", StringComparison.OrdinalIgnoreCase);
            if (p < 0) return null;
            w = w.Substring(p);
            if (!(w.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || w.StartsWith("https://", StringComparison.OrdinalIgnoreCase))) return null;
            if (i < a + p || i >= a + p + w.Length) return null;
            return w.Length > 8 ? w : null;
        }

        void Changed(bool text)
        {
            if (text) M.Updated = T.Fmt(DateTime.Now);
            else Apply();
            app.Store.SaveSoon();
        }

        public void Apply()
        {
            Color c = Palette.Of(M.Color);
            BackColor = c;
            wrap.BackColor = c;
            body.BackColor = c;
            body.ForeColor = M.Done ? Palette.Sub : Palette.Ink;
            bBell.Active = M.Due().HasValue;
            bPin.Active = M.TopMost;
            foreach (var b in buttons) b.Invalidate();
            if (frame.TopMost != M.TopMost) frame.TopMost = M.TopMost;
            if (TopMost != M.TopMost) TopMost = M.TopMost;
            DrawFrame();
            Invalidate();
        }

        void DrawFrame()
        {
            if (Width <= 0 || Height <= 0) return;
            if (frame.IsDisposed) return;
            frame.Render(Bounds, Palette.HeadStart(M.Color), Palette.HeadEnd(M.Color), Palette.Of(M.Color), HeadH, active);
        }

        void ShowMenu(Control at, Point where)
        {
            var cm = new ContextMenuStrip { Font = UI.Font(10f) };
            var colors = new ToolStripMenuItem("색상");
            for (int i = 0; i < Palette.Keys.Length; i++)
            {
                string k = Palette.Keys[i];
                var it = new ToolStripMenuItem(Palette.Names[i], Icons.Swatch(k));
                it.Checked = M.Color == k;
                it.Click += delegate { M.Color = k; app.LastColor = k; Changed(false); };
                colors.DropDownItems.Add(it);
            }
            cm.Items.Add(colors);
            cm.Items.Add("알람 설정…", null, delegate { app.EditAlarm(M, this); });
            if (M.AlarmOn) cm.Items.Add("알람 해제", null, delegate { M.AlarmOn = false; M.SnoozeAt = null; Changed(false); });
            var top = new ToolStripMenuItem("항상 위", null, delegate { M.TopMost = !M.TopMost; Changed(false); });
            top.Checked = M.TopMost;
            cm.Items.Add(top);
            cm.Items.Add(M.Done ? "완료 취소" : "완료 처리", null, delegate { M.Done = !M.Done; if (M.Done) M.SnoozeAt = null; Changed(false); });
            cm.Items.Add(new ToolStripSeparator());
            cm.Items.Add("메모 목록", null, delegate { app.OpenList(); });
            cm.Items.Add("숨기기", null, delegate { app.HideMemo(M); });
            cm.Items.Add("삭제…", null, delegate { app.DeleteMemos(new[] { M }, this); });
            cm.Show(at, where);
        }
    }
}
