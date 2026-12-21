using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace MemoAlarm
{
    static class Build
    {
        public static Label Text(string text, float size, bool strong, Color color, Point at)
        {
            return new Label { Text = text, Font = UI.Font(size, strong), ForeColor = color, Location = at, AutoSize = true, BackColor = Color.Transparent, UseMnemonic = false };
        }
    }

    // 알람 설정 창
    public class AlarmDialog : Form
    {
        public DateTime At;
        public string Repeat = "none";
        public bool Off;
        readonly DateTimePicker date, time;
        readonly ComboBox rep;
        readonly Label err;

        public AlarmDialog(Memo m)
        {
            Text = "알람 설정";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = UI.Font(10f);
            BackColor = Color.White;
            ClientSize = new Size(420, 420);
            TopMost = true;

            var hero = new GradientPanel { Dock = DockStyle.Top, Height = 96, A = Palette.HeadStart(m.Color), B = Palette.HeadEnd(m.Color) };
            hero.Controls.Add(Build.Text("알람 설정", 15f, true, Palette.Ink, new Point(22, 18)));
            var prev = Build.Text("", 10f, false, Palette.Ink, new Point(24, 56));
            prev.AutoSize = false; prev.Size = new Size(372, 24); prev.AutoEllipsis = true;
            prev.Text = m.FirstLine();
            hero.Controls.Add(prev);

            var lQuick = Build.Text("빠른 선택", 9.5f, true, Palette.Sub, new Point(22, 110));
            var quick = new FlowLayoutPanel { Location = new Point(18, 132), Size = new Size(390, 88), BackColor = Color.White };
            AddQuick(quick, "10분 후", () => DateTime.Now.AddMinutes(10));
            AddQuick(quick, "30분 후", () => DateTime.Now.AddMinutes(30));
            AddQuick(quick, "1시간 후", () => DateTime.Now.AddHours(1));
            AddQuick(quick, "오늘 오후 6시", () => { var d = DateTime.Today.AddHours(18); return d > DateTime.Now ? d : d.AddDays(1); });
            AddQuick(quick, "내일 오전 9시", () => DateTime.Today.AddDays(1).AddHours(9));

            var lDate = Build.Text("날짜", 9.5f, true, Palette.Sub, new Point(22, 226));
            date = new DateTimePicker { Format = DateTimePickerFormat.Long, Location = new Point(22, 248), Width = 214, Font = UI.Font(10.5f) };
            var lTime = Build.Text("시각", 9.5f, true, Palette.Sub, new Point(248, 226));
            time = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "tt h:mm", ShowUpDown = true, Location = new Point(248, 248), Width = 150, Font = UI.Font(10.5f) };
            var lRep = Build.Text("반복", 9.5f, true, Palette.Sub, new Point(22, 286));
            rep = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Location = new Point(22, 308), Width = 376, Font = UI.Font(10.5f) };
            rep.Items.AddRange(T.RepeatNames);
            err = Build.Text("", 9.5f, false, Color.FromArgb(0xE5, 0x48, 0x4D), new Point(22, 342));

            var bSave = new PillButton("저장", true);
            var bCancel = new PillButton("취소", false) { DialogResult = DialogResult.Cancel };
            var bOff = new PillButton("알람 해제", false) { Visible = m.AlarmOn };
            bSave.Width = 84; bCancel.Width = 76;
            bSave.Location = new Point(ClientSize.Width - 22 - bSave.Width, 368);
            bCancel.Location = new Point(bSave.Left - 8 - bCancel.Width, 368);
            bOff.Location = new Point(22, 368);

            Controls.AddRange(new Control[] { hero, lQuick, quick, lDate, date, lTime, time, lRep, rep, err, bOff, bCancel, bSave });
            AcceptButton = bSave;
            CancelButton = bCancel;

            DateTime? start = m.AlarmOn ? (m.Due() ?? T.Parse(m.AlarmAt)) : null;
            if (!start.HasValue || (!m.Repeats && start.Value < DateTime.Now))
            {
                var d = DateTime.Now.AddHours(1);
                start = new DateTime(d.Year, d.Month, d.Day, d.Hour, 0, 0);
            }
            Set(start.Value);
            int ri = Array.IndexOf(T.RepeatKeys, m.Repeat ?? "none");
            rep.SelectedIndex = ri < 0 ? 0 : ri;

            bOff.Click += delegate { Off = true; DialogResult = DialogResult.OK; };
            bSave.Click += delegate
            {
                DateTime at = date.Value.Date.Add(new TimeSpan(time.Value.Hour, time.Value.Minute, 0));
                string r = T.RepeatKeys[Math.Max(0, rep.SelectedIndex)];
                if (r == "none" && at <= DateTime.Now) { err.Text = "이미 지난 시각입니다. 앞으로의 시각을 고르세요."; return; }
                if (r != "none") at = T.NextAfter(at, r, DateTime.Now);
                At = at;
                Repeat = r;
                DialogResult = DialogResult.OK;
            };
        }

        void Set(DateTime d)
        {
            date.Value = d.Date;
            time.Value = d;
            if (err != null) err.Text = "";
        }

        void AddQuick(FlowLayoutPanel p, string text, Func<DateTime> when)
        {
            var b = new PillButton(text, false) { Height = 34 };
            b.Click += delegate { Set(T.CeilMinute(when())); };
            p.Controls.Add(b);
        }
    }

    // 알람이 울릴 때 뜨는 창
    public class RingForm : Form
    {
        public RingForm(Memo m, DateTime due, bool late, MainContext app)
        {
            Text = (late ? "놓친 알람" : "알람") + " - 메모 알람장";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            TopMost = true;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.Manual;
            Font = UI.Font(10f);
            BackColor = Color.White;
            ClientSize = new Size(480, 372);

            string tagText = late ? "놓친 알람 · " + T.When(due) : "지금 알람";
            var tagFont = UI.Font(9.5f, true);
            var hero = new GradientPanel { Dock = DockStyle.Top, Height = 132, A = Palette.HeadStart(m.Color), B = Palette.HeadEnd(m.Color), Sparkles = false };
            hero.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int w = TextRenderer.MeasureText(tagText, tagFont).Width + 22;
                Icons.Pill(g, new Rectangle(22, 20, w, 26), tagText, tagFont, late ? Color.FromArgb(230, 255, 255, 255) : Palette.Accent, late ? Palette.AccentDark : Color.White, Color.Empty);
                // 흰 원 안의 종 (가운데 아이콘 느낌)
                float cx = hero.Width - 78, cy = 66;
                using (var glow = new SolidBrush(Color.FromArgb(90, 255, 255, 255))) g.FillEllipse(glow, cx - 50, cy - 50, 100, 100);
                using (var br = new SolidBrush(Color.White)) g.FillEllipse(br, cx - 36, cy - 36, 72, 72);
                using (var pen = new Pen(Palette.Accent, 2.4f) { LineJoin = LineJoin.Round })
                using (var br = new SolidBrush(Palette.Accent))
                using (var p = new GraphicsPath())
                {
                    p.AddArc(cx - 11, cy - 15, 22, 22, 180, 180);
                    p.AddLine(cx + 11, cy - 4, cx + 13, cy + 8);
                    p.AddLine(cx + 13, cy + 8, cx - 13, cy + 8);
                    p.AddLine(cx - 13, cy + 8, cx - 11, cy - 4);
                    p.CloseFigure();
                    using (var fill = new LinearGradientBrush(new RectangleF(cx - 13, cy - 15, 26, 24), Color.FromArgb(0x8E, 0x7C, 0xFF), Color.FromArgb(0x6A, 0xA8, 0xFF), 45f)) g.FillPath(fill, p);
                    g.FillEllipse(br, cx - 3.5f, cy + 9, 7, 7);
                }
                Icons.Sparkle(g, cx + 40, cy - 40, 6, Color.White);
                Icons.Sparkle(g, cx - 46, cy + 30, 4, Color.FromArgb(200, 255, 255, 255));
            };
            hero.Controls.Add(Build.Text(T.Clock(due), 28f, true, Palette.Ink, new Point(16, 56)));

            var card = new CardPanel { Location = new Point(22, 148), Size = new Size(436, 120), Fill = Palette.Of(m.Color), Padding = new Padding(14, 12, 8, 10) };
            var text = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.None, BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill, Font = UI.Font(11f), ForeColor = Palette.Ink, TabStop = false,
                Text = (string.IsNullOrEmpty(m.Text) ? "(빈 메모)" : m.Text).Replace("\r\n", "\n").Replace("\n", "\r\n")
            };
            text.BackColor = Palette.Of(m.Color);
            if (text.Lines.Length > 4 || text.Text.Length > 160) text.ScrollBars = ScrollBars.Vertical; // 길 때만 스크롤바
            card.Controls.Add(text);

            var next = Build.Text("", 9.5f, false, Palette.Sub, new Point(24, 276));
            if (m.AlarmOn && m.Repeats && m.Due().HasValue) next.Text = "다음 알람: " + T.When(m.Due().Value) + " (" + T.RepeatShort(m.Repeat) + ")";

            var row = new FlowLayoutPanel { Location = new Point(18, 306), Size = new Size(450, 52), WrapContents = false, BackColor = Color.White };
            PillButton ok = null;
            Action<string, Action, bool> add = (label, act, main) =>
            {
                var b = new PillButton(label, main) { Height = 40 };
                if (main) ok = b;
                b.Click += delegate { act(); Close(); };
                row.Controls.Add(b);
            };
            add("5분 뒤", () => app.Snooze(m, 5), false);
            add("10분 뒤", () => app.Snooze(m, 10), false);
            add("메모 보기", () => app.ShowMemo(m, true), false);
            add("완료", () => app.Complete(m), false);
            add("확인", () => { }, true);

            Controls.AddRange(new Control[] { hero, card, next, row });
            AcceptButton = ok;
            Shown += delegate { Native.Flash(Handle); if (ok != null) ok.Focus(); };
        }
    }

    // 메모 목록 창
    public class ListForm : Form
    {
        readonly MainContext app;
        readonly TextBox search;
        readonly ListView lv;
        readonly Label title;
        readonly Timer refresh = new Timer { Interval = 300 };

        public ListForm(MainContext app)
        {
            this.app = app;
            Text = "메모 목록 - 메모 알람장";
            Icon = app.BigIcon;
            Font = UI.Font(10f);
            BackColor = Color.White;
            Size = new Size(720, 520);
            MinimumSize = new Size(560, 360);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;

            var hero = new GradientPanel { Dock = DockStyle.Top, Height = 118, Width = ClientSize.Width };
            title = Build.Text("메모 목록", 15f, true, Palette.Ink, new Point(22, 16));
            var searchCard = new CardPanel { Location = new Point(22, 62), Height = 40, Radius = 20, Padding = new Padding(16, 10, 16, 6) };
            searchCard.Width = hero.Width - 22 - 22 - 110;
            searchCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            search = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, Font = UI.Font(10.5f), BackColor = Color.White };
            searchCard.Controls.Add(search);
            var bNew = new PillButton("+ 새 메모", true) { Height = 40, Width = 100, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            bNew.Location = new Point(hero.Width - 22 - bNew.Width, 62);
            hero.Controls.AddRange(new Control[] { title, searchCard, bNew });

            var listWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 8, 16, 0), BackColor = Color.White };
            lv = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = true,
                BorderStyle = BorderStyle.None, Font = UI.Font(10f), ForeColor = Palette.Ink, HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            lv.Columns.Add("내용", 300);
            lv.Columns.Add("알람", 190);
            lv.Columns.Add("상태", 60);
            lv.Columns.Add("수정", 110);
            listWrap.Controls.Add(lv);

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 62, Padding = new Padding(14, 10, 14, 10), BackColor = Color.White };
            bottom.Paint += (s, e) => { using (var pen = new Pen(Palette.Line)) e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0); };
            Action<string, bool, Action<List<Memo>>> btn = (label, needSel, act) =>
            {
                var b = new PillButton(label, false);
                b.Click += delegate { var s = Selected(); if (s.Count > 0 || !needSel) act(s); };
                bottom.Controls.Add(b);
            };
            btn("보이기", true, s => { foreach (var m in s) app.ShowMemo(m, s.Count == 1); });
            btn("숨기기", true, s => { foreach (var m in s) app.HideMemo(m); });
            btn("알람 설정", true, s => app.EditAlarm(s[0], this));
            btn("완료 / 취소", true, s => { foreach (var m in s) app.Complete(m, !m.Done); });
            btn("삭제", true, s => app.DeleteMemos(s, this));
            btn("저장 폴더", false, s => app.OpenDataFolder());

            Controls.Add(listWrap); Controls.Add(hero); Controls.Add(bottom);
            listWrap.BringToFront();

            bNew.Click += delegate { app.NewMemo(null); };
            search.TextChanged += delegate { Fill(); };
            lv.DoubleClick += delegate { foreach (var m in Selected()) app.ShowMemo(m, true); };
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete && lv.Focused) { var sel = Selected(); if (sel.Count > 0) app.DeleteMemos(sel, this); }
                else if (e.KeyCode == Keys.Enter && lv.Focused) { foreach (var m in Selected()) app.ShowMemo(m, true); }
                else if (e.Control && e.KeyCode == Keys.F) { search.Focus(); search.SelectAll(); }
                else if (e.KeyCode == Keys.Escape) Close();
            };
            refresh.Tick += delegate { refresh.Stop(); Fill(); };
            EventHandler onChange = delegate { refresh.Stop(); refresh.Start(); };
            app.Store.Changed += onChange;
            FormClosed += delegate { app.Store.Changed -= onChange; refresh.Dispose(); };
            Load += delegate { Native.Cue(search, "메모 검색 (Ctrl+F)"); };
            Fill();
        }

        List<Memo> Selected()
        {
            return lv.SelectedItems.Cast<ListViewItem>().Select(i => (Memo)i.Tag).ToList();
        }

        public void Fill()
        {
            var keep = new HashSet<string>(Selected().Select(m => m.Id));
            string q = search.Text.Trim();
            var items = app.Store.Items
                .Where(m => q.Length == 0 || (m.Text ?? "").IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .OrderBy(m => m.Done).ThenByDescending(m => m.Updated ?? "").ToList();
            lv.BeginUpdate();
            lv.Items.Clear();
            foreach (var m in items)
            {
                DateTime? u = T.Parse(m.Updated);
                var it = new ListViewItem(new[]
                {
                    m.FirstLine(), m.AlarmLabel(), m.Done ? "완료" : m.Visible ? "보임" : "숨김",
                    u.HasValue ? (u.Value.Date == DateTime.Today ? "오늘 " + u.Value.ToString("HH:mm") : u.Value.ToString("yyyy-MM-dd")) : ""
                });
                it.Tag = m;
                it.BackColor = Palette.Of(m.Color);
                if (m.Done) it.ForeColor = Palette.Sub;
                it.Selected = keep.Contains(m.Id);
                lv.Items.Add(it);
            }
            lv.EndUpdate();
            title.Text = "메모 목록  " + app.Store.Items.Count + "개";
        }
    }
}
