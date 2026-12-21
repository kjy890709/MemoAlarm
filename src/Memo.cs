using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MemoAlarm
{
    // 메모 하나 (memos.json 에 그대로 저장됨)
    public class Memo
    {
        public string Id { get; set; }
        public string Text { get; set; }
        public string Color { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
        public bool Visible { get; set; }
        public bool TopMost { get; set; }
        public bool Done { get; set; }
        public bool AlarmOn { get; set; }
        public string AlarmAt { get; set; }   // "yyyy-MM-dd HH:mm" (로컬 시각)
        public string Repeat { get; set; }    // none, daily, weekdays, weekly, monthly
        public string SnoozeAt { get; set; }  // 다시 알림 시각, 없으면 null
        public bool AlarmFired { get; set; }  // 반복 없는 알람이 이미 울렸는지
        public string Created { get; set; }
        public string Updated { get; set; }

        public bool Repeats { get { return !string.IsNullOrEmpty(Repeat) && Repeat != "none"; } }

        // 다음에 울릴 시각 (없으면 null)
        public DateTime? Due()
        {
            if (!AlarmOn || Done) return null;
            DateTime? s = T.Parse(SnoozeAt);
            if (s.HasValue) return s;
            if (AlarmFired) return null;
            return T.Parse(AlarmAt);
        }

        public string FirstLine()
        {
            string t = (Text ?? "").Trim();
            if (t.Length == 0) return "(빈 메모)";
            int i = t.IndexOf('\n');
            if (i >= 0) t = t.Substring(0, i);
            return t.Trim('\r', ' ');
        }

        public string AlarmLabel()
        {
            if (!AlarmOn) return "";
            DateTime? d = Due();
            if (!d.HasValue) return Done ? "" : "지난 알람";
            string r = T.RepeatShort(Repeat);
            return T.When(d.Value) + (r.Length > 0 ? " · " + r : "") + (T.Parse(SnoozeAt).HasValue ? " (다시 알림)" : "");
        }
    }

    // 시각·반복 계산
    public static class T
    {
        public const string F = "yyyy-MM-dd HH:mm";
        public static readonly string[] RepeatKeys = { "none", "daily", "weekdays", "weekly", "monthly" };
        public static readonly string[] RepeatNames = { "반복 안 함", "매일", "평일 (월~금)", "매주 같은 요일", "매월 같은 날" };
        const string Days = "일월화수목금토";

        public static string Fmt(DateTime d) { return d.ToString(F, CultureInfo.InvariantCulture); }

        public static DateTime? Parse(string s)
        {
            DateTime d;
            if (!string.IsNullOrEmpty(s) && DateTime.TryParseExact(s, F, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
            return null;
        }

        public static string RepeatShort(string k)
        {
            switch (k)
            {
                case "daily": return "매일";
                case "weekdays": return "평일";
                case "weekly": return "매주";
                case "monthly": return "매월";
                default: return "";
            }
        }

        public static string Clock(DateTime d)
        {
            int h = d.Hour % 12 == 0 ? 12 : d.Hour % 12;
            return (d.Hour < 12 ? "오전 " : "오후 ") + h + ":" + d.Minute.ToString("00");
        }

        public static string When(DateTime d)
        {
            DateTime today = DateTime.Today;
            if (d.Date == today) return "오늘 " + Clock(d);
            if (d.Date == today.AddDays(1)) return "내일 " + Clock(d);
            if (d.Date == today.AddDays(-1)) return "어제 " + Clock(d);
            return d.Month + "/" + d.Day + "(" + Days[(int)d.DayOfWeek] + ") " + Clock(d);
        }

        static bool Weekend(DateTime d) { return d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday; }

        // 반복 알람: after 보다 뒤인 첫 시각
        public static DateTime NextAfter(DateTime at, string rep, DateTime after)
        {
            DateTime d = at;
            int day = at.Day, n = 0;
            if (rep == "weekdays") while (Weekend(d)) d = d.AddDays(1);
            while (d <= after && n++ < 20000)
            {
                if (rep == "daily") d = d.AddDays(1);
                else if (rep == "weekly") d = d.AddDays(7);
                else if (rep == "monthly")
                {
                    DateTime f = new DateTime(d.Year, d.Month, 1).AddMonths(1);
                    d = new DateTime(f.Year, f.Month, Math.Min(day, DateTime.DaysInMonth(f.Year, f.Month)), at.Hour, at.Minute, 0);
                }
                else if (rep == "weekdays") { do d = d.AddDays(1); while (Weekend(d)); }
                else break;
            }
            return d;
        }

        // 분 단위로 올림 (다시 알림이 정해진 분보다 일찍 울리지 않게)
        public static DateTime CeilMinute(DateTime d)
        {
            DateTime m = new DateTime(d.Year, d.Month, d.Day, d.Hour, d.Minute, 0);
            return m < d ? m.AddMinutes(1) : m;
        }

        public static string Cut(string s, int n)
        {
            s = (s ?? "").Replace("\r", "").Replace('\n', ' ').Trim();
            return s.Length > n ? s.Substring(0, n) + "…" : s;
        }
    }

    public static class Palette
    {
        public static readonly string[] Keys = { "yellow", "pink", "orange", "green", "blue", "purple", "white" };
        public static readonly string[] Names = { "노랑", "분홍", "주황", "연두", "하늘", "보라", "흰색" };
        static readonly int[] Rgb = { 0xFFF27A, 0xFFC4D6, 0xFFD3A3, 0xD4F5BE, 0xC4E4FF, 0xDED0FF, 0xFFFFFF };
        public static readonly Color Ink = Color.FromArgb(0x1D, 0x1D, 0x1F);
        public static readonly Color Accent = Color.FromArgb(0xFF, 0x4A, 0x1C);
        public static readonly Color Brand = Color.FromArgb(0xFF, 0xD4, 0x00);

        public static Color Of(string k)
        {
            int i = Array.IndexOf(Keys, k);
            if (i < 0) i = 0;
            return Color.FromArgb(255, Color.FromArgb(Rgb[i]));
        }

        public static Color Shade(string k, double f)
        {
            Color c = Of(k);
            return Color.FromArgb((int)(c.R * f), (int)(c.G * f), (int)(c.B * f));
        }
    }

    public class DataFile
    {
        public int Version { get; set; }
        public bool Mute { get; set; }
        public List<Memo> Memos { get; set; }
    }

    // memos.json 읽기/쓰기 + 하루 한 번 자동 백업
    public class Store
    {
        public List<Memo> Items = new List<Memo>();
        public bool Mute;
        public readonly string Dir, FilePath, BackupDir;
        public string LoadError, LastError;
        public event EventHandler Changed;
        readonly Timer timer = new Timer();
        bool pending;

        public Store(string dir)
        {
            Dir = dir;
            FilePath = Path.Combine(dir, "memos.json");
            BackupDir = Path.Combine(dir, "backup");
            timer.Interval = 600;
            timer.Tick += delegate { SaveNow(); };
        }

        static JavaScriptSerializer Js()
        {
            var j = new JavaScriptSerializer();
            j.MaxJsonLength = int.MaxValue;
            return j;
        }

        public void Load()
        {
            Directory.CreateDirectory(Dir);
            if (!File.Exists(FilePath)) return;
            string txt = File.ReadAllText(FilePath, Encoding.UTF8);
            try
            {
                DataFile d = Js().Deserialize<DataFile>(txt);
                if (d == null || d.Memos == null) throw new InvalidDataException("메모 목록이 없습니다");
                Items = d.Memos.Where(m => m != null && !string.IsNullOrEmpty(m.Id)).ToList();
                Mute = d.Mute;
            }
            catch (Exception e)
            {
                // 깨진 파일은 덮어쓰기 전에 따로 보관
                string keep = Path.Combine(Dir, "memos.broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
                File.Copy(FilePath, keep, true);
                LoadError = "memos.json 파일을 읽지 못했습니다. 원본은 " + Path.GetFileName(keep) + " 로 보관했습니다. (" + e.Message + ")";
                Items = new List<Memo>();
            }
            foreach (var m in Items)
            {
                if (string.IsNullOrEmpty(m.Repeat)) m.Repeat = "none";
                if (string.IsNullOrEmpty(m.Color)) m.Color = "yellow";
                if (m.Text == null) m.Text = "";
            }
        }

        public void SaveSoon()
        {
            pending = true;
            timer.Stop();
            timer.Start();
            var h = Changed;
            if (h != null) h(this, EventArgs.Empty);
        }

        public void SaveNow()
        {
            timer.Stop();
            if (!pending) return;
            pending = false;
            try
            {
                Directory.CreateDirectory(Dir);
                if (File.Exists(FilePath))
                {
                    Directory.CreateDirectory(BackupDir);
                    string b = Path.Combine(BackupDir, "memos-" + DateTime.Now.ToString("yyyy-MM-dd") + ".json");
                    if (!File.Exists(b)) { File.Copy(FilePath, b); Prune(); }
                }
                string json = Js().Serialize(new DataFile { Version = 1, Mute = Mute, Memos = Items });
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
                LastError = null;
            }
            catch (Exception e)
            {
                pending = true;
                LastError = e.Message;
                timer.Interval = 5000; // 잠시 뒤 다시 시도
                timer.Start();
                return;
            }
            timer.Interval = 600;
        }

        // 백업은 최근 30일치만 보관
        void Prune()
        {
            foreach (var f in Directory.GetFiles(BackupDir, "memos-*.json").OrderByDescending(f => f).Skip(30))
            {
                try { File.Delete(f); } catch { }
            }
        }
    }
}
