using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MemoAlarm
{
    // 바탕화면에 붙는 메모 한 장
    public class NoteForm : Form
    {
        public readonly Memo M;
        public bool Force;
        readonly MainContext app;
        readonly Panel head;
        readonly GripPanel wrap;
        readonly Label info;
        readonly RichTextBox body;
        readonly IconButton bBell, bPin;
        bool ready, active;

        public NoteForm(Memo m, MainContext app, ToolTip tt)
        {
            M = m;
            this.app = app;
            Text = "메모";
            Icon = app.BigIcon;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(170, 110);
            Padding = new Padding(3);
            KeyPreview = true;

            var r = new Rectangle(m.X, m.Y, Math.Max(170, m.W), Math.Max(110, m.H));
            if (!Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(new Rectangle(r.X, r.Y, r.Width, 30))))
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                r.X = wa.Left + (wa.Width - r.Width) / 2;
                r.Y = wa.Top + (wa.Height - r.Height) / 2;
            }
            Bounds = r;

            head = new Panel { Dock = DockStyle.Top, Height = 30 };
            info = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
                Font = new Font("맑은 고딕", 9f, FontStyle.Bold), Padding = new Padding(6, 0, 0, 0), UseMnemonic = false
            };
            var bClose = new IconButton("close", "숨기기 (Ctrl+W)", tt);
            var bMenu = new IconButton("menu", "메뉴 (색상·완료·삭제)", tt);
            bPin = new IconButton("pin", "항상 위에 고정", tt);
            bBell = new IconButton("bell", "알람 설정", tt);
            var bNew = new IconButton("plus", "새 메모 (Ctrl+N)", tt);
            foreach (Control b in new Control[] { bClose, bMenu, bPin, bBell, bNew }) { b.Dock = DockStyle.Right; head.Controls.Add(b); }
            head.Controls.Add(info);
            info.BringToFront();

            body = new RichTextBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DetectUrls = true,
                ScrollBars = RichTextBoxScrollBars.Vertical, Font = new Font("맑은 고딕", 11f), ForeColor = Palette.Ink
            };
            body.Text = m.Text ?? "";
            wrap = new GripPanel { Dock = DockStyle.Fill, Padding = new Padding(9, 6, 4, 14) };
            wrap.Controls.Add(body);
            Controls.Add(head);
            Controls.Add(wrap);
            wrap.BringToFront();

            MouseEventHandler drag = (s, e) => { if (e.Button == MouseButtons.Left) Native.DragWindow(this); };
            head.MouseDown += drag;
            info.MouseDown += drag;
            bNew.Click += delegate { app.NewMemo(this); };
            bBell.Click += delegate { app.EditAlarm(M, this); };
            bPin.Click += delegate { M.TopMost = !M.TopMost; Changed(false); };
            bClose.Click += delegate { app.HideMemo(M); };
            bMenu.Click += delegate { ShowMenu(bMenu); };

            body.TextChanged += delegate
            {
                if (!ready) return;
                M.Text = body.Text;
                Changed(true);
            };
            body.LinkClicked += (s, e) =>
            {
                string u = e.LinkText ?? "";
                if (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    try { Process.Start(u); } catch { }
            };
            // 붙여넣기는 서식 없이 글자만
            body.KeyDown += (s, e) =>
            {
                if ((e.Control && e.KeyCode == Keys.V) || (e.Shift && e.KeyCode == Keys.Insert))
                {
                    e.SuppressKeyPress = true;
                    if (Clipboard.ContainsText()) body.SelectedText = Clipboard.GetText();
                }
            };
            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.N) { e.SuppressKeyPress = true; app.NewMemo(this); }
                else if (e.Control && e.KeyCode == Keys.W) { e.SuppressKeyPress = true; app.HideMemo(M); }
            };
            LocationChanged += delegate { if (ready) { M.X = Left; M.Y = Top; app.Store.SaveSoon(); } };
            SizeChanged += delegate { if (ready) { M.W = Width; M.H = Height; app.Store.SaveSoon(); } };
            Activated += delegate { active = true; Apply(); };
            Deactivate += delegate { active = false; Apply(); };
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
                cp.ClassStyle |= 0x20000;  // CS_DROPSHADOW
                cp.ExStyle |= 0x80;        // WS_EX_TOOLWINDOW: Alt+Tab 목록에서 빼기
                return cp;
            }
        }

        // 가장자리를 끌어 크기 조절
        protected override void WndProc(ref Message msg)
        {
            base.WndProc(ref msg);
            if (msg.Msg == 0x84 && (int)msg.Result == 1)
            {
                Point p = PointToClient(Native.Pt(msg.LParam));
                const int g = 6;
                if (p.X >= Width - 16 && p.Y >= Height - 16) { msg.Result = (IntPtr)17; return; }
                bool l = p.X < g, r = p.X >= Width - g, t = p.Y < g, b = p.Y >= Height - g;
                int hit = t && l ? 13 : t && r ? 14 : b && l ? 16 : b && r ? 17 : l ? 10 : r ? 11 : t ? 12 : b ? 15 : 1;
                msg.Result = (IntPtr)hit;
            }
        }

        public void FocusBody()
        {
            body.Focus();
            body.SelectionStart = body.TextLength;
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
            BackColor = Palette.Shade(M.Color, 0.78);
            head.BackColor = Palette.Shade(M.Color, active ? 0.84 : 0.92);
            wrap.BackColor = c;
            body.BackColor = c;
            body.ForeColor = M.Done ? Color.FromArgb(125, 125, 125) : Palette.Ink;
            DateTime? due = M.Due();
            string lab = M.AlarmLabel();
            info.Text = M.Done ? "완료" + (lab.Length > 0 ? " · " + lab : "") : lab;
            info.ForeColor = due.HasValue && (due.Value - DateTime.Now).TotalMinutes < 60 ? Palette.Accent : Palette.Ink;
            bBell.Active = due.HasValue;
            bPin.Active = M.TopMost;
            bBell.Invalidate();
            bPin.Invalidate();
            if (TopMost != M.TopMost) TopMost = M.TopMost;
        }

        void ShowMenu(Control at)
        {
            var cm = new ContextMenuStrip();
            var colors = new ToolStripMenuItem("색상");
            for (int i = 0; i < Palette.Keys.Length; i++)
            {
                string k = Palette.Keys[i];
                var it = new ToolStripMenuItem(Palette.Names[i], Icons.Swatch(Palette.Of(k)));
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
            cm.Show(at, new Point(0, at.Height));
        }
    }
}
