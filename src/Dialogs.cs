using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MemoAlarm
{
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
            Font = new Font("맑은 고딕", 10f);
            BackColor = Color.White;
            ClientSize = new Size(384, 340);
            TopMost = true;

            var prev = new Label
            {
                Text = T.Cut(m.Text, 120), Location = new Point(16, 14), Size = new Size(352, 46),
                BackColor = Palette.Of(m.Color), Padding = new Padding(8, 6, 8, 6), AutoEllipsis = true, UseMnemonic = false
            };
            if (prev.Text.Length == 0) prev.Text = "(빈 메모)";

            var quick = new FlowLayoutPanel { Location = new Point(12, 68), Size = new Size(362, 76) };
            AddQuick(quick, "10분 후", () => DateTime.Now.AddMinutes(10));
            AddQuick(quick, "30분 후", () => DateTime.Now.AddMinutes(30));
            AddQuick(quick, "1시간 후", () => DateTime.Now.AddHours(1));
            AddQuick(quick, "오늘 오후 6시", () => { var d = DateTime.Today.AddHours(18); return d > DateTime.Now ? d : d.AddDays(1); });
            AddQuick(quick, "내일 오전 9시", () => DateTime.Today.AddDays(1).AddHours(9));

            var lDate = new Label { Text = "날짜", Location = new Point(16, 152), AutoSize = true, ForeColor = Color.DimGray };
            date = new DateTimePicker { Format = DateTimePickerFormat.Long, Location = new Point(16, 174), Width = 190 };
            var lTime = new Label { Text = "시각", Location = new Point(218, 152), AutoSize = true, ForeColor = Color.DimGray };
            time = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "tt h:mm", ShowUpDown = true, Location = new Point(218, 174), Width = 150 };
            var lRep = new Label { Text = "반복", Location = new Point(16, 212), AutoSize = true, ForeColor = Color.DimGray };
            rep = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(16, 234), Width = 352 };
            rep.Items.AddRange(T.RepeatNames);
            err = new Label { Location = new Point(16, 266), Size = new Size(352, 22), ForeColor = Palette.Accent };

            var bOff = new Button { Text = "알람 해제", Location = new Point(16, 294), Size = new Size(96, 34), Visible = m.AlarmOn };
            var bCancel = new Button { Text = "취소", Location = new Point(192, 294), Size = new Size(84, 34), DialogResult = DialogResult.Cancel };
            var bSave = new Button { Text = "저장", Location = new Point(284, 294), Size = new Size(84, 34), BackColor = Palette.Ink, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            Controls.AddRange(new Control[] { prev, quick, lDate, date, lTime, time, lRep, rep, err, bOff, bCancel, bSave });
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
            var b = new Button { Text = text, AutoSize = true, Height = 32, Margin = new Padding(4), FlatStyle = FlatStyle.System };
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
            Font = new Font("맑은 고딕", 10f);
            BackColor = Color.White;
            ClientSize = new Size(420, 318);

            var band = new Panel { Dock = DockStyle.Top, Height = 8, BackColor = Palette.Accent };
            var tag = new Label
            {
                Text = late ? "놓친 알람 · " + T.When(due) : "지금 알람", Location = new Point(18, 20), AutoSize = true,
                ForeColor = Color.DimGray, Font = new Font("맑은 고딕", 10f, FontStyle.Bold)
            };
            var big = new Label
            {
                Text = T.Clock(due), Location = new Point(14, 42), AutoSize = true,
                ForeColor = Palette.Accent, Font = new Font("맑은 고딕", 26f, FontStyle.Bold)
            };
            var text = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
                Location = new Point(18, 100), Size = new Size(384, 104), Font = new Font("맑은 고딕", 11f),
                Text = (string.IsNullOrEmpty(m.Text) ? "(빈 메모)" : m.Text).Replace("\r\n", "\n").Replace("\n", "\r\n"),
                TabStop = false
            };
            text.BackColor = Palette.Of(m.Color);
            var next = new Label { Location = new Point(18, 210), Size = new Size(384, 22), ForeColor = Color.DimGray };
            if (m.AlarmOn && m.Repeats && m.Due().HasValue) next.Text = "다음 알람: " + T.When(m.Due().Value) + " (" + T.RepeatShort(m.Repeat) + ")";

            var row = new FlowLayoutPanel { Location = new Point(12, 240), Size = new Size(400, 70) };
            Button ok = null;
            Action<string, Action, bool> add = (label, act, main) =>
            {
                var b = new Button { Text = label, Size = new Size(main ? 92 : 72, 36), Margin = new Padding(3) };
                if (main) { b.FlatStyle = FlatStyle.Flat; b.BackColor = Palette.Accent; b.ForeColor = Color.White; b.FlatAppearance.BorderSize = 0; ok = b; }
                b.Click += delegate { act(); Close(); };
                row.Controls.Add(b);
            };
            add("5분 뒤", () => app.Snooze(m, 5), false);
            add("10분 뒤", () => app.Snooze(m, 10), false);
            add("메모 보기", () => app.ShowMemo(m, true), false);
            add("완료", () => app.Complete(m), false);
            add("확인", () => { }, true);

            Controls.AddRange(new Control[] { band, tag, big, text, next, row });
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
        readonly Timer refresh = new Timer { Interval = 300 };

        public ListForm(MainContext app)
        {
            this.app = app;
            Text = "메모 목록 - 메모 알람장";
            Icon = app.BigIcon;
            Font = new Font("맑은 고딕", 10f);
            Size = new Size(680, 480);
            MinimumSize = new Size(520, 320);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;

            var top = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(10, 10, 10, 6) };
            var bNew = new Button { Text = "새 메모", Dock = DockStyle.Right, Width = 96 };
            var gap = new Panel { Dock = DockStyle.Right, Width = 8 };
            search = new TextBox { Dock = DockStyle.Fill };
            top.Controls.Add(bNew); top.Controls.Add(gap); top.Controls.Add(search);
            search.BringToFront();

            lv = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = true };
            lv.Columns.Add("내용", 280);
            lv.Columns.Add("알람", 180);
            lv.Columns.Add("상태", 60);
            lv.Columns.Add("수정", 120);

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(8, 6, 8, 6) };
            Action<string, Action<List<Memo>>> btn = (label, act) =>
            {
                var b = new Button { Text = label, AutoSize = true, Height = 32 };
                b.Click += delegate { var s = Selected(); if (s.Count > 0) act(s); else if (label.Contains("폴더")) act(s); };
                bottom.Controls.Add(b);
            };
            btn("보이기", s => { foreach (var m in s) app.ShowMemo(m, s.Count == 1); });
            btn("숨기기", s => { foreach (var m in s) app.HideMemo(m); });
            btn("알람 설정…", s => app.EditAlarm(s[0], this));
            btn("완료 / 취소", s => { foreach (var m in s) app.Complete(m, !m.Done); });
            btn("삭제…", s => app.DeleteMemos(s, this));
            btn("저장 폴더 열기", s => app.OpenDataFolder());

            Controls.Add(lv); Controls.Add(top); Controls.Add(bottom);
            lv.BringToFront();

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
                if (m.Done) it.ForeColor = Color.Gray;
                it.Selected = keep.Contains(m.Id);
                lv.Items.Add(it);
            }
            lv.EndUpdate();
            Text = "메모 목록 (" + app.Store.Items.Count + "개) - 메모 알람장";
        }
    }
}
