using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MemoAlarm
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            string key = "MemoAlarm-" + Application.ExecutablePath.ToLowerInvariant().GetHashCode().ToString("x");
            bool first;
            using (var mutex = new Mutex(true, @"Local\" + key, out first))
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + key + "-show"))
            {
                if (!first) { signal.Set(); return; } // 이미 실행 중이면 그쪽 메모를 띄움
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => MessageBox.Show("오류가 발생했습니다: " + e.Exception.Message, "메모 알람장", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Application.Run(new MainContext(signal));
                GC.KeepAlive(mutex);
            }
        }
    }

    // 트레이에 상주하며 메모 창과 알람을 관리
    public class MainContext : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "MemoAlarm";

        public readonly Store Store;
        public readonly Icon SmallIcon, BigIcon;
        public bool Exiting;
        public string LastColor = "purple";
        readonly NotifyIcon tray;
        readonly Dictionary<string, NoteForm> notes = new Dictionary<string, NoteForm>();
        readonly Dictionary<string, RingForm> rings = new Dictionary<string, RingForm>();
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer soundStop = new System.Windows.Forms.Timer();
        readonly ToolTip tips = new ToolTip();
        readonly Control ui = new Control();
        readonly HotkeyWindow hotkey;
        ListForm list;
        SoundPlayer player;
        int tickCount;

        public MainContext(EventWaitHandle showSignal)
        {
            IntPtr force = ui.Handle; // 다른 스레드에서 BeginInvoke 할 수 있게 핸들 생성
            SmallIcon = Icons.AppIcon(16);
            BigIcon = Icons.AppIcon(32);

            Store = new Store(Path.Combine(Application.StartupPath, "data"));
            Store.Load();

            tray = new NotifyIcon { Icon = SmallIcon, Text = "메모 알람장", Visible = true, ContextMenuStrip = BuildTrayMenu() };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowAll(); };
            if (Store.LoadError != null) tray.ShowBalloonTip(10000, "메모 알람장", Store.LoadError, ToolTipIcon.Warning);

            bool firstRun = !File.Exists(Store.FilePath) && Store.LoadError == null;
            if (firstRun) Welcome();
            var lastShown = Store.Items.LastOrDefault();
            if (lastShown != null) LastColor = lastShown.Color;
            foreach (var m in Store.Items.Where(x => x.Visible).ToList()) ShowMemo(m, false);

            hotkey = new HotkeyWindow(() => NewMemo(null));
            soundStop.Interval = 120000;
            soundStop.Tick += delegate { StopSound(); };
            tick.Interval = 2000;
            tick.Tick += delegate { Tick(); };
            tick.Start();

            ThreadPool.RegisterWaitForSingleObject(showSignal, (st, to) => ui.BeginInvoke(new Action(ShowAll)), null, -1, false);
            SystemEvents.SessionEnding += delegate { Store.SaveNow(); };
            Application.ApplicationExit += delegate { Store.SaveNow(); tray.Visible = false; };

            if (firstRun)
                tray.ShowBalloonTip(8000, "메모 알람장이 실행 중입니다",
                    "트레이의 노란 아이콘에서 새 메모·목록을 열 수 있습니다. 새 메모 단축키: Ctrl+Alt+M" + (hotkey.Ok ? "" : " (다른 프로그램이 사용 중이라 등록되지 않음)"), ToolTipIcon.Info);
            Tick();
        }

        void Welcome()
        {
            var m = NewMemoObj();
            m.W = 320; m.H = 330;
            m.Text = "메모 알람장에 오신 것을 환영합니다!\n\n" +
                     "· 위쪽 띠를 끌면 옮겨지고, 가장자리나 오른쪽 아래 모서리를 끌면 크기가 바뀝니다.\n" +
                     "· 종 버튼: 알람 설정 (매일·평일·매주·매월 반복)\n" +
                     "· 핀 버튼: 다른 창보다 항상 위에\n" +
                     "· + 버튼, Ctrl+N, 어디서나 Ctrl+Alt+M: 새 메모\n" +
                     "· X 버튼: 메모 숨기기 (트레이 아이콘 > 메모 목록에서 다시 보기)\n" +
                     "· ⋯ 버튼: 색상, 완료, 삭제\n\n" +
                     "내용은 자동 저장됩니다. 이 메모는 ⋯ > 삭제로 지우세요.";
            Store.Items.Add(m);
            Store.SaveSoon();
        }

        Memo NewMemoObj()
        {
            var wa = Screen.PrimaryScreen.WorkingArea;
            int n = Store.Items.Count(x => x.Visible) % 8;
            string now = T.Fmt(DateTime.Now);
            return new Memo
            {
                Id = Guid.NewGuid().ToString("N"), Text = "", Color = LastColor, Repeat = "none",
                X = wa.Right - 320 - n * 28, Y = wa.Top + 40 + n * 28, W = 260, H = 230,
                Visible = true, Created = now, Updated = now
            };
        }

        public void NewMemo(NoteForm from)
        {
            var m = NewMemoObj();
            if (from != null) { m.X = from.Left + 28; m.Y = from.Top + 28; m.Color = from.M.Color; }
            Store.Items.Add(m);
            Store.SaveSoon();
            ShowMemo(m, true);
        }

        public void ShowMemo(Memo m, bool activate)
        {
            NoteForm f;
            if (!notes.TryGetValue(m.Id, out f) || f.IsDisposed) { f = new NoteForm(m, this, tips); notes[m.Id] = f; }
            if (!m.Visible) { m.Visible = true; Store.SaveSoon(); }
            if (!f.Visible) f.Show();
            f.Apply();
            if (activate) { f.Activate(); f.FocusBody(); }
        }

        public void HideMemo(Memo m)
        {
            m.Visible = false;
            NoteForm f;
            if (notes.TryGetValue(m.Id, out f) && !f.IsDisposed) f.Hide();
            Store.SaveSoon();
        }

        public void ShowAll()
        {
            foreach (var m in Store.Items.Where(x => !x.Done || x.Visible).ToList()) ShowMemo(m, false);
        }

        public void HideAll()
        {
            foreach (var m in Store.Items.ToList()) HideMemo(m);
        }

        public void DeleteMemos(IList<Memo> list, IWin32Window owner)
        {
            if (list.Count == 0) return;
            string what = list.Count == 1 ? "이 메모를 삭제할까요?\n\n\"" + T.Cut(list[0].Text, 40) + "\"" : "선택한 메모 " + list.Count + "개를 삭제할까요?";
            if (MessageBox.Show(owner, what + "\n\n삭제하면 되돌릴 수 없습니다. (하루 단위 자동 백업은 data\\backup 폴더에 남습니다)",
                "메모 삭제", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            foreach (var m in list.ToList())
            {
                Store.Items.Remove(m);
                NoteForm f;
                if (notes.TryGetValue(m.Id, out f)) { notes.Remove(m.Id); f.Force = true; f.Close(); }
                RingForm r;
                if (rings.TryGetValue(m.Id, out r)) r.Close();
            }
            Store.SaveSoon();
        }

        public void EditAlarm(Memo m, IWin32Window owner)
        {
            using (var d = new AlarmDialog(m))
            {
                d.Icon = BigIcon;
                if (d.ShowDialog(owner) != DialogResult.OK) return;
                if (d.Off) { m.AlarmOn = false; m.SnoozeAt = null; }
                else
                {
                    m.AlarmOn = true; m.AlarmAt = T.Fmt(d.At); m.Repeat = d.Repeat;
                    m.AlarmFired = false; m.SnoozeAt = null; m.Done = false;
                }
                Changed(m);
            }
        }

        public void Changed(Memo m)
        {
            NoteForm f;
            if (notes.TryGetValue(m.Id, out f) && !f.IsDisposed) f.Apply();
            Store.SaveSoon();
            UpdateTray();
        }

        public void Snooze(Memo m, int minutes)
        {
            m.AlarmOn = true;
            m.SnoozeAt = T.Fmt(T.CeilMinute(DateTime.Now.AddMinutes(minutes)));
            Changed(m);
        }

        public void Complete(Memo m) { Complete(m, true); }

        public void Complete(Memo m, bool done)
        {
            m.Done = done;
            if (done) m.SnoozeAt = null;
            Changed(m);
        }

        void Tick()
        {
            DateTime now = DateTime.Now;
            foreach (var m in Store.Items.ToList())
            {
                DateTime? due = m.Due();
                if (!due.HasValue || due.Value > now || rings.ContainsKey(m.Id)) continue;
                bool late = (now - due.Value).TotalMinutes > 2;
                DateTime? at = T.Parse(m.AlarmAt);
                bool snoozed = T.Parse(m.SnoozeAt).HasValue;
                if (snoozed && !m.AlarmFired && at.HasValue && at.Value > now) { /* 다시 알림이 먼저 울림: 원래 시각은 그대로 */ }
                else if (m.Repeats && at.HasValue) { m.AlarmAt = T.Fmt(T.NextAfter(at.Value, m.Repeat, now)); m.AlarmFired = false; }
                else m.AlarmFired = true;
                m.SnoozeAt = null;
                Changed(m);
                Ring(m, due.Value, late);
            }
            if (tickCount++ % 15 == 0)
            {
                foreach (var f in notes.Values) if (!f.IsDisposed && f.Visible) f.Apply();
                UpdateTray();
            }
        }

        void Ring(Memo m, DateTime due, bool late)
        {
            var r = new RingForm(m, due, late, this) { Icon = BigIcon };
            var wa = Screen.PrimaryScreen.WorkingArea;
            int k = rings.Count;
            r.Location = new Point(wa.Left + (wa.Width - r.Width) / 2 + k * 28, wa.Top + (wa.Height - r.Height) / 2 + k * 28);
            rings[m.Id] = r;
            r.FormClosed += delegate { rings.Remove(m.Id); if (rings.Count == 0) StopSound(); };
            r.Show();
            r.Activate();
            tray.ShowBalloonTip(6000, late ? "놓친 알람" : "메모 알람", T.Cut(m.Text, 180).Length > 0 ? T.Cut(m.Text, 180) : "(빈 메모)", ToolTipIcon.Info);
            if (Store.Mute) return;
            if (late) { SystemSounds.Asterisk.Play(); return; }
            try
            {
                string wav = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Media\Alarm01.wav");
                if (File.Exists(wav))
                {
                    if (player == null) player = new SoundPlayer(wav);
                    player.PlayLooping();
                    soundStop.Stop();
                    soundStop.Start(); // 최대 2분 울림
                }
                else SystemSounds.Exclamation.Play();
            }
            catch { SystemSounds.Exclamation.Play(); }
        }

        void StopSound()
        {
            soundStop.Stop();
            if (player != null) try { player.Stop(); } catch { }
        }

        Memo NextAlarm()
        {
            return Store.Items.Where(m => m.Due().HasValue).OrderBy(m => m.Due().Value).FirstOrDefault();
        }

        void UpdateTray()
        {
            var n = NextAlarm();
            string t = "메모 알람장" + (n != null ? "\n다음 알람: " + T.When(n.Due().Value) : "");
            tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
        }

        ContextMenuStrip BuildTrayMenu()
        {
            var cm = new ContextMenuStrip { Font = UI.Font(10f) };
            var add = new ToolStripMenuItem("새 메모", null, delegate { NewMemo(null); }) { ShortcutKeyDisplayString = "Ctrl+Alt+M" };
            add.Font = UI.Font(10f, true);
            var next = new ToolStripMenuItem("다음 알람 없음");
            var sound = new ToolStripMenuItem("알람 소리", null, delegate { Store.Mute = !Store.Mute; Store.SaveSoon(); });
            var auto = new ToolStripMenuItem("Windows 시작할 때 실행", null, delegate { SetAutoStart(!GetAutoStart()); });
            cm.Items.Add(add);
            cm.Items.Add("메모 목록", null, delegate { OpenList(); });
            cm.Items.Add("모든 메모 보이기", null, delegate { ShowAll(); });
            cm.Items.Add("모든 메모 숨기기", null, delegate { HideAll(); });
            cm.Items.Add(new ToolStripSeparator());
            cm.Items.Add(next);
            cm.Items.Add(new ToolStripSeparator());
            cm.Items.Add(sound);
            cm.Items.Add(auto);
            cm.Items.Add("저장 폴더 열기", null, delegate { OpenDataFolder(); });
            cm.Items.Add(new ToolStripSeparator());
            cm.Items.Add("종료", null, delegate { ExitApp(); });
            Memo nextMemo = null;
            next.Click += delegate { if (nextMemo != null) ShowMemo(nextMemo, true); };
            cm.Opening += delegate
            {
                nextMemo = NextAlarm();
                next.Enabled = nextMemo != null;
                next.Text = nextMemo == null ? "다음 알람 없음" : "다음 알람: " + T.When(nextMemo.Due().Value) + " · " + T.Cut(nextMemo.FirstLine(), 18);
                sound.Checked = !Store.Mute;
                auto.Checked = GetAutoStart();
            };
            return cm;
        }

        public void OpenList()
        {
            if (list == null || list.IsDisposed) list = new ListForm(this);
            if (list.WindowState == FormWindowState.Minimized) list.WindowState = FormWindowState.Normal;
            list.Show();
            list.Activate();
        }

        public void OpenDataFolder()
        {
            try { Directory.CreateDirectory(Store.Dir); Process.Start("explorer.exe", "\"" + Store.Dir + "\""); } catch { }
        }

        static bool GetAutoStart()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(RunName) != null;
        }

        static void SetAutoStart(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue(RunName, false);
                }
            }
            catch (Exception e) { MessageBox.Show("자동 실행 설정을 바꾸지 못했습니다: " + e.Message, "메모 알람장"); }
        }

        void ExitApp()
        {
            Exiting = true;
            Store.SaveNow();
            StopSound();
            tick.Stop();
            hotkey.Dispose();
            foreach (var f in notes.Values.ToList()) { f.Force = true; f.Close(); }
            foreach (var r in rings.Values.ToList()) r.Close();
            if (list != null && !list.IsDisposed) list.Close();
            tray.Visible = false;
            ExitThread();
        }
    }
}
