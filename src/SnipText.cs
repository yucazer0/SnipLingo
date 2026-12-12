// SnipText
// Kısayola bas -> ekranda bir alan seç -> o alandaki yazı sessizce panoya kopyalanır.
// Windows'un kendi OCR motorunu kullanır; internet gerekmez, hiçbir şey kurulmaz.
//
// Akış: exe açılır -> tuş seçme penceresi -> Uygula -> Başlat -> pencere kapanır, araç simge alanında bekler.
// Simgeye sağ tık -> Kapat.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using WSoftwareBitmap = Windows.Graphics.Imaging.SoftwareBitmap;
using WPixelFormat = Windows.Graphics.Imaging.BitmapPixelFormat;
using WAlphaMode = Windows.Graphics.Imaging.BitmapAlphaMode;

namespace SnipText
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Arka plan çöp toplayıcısını kapat: fazladan iş parçacığı ve bellek harcamasın.
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.Batch;

            // Sınama kipi: SnipText.exe --dosya resim.png cikti.txt [dil]
            if (args.Length >= 3 && args[0] == "--dosya")
            {
                return DosyaKipi(args);
            }

            // --sessiz: pencere göstermeden doğrudan simge alanında başla (Windows açılışı için).
            bool sessiz = false;
            foreach (string a in args)
            {
                if (string.Equals(a, "--sessiz", StringComparison.OrdinalIgnoreCase)) sessiz = true;
            }

            bool ilk;
            using (Mutex tekOrnek = new Mutex(true, "SnipText_TekOrnek_7C1E", out ilk))
            {
                if (!ilk)
                {
                    // Zaten çalışıyor: ikinci bir kopya açma, çalışan kopyaya "ayar penceresini göster" de.
                    if (!sessiz)
                    {
                        IntPtr hedef = Native.FindWindow(null, AnaPencere.GIZLI_BASLIK);
                        if (hedef != IntPtr.Zero)
                        {
                            Native.AllowSetForegroundWindow(-1);
                            Native.PostMessage(hedef, AnaPencere.WM_GOSTER, IntPtr.Zero, IntPtr.Zero);
                        }
                    }
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Gunluk.Yaz(e.Exception); };

                using (AnaPencere ana = new AnaPencere(Ayarlar.Yukle(), sessiz))
                {
                    Application.Run();
                }
            }
            return 0;
        }

        private static int DosyaKipi(string[] args)
        {
            int kod = 0;
            Thread t = new Thread(delegate()
            {
                try
                {
                    string dil = args.Length >= 4 ? args[3] : "otomatik";
                    string metin;
                    using (Bitmap b = new Bitmap(args[1]))
                    {
                        metin = MetinOkuyucu.Oku(b, dil);
                    }
                    File.WriteAllText(args[2], metin ?? "", new UTF8Encoding(false));
                }
                catch (Exception ex)
                {
                    kod = 1;
                    try { File.WriteAllText(args[2], "HATA: " + ex, new UTF8Encoding(false)); } catch { }
                }
            });
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            t.Join();
            return kod;
        }
    }

    // ------------------------------------------------------------------ Kısayol kuralları

    internal struct Tus
    {
        public uint Mod;  // Ctrl/Alt/Shift/Win bitleri
        public Keys Vk;   // klavye tuşu (fare kısayolunda Keys.None)
        public int Fare;  // 0: klavye, 1: sol tık, 2: sağ tık, 3: orta (tekerlek) tuş, 4: yan geri, 5: yan ileri
    }

    internal static class Kisayol
    {
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        // Kısayolun ana tuşu olabilecek bir klavye tuşu mu? (Ctrl/Alt/Shift/Win tek başına olmaz.)
        private static bool GecerliVk(Keys k)
        {
            int v = (int)k;
            if (v < 8 || v > 254) return false; // 1-6 fare tuşlarıdır, onlar ayrı tutulur
            switch (k)
            {
                case Keys.ControlKey: case Keys.ShiftKey: case Keys.Menu:
                case Keys.LControlKey: case Keys.RControlKey: case Keys.LShiftKey: case Keys.RShiftKey:
                case Keys.LMenu: case Keys.RMenu: case Keys.LWin: case Keys.RWin:
                case Keys.ProcessKey: case Keys.Packet:
                    return false;
            }
            return true;
        }

        // Ekranda gösterilecek tuş adı.
        private static string TusAdi(Keys k)
        {
            if (k >= Keys.A && k <= Keys.Z) return k.ToString();
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)k - (int)Keys.D0).ToString();
            if (k >= Keys.F1 && k <= Keys.F24) return "F" + ((int)k - (int)Keys.F1 + 1);
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Num " + ((int)k - (int)Keys.NumPad0);
            switch (k)
            {
                case Keys.Space: return "Boşluk";
                case Keys.Enter: return "Enter";
                case Keys.Tab: return "Tab";
                case Keys.Back: return "Backspace";
                case Keys.Delete: return "Delete";
                case Keys.Insert: return "Insert";
                case Keys.Home: return "Home";
                case Keys.End: return "End";
                case Keys.PageUp: return "Page Up";
                case Keys.PageDown: return "Page Down";
                case Keys.Left: return "Sol ok";
                case Keys.Right: return "Sağ ok";
                case Keys.Up: return "Yukarı ok";
                case Keys.Down: return "Aşağı ok";
                case Keys.Escape: return "Esc";
                case Keys.PrintScreen: return "PrintScreen";
                case Keys.Pause: return "Pause";
                case Keys.Scroll: return "Scroll Lock";
                case Keys.CapsLock: return "Caps Lock";
                case Keys.NumLock: return "Num Lock";
                case Keys.Multiply: return "Num *";
                case Keys.Add: return "Num +";
                case Keys.Subtract: return "Num -";
                case Keys.Divide: return "Num /";
                case Keys.Decimal: return "Num ,";
                case Keys.Apps: return "Menü tuşu";
            }
            // Ş, Ğ, virgül gibi tuşlar: klavye düzenindeki karakteri göster.
            uint c = MapVirtualKey((uint)k, 2);
            char harf = (char)(c & 0xFFFF);
            if (harf > ' ') return char.ToUpper(harf, System.Globalization.CultureInfo.CurrentCulture).ToString();
            return k.ToString();
        }

        private static string FareAdi(int fare)
        {
            switch (fare)
            {
                case 1: return "Sol tık";
                case 2: return "Sağ tık";
                case 3: return "Fare orta tuş";
                case 4: return "Fare yan tuş (geri)";
                case 5: return "Fare yan tuş (ileri)";
            }
            return "?";
        }

        private static void ModlariYaz(StringBuilder sb, uint mod)
        {
            if ((mod & MOD_CONTROL) != 0) sb.Append("Ctrl+");
            if ((mod & MOD_ALT) != 0) sb.Append("Alt+");
            if ((mod & MOD_SHIFT) != 0) sb.Append("Shift+");
            if ((mod & MOD_WIN) != 0) sb.Append("Win+");
        }

        // Ekranda gösterilecek hali: "Ctrl+Shift+X", "Fare orta tuş" gibi.
        public static string Goster(Tus t)
        {
            StringBuilder sb = new StringBuilder();
            ModlariYaz(sb, t.Mod);
            sb.Append(t.Fare != 0 ? FareAdi(t.Fare) : TusAdi(t.Vk));
            return sb.ToString();
        }

        public static string Goster(string sakli)
        {
            Tus t;
            return Coz(sakli, out t) ? Goster(t) : sakli;
        }

        // ayarlar.ini'ye yazılan hali: "Ctrl+Shift+X", "Mouse3" gibi.
        public static string Sakla(Tus t)
        {
            StringBuilder sb = new StringBuilder();
            ModlariYaz(sb, t.Mod);
            sb.Append(t.Fare != 0 ? "Mouse" + t.Fare : t.Vk.ToString());
            return sb.ToString();
        }

        public static string ModOnizleme(Keys mods)
        {
            StringBuilder sb = new StringBuilder();
            ModlariYaz(sb, ModCevir(mods));
            sb.Append("...");
            return sb.ToString();
        }

        public static uint ModCevir(Keys mods)
        {
            uint m = 0;
            if ((mods & Keys.Control) != 0) m |= MOD_CONTROL;
            if ((mods & Keys.Alt) != 0) m |= MOD_ALT;
            if ((mods & Keys.Shift) != 0) m |= MOD_SHIFT;
            return m;
        }

        // Seçilemeyecek bir kısayolsa nedenini döner; seçilebiliyorsa null.
        public static string Engel(Tus t)
        {
            if (t.Fare != 0)
            {
                if (t.Fare < 1 || t.Fare > 5) return "Bu fare tuşu algılanamadı, başka bir tuş dene.";
                if ((t.Fare == 1 || t.Fare == 2) && (t.Mod & (MOD_CONTROL | MOD_ALT | MOD_SHIFT | MOD_WIN)) == 0)
                    return FareAdi(t.Fare) + " tek başına kısayol olamaz: her tıklamada araç açılır, bilgisayar kullanılamaz hale gelirdi. " +
                           "Ctrl, Alt ya da Shift ile birlikte bas; tekerlek tuşu ve yan tuşlar tek başına olur.";
                return null;
            }
            if (!GecerliVk(t.Vk)) return "Bu tuş tek başına kısayol olamıyor, başka bir tuş dene.";
            if (t.Vk == Keys.Escape && t.Mod == 0) return "Esc seçilemiyor: alan seçerken vazgeçme tuşu olarak kullanılıyor.";
            return null;
        }

        // Seçilebilir ama yan etkisi olan kısayollar için uyarı; yoksa null.
        public static string Uyari(Tus t)
        {
            string ad = Goster(t);
            if (t.Fare != 0)
            {
                if (t.Mod == 0) return "Not: " + ad + " artık öteki programlara ulaşmaz (o tuşun eski işi çalışmaz).";
                return null;
            }
            bool gucluMod = (t.Mod & (MOD_CONTROL | MOD_ALT | MOD_WIN)) != 0;
            int v = (int)t.Vk;
            bool zararsizTek = (t.Vk >= Keys.F1 && t.Vk <= Keys.F24) || t.Vk == Keys.PrintScreen ||
                               t.Vk == Keys.Pause || t.Vk == Keys.Scroll || (v >= 0xA6 && v <= 0xB7);
            if (!gucluMod && !zararsizTek)
                return "Dikkat: " + ad + " tuşu artık öteki programlara ulaşmaz; yazı yazarken bastığında da araç açılır.";
            if (t.Mod == MOD_CONTROL && t.Vk >= Keys.A && t.Vk <= Keys.Z && "CVXAZYS".IndexOf(t.Vk.ToString()[0]) >= 0)
                return "Dikkat: " + ad + " artık her programda bu aracı açar; eski işini (kopyala, yapıştır gibi) yapmaz.";
            return null;
        }

        // ayarlar.ini'deki yazıyı çözer. Geçersizse ya da seçilemeyecek bir kısayolsa false.
        public static bool Coz(string yazi, out Tus t)
        {
            t = new Tus();
            if (string.IsNullOrEmpty(yazi)) return false;
            string[] parcalar = yazi.Split('+');
            for (int i = 0; i < parcalar.Length; i++)
            {
                string p = parcalar[i].Trim().ToLowerInvariant();
                if (p.Length == 0) return false;
                if (i < parcalar.Length - 1)
                {
                    if (p == "ctrl" || p == "control") t.Mod |= MOD_CONTROL;
                    else if (p == "shift") t.Mod |= MOD_SHIFT;
                    else if (p == "alt") t.Mod |= MOD_ALT;
                    else if (p == "win" || p == "windows") t.Mod |= MOD_WIN;
                    else return false;
                    continue;
                }

                int n;
                if (p.StartsWith("mouse") && p.Length == 6 && p[5] >= '1' && p[5] <= '5')
                {
                    t.Fare = p[5] - '0';
                }
                else if (p.Length == 1 && p[0] >= '0' && p[0] <= '9')
                {
                    t.Vk = (Keys)((int)Keys.D0 + (p[0] - '0'));
                }
                else if (p.StartsWith("num") && p.Length == 4 && p[3] >= '0' && p[3] <= '9')
                {
                    t.Vk = (Keys)((int)Keys.NumPad0 + (p[3] - '0'));
                }
                else if (p == "scrolllock")
                {
                    t.Vk = Keys.Scroll;
                }
                else
                {
                    Keys k;
                    if (int.TryParse(p, out n)) return false; // çıplak sayı tuş adı değildir
                    if (!Enum.TryParse<Keys>(p, true, out k)) return false;
                    t.Vk = k;
                }
            }
            return Engel(t) == null;
        }
    }

    // Fare tuşu kısayol seçildiyse o tuşu sistem genelinde izler. Yalnızca o durumda kurulur;
    // klavye kısayolunda hiç çalışmaz. İşlev olabildiğince hafiftir: fare hareketlerinde hemen döner.
    internal static class FareKancasi
    {
        public const int WM_FARE_KISAYOL = 0x8001; // WM_APP + 1

        private delegate IntPtr KancaIslevi(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, KancaIslevi lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private static readonly KancaIslevi islev = Geri; // çöp toplayıcı silmesin diye saklanır
        private static IntPtr kanca = IntPtr.Zero;
        private static IntPtr hedef = IntPtr.Zero;
        private static int dugme;
        private static uint mod;
        private static bool birakmayiYut;

        public static bool Etkin; // false iken tuş yutulmaz (alan seçme ekranı açıkken)

        public static bool Kur(int fareDugmesi, uint modlar, IntPtr hedefPencere)
        {
            Kaldir();
            dugme = fareDugmesi;
            mod = modlar & (Kisayol.MOD_CONTROL | Kisayol.MOD_ALT | Kisayol.MOD_SHIFT | Kisayol.MOD_WIN);
            hedef = hedefPencere;
            birakmayiYut = false;
            kanca = SetWindowsHookEx(14 /* WH_MOUSE_LL */, islev, GetModuleHandle(null), 0);
            Etkin = kanca != IntPtr.Zero;
            return Etkin;
        }

        public static void Kaldir()
        {
            if (kanca != IntPtr.Zero)
            {
                UnhookWindowsHookEx(kanca);
                kanca = IntPtr.Zero;
            }
            Etkin = false;
        }

        // Windows uzun süre yanıt alamazsa kancayı sessizce düşürebilir; her kullanımdan sonra tazelenir.
        public static void Yenile()
        {
            if (kanca == IntPtr.Zero) return;
            UnhookWindowsHookEx(kanca);
            kanca = SetWindowsHookEx(14, islev, GetModuleHandle(null), 0);
        }

        private static bool Basili(int vk) { return GetAsyncKeyState(vk) < 0; }

        private static bool ModlarUyuyor()
        {
            uint m = 0;
            if (Basili(0x11)) m |= Kisayol.MOD_CONTROL;
            if (Basili(0x12)) m |= Kisayol.MOD_ALT;
            if (Basili(0x10)) m |= Kisayol.MOD_SHIFT;
            if (Basili(0x5B) || Basili(0x5C)) m |= Kisayol.MOD_WIN;
            return m == mod;
        }

        private static IntPtr Geri(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int ileti = (int)wParam;
                if (ileti != 0x0200) // fare hareketi değilse
                {
                    int d = 0;
                    bool basma = false;
                    switch (ileti)
                    {
                        case 0x0201: d = 1; basma = true; break;
                        case 0x0202: d = 1; break;
                        case 0x0204: d = 2; basma = true; break;
                        case 0x0205: d = 2; break;
                        case 0x0207: d = 3; basma = true; break;
                        case 0x0208: d = 3; break;
                        case 0x020B:
                        case 0x020C:
                            int yan = (Marshal.ReadInt32(lParam, 8) >> 16) & 0xFFFF; // MSLLHOOKSTRUCT.mouseData
                            d = yan == 1 ? 4 : (yan == 2 ? 5 : 0);
                            basma = ileti == 0x020B;
                            break;
                    }
                    if (d != 0 && d == dugme)
                    {
                        if (basma)
                        {
                            if (Etkin && ModlarUyuyor())
                            {
                                birakmayiYut = true;
                                Native.PostMessage(hedef, WM_FARE_KISAYOL, IntPtr.Zero, IntPtr.Zero);
                                return (IntPtr)1; // tuşu öteki programlara iletme
                            }
                        }
                        else if (birakmayiYut)
                        {
                            birakmayiYut = false;
                            return (IntPtr)1;
                        }
                    }
                }
            }
            return CallNextHookEx(kanca, nCode, wParam, lParam);
        }
    }

    // ------------------------------------------------------------------ Ayarlar

    internal sealed class Ayarlar
    {
        public string Kisayol = "Ctrl+Shift+X";
        public string Dil = "otomatik";

        public static string DosyaYolu
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ayarlar.ini"); }
        }

        public static Ayarlar Yukle()
        {
            Ayarlar a = new Ayarlar();
            try
            {
                if (!File.Exists(DosyaYolu))
                {
                    a.Kaydet();
                }
                else
                {
                    foreach (string satir in File.ReadAllLines(DosyaYolu, Encoding.UTF8))
                    {
                        string s = satir.Trim();
                        if (s.Length == 0 || s[0] == ';' || s[0] == '#') continue;
                        int i = s.IndexOf('=');
                        if (i <= 0) continue;
                        string ad = s.Substring(0, i).Trim().ToLowerInvariant();
                        string deger = s.Substring(i + 1).Trim();
                        if (deger.Length == 0) continue;
                        if (ad == "kisayol") a.Kisayol = deger;
                        else if (ad == "dil") a.Dil = deger;
                    }
                }
            }
            catch (Exception ex) { Gunluk.Yaz(ex); }
            return a;
        }

        public bool Kaydet()
        {
            try
            {
                File.WriteAllText(DosyaYolu,
                    "; SnipText ayarlari\r\n" +
                    "; Kisayolu buradan degil, SnipText.exe'yi acip kutuya tiklayarak degistir.\r\n" +
                    "kisayol=" + Kisayol + "\r\n" +
                    ";\r\n" +
                    "; dil:  otomatik   tr   en\r\n" +
                    "dil=" + Dil + "\r\n",
                    new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex) { Gunluk.Yaz(ex); return false; }
        }
    }

    internal static class Gunluk
    {
        public static void Yaz(Exception ex)
        {
            try
            {
                string yol = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hata.log");
                File.AppendAllText(yol, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ex + "\r\n\r\n", Encoding.UTF8);
            }
            catch { }
        }
    }

    internal static class Native
    {
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int dwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        public static extern bool HideCaret(IntPtr hWnd);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr min, IntPtr max);
    }

    // Boşta beklerken kullanılmayan belleği Windows'a geri verir.
    internal static class Bellek
    {
        public static void Bosalt()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                Native.SetProcessWorkingSetSize(Native.GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ Arka planda bekleyen görünmez pencere

    internal sealed class AnaPencere : Form
    {
        public static readonly uint WM_GOSTER = Native.RegisterWindowMessage("SnipText_AyarlariGoster_7C1E");
        public const string GIZLI_BASLIK = "SnipText_GizliPencere_7C1E"; // ikinci kopya bu adla bizi bulur

        private const int WM_HOTKEY = 0x0312;
        private const int KISAYOL_ID = 1;
        private const string ACILIS_ANAHTARI = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ACILIS_ADI = "SnipText";

        private readonly Ayarlar ayarlar;
        private readonly Icon ikon;
        private NotifyIcon tepsi;
        private MenuItem acilisOgesi;
        private AyarPenceresi ayarPenceresi;
        private bool mesgul;
        private bool kisayolKayitli;
        private bool fareKisayolu;
        private bool basladi;
        private bool kapaniyor;

        public AnaPencere(Ayarlar a, bool sessiz)
        {
            ayarlar = a;
            Text = GIZLI_BASLIK;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            IntPtr h = Handle; // pencere tutamacını oluştur (bu pencere hiç gösterilmez)
            ikon = IkonUret();

            if (sessiz)
            {
                string hata = Baslat();
                if (hata != null) AyarlariGoster(hata);
                else BeginInvoke(new MethodInvoker(Bellek.Bosalt));
            }
            else
            {
                AyarlariGoster(null);
            }
        }

        public string GecerliKisayol { get { return ayarlar.Kisayol; } }

        protected override void SetVisibleCore(bool value)
        {
            base.SetVisibleCore(false);
        }

        protected override void WndProc(ref Message m)
        {
            if ((m.Msg == WM_HOTKEY && m.WParam.ToInt64() == KISAYOL_ID) || m.Msg == FareKancasi.WM_FARE_KISAYOL)
            {
                if (ayarPenceresi == null) BeginInvoke(new MethodInvoker(Yakala));
                return;
            }
            if (WM_GOSTER != 0 && (uint)m.Msg == WM_GOSTER)
            {
                // exe ikinci kez açıldı: ayar penceresini göster
                BeginInvoke(new MethodInvoker(delegate { AyarlariGoster(null); }));
                return;
            }
            base.WndProc(ref m);
        }

        // ---- kısayol

        // Kısayol şu an kullanılabilir mi diye dener (kalıcı kayıt yapmaz). Uygunsa null döner.
        public string KisayoluDene(string yazi)
        {
            Tus t;
            if (!Kisayol.Coz(yazi, out t)) return "Geçerli bir kısayol seç.";
            if (kisayolKayitli) return null; // zaten bizde kayıtlıysa sorun yok
            if (t.Fare != 0) return null;    // fare tuşları başka programla çakışmaz
            if (!Native.RegisterHotKey(Handle, KISAYOL_ID, t.Mod | Kisayol.MOD_NOREPEAT, (uint)t.Vk)) return CakismaMesaji(t);
            Native.UnregisterHotKey(Handle, KISAYOL_ID);
            return null;
        }

        public bool KisayoluKaydet(string yazi)
        {
            string eski = ayarlar.Kisayol;
            ayarlar.Kisayol = yazi;
            if (!ayarlar.Kaydet()) { ayarlar.Kisayol = eski; return false; }
            if (tepsi != null) tepsi.Text = TepsiYazisi();
            return true;
        }

        private string TepsiYazisi()
        {
            string s = "SnipText (" + Kisayol.Goster(ayarlar.Kisayol) + ")";
            return s.Length > 63 ? s.Substring(0, 63) : s; // Windows sınırı
        }

        private string Etkinlestir()
        {
            if (kisayolKayitli) return null;
            Tus t;
            if (!Kisayol.Coz(ayarlar.Kisayol, out t)) return "Kayıtlı kısayol geçersiz. Kutuya tıklayıp yeni bir tuş seç, sonra Uygula'ya bas.";
            if (t.Fare != 0)
            {
                // Fare tuşu: yalnızca bu durumda fare izleyicisi kurulur.
                if (!FareKancasi.Kur(t.Fare, t.Mod, Handle)) return "Fare tuşu izlenemedi. Başka bir kısayol seç.";
                fareKisayolu = true;
            }
            else
            {
                if (!Native.RegisterHotKey(Handle, KISAYOL_ID, t.Mod | Kisayol.MOD_NOREPEAT, (uint)t.Vk)) return CakismaMesaji(t);
                fareKisayolu = false;
            }
            kisayolKayitli = true;
            return null;
        }

        private void Devredisi()
        {
            if (kisayolKayitli)
            {
                if (fareKisayolu) FareKancasi.Kaldir();
                else Native.UnregisterHotKey(Handle, KISAYOL_ID);
                kisayolKayitli = false;
                fareKisayolu = false;
            }
        }

        private static string CakismaMesaji(Tus t)
        {
            if (t.Vk == Keys.PrintScreen && t.Mod == 0)
                return "PrintScreen şu an Windows'un ekran alıntısı aracına bağlı. Windows Ayarlar > Erişilebilirlik > Klavye bölümünden Print Screen seçeneğini kapatırsan burada kullanabilirsin.";
            return Kisayol.Goster(t) + " şu an başka bir program tarafından kullanılıyor ya da Windows'a ayrılmış. Başka bir kısayol seç.";
        }

        // ---- başlatma / ayar penceresi

        // Kısayolu etkinleştirir ve simge alanına yerleşir. Sorun yoksa null döner.
        public string Baslat()
        {
            string hata = Etkinlestir();
            if (hata != null) return hata;
            if (tepsi == null) TepsiKur();
            basladi = true;
            return null;
        }

        private void AyarlariGoster(string hata)
        {
            if (kapaniyor) return;
            if (ayarPenceresi != null)
            {
                if (ayarPenceresi.WindowState == FormWindowState.Minimized) ayarPenceresi.WindowState = FormWindowState.Normal;
                ayarPenceresi.Activate();
                Native.SetForegroundWindow(ayarPenceresi.Handle);
                return;
            }

            // Pencere açıkken kısayolu bırak ki kutu aynı tuşları görebilsin.
            Devredisi();
            ayarPenceresi = new AyarPenceresi(this, hata, ikon);
            ayarPenceresi.FormClosed += AyarKapandi;
            ayarPenceresi.Show();
            ayarPenceresi.Activate();
            Native.SetForegroundWindow(ayarPenceresi.Handle);
        }

        private void AyarKapandi(object sender, FormClosedEventArgs e)
        {
            ayarPenceresi = null; // pencere kapanırken kendini zaten serbest bırakır
            if (kapaniyor) return;

            if (!basladi)
            {
                Kapat(); // Başlat'a basılmadan pencere kapatıldı: araç da kapansın
                return;
            }

            string hata = Etkinlestir();
            if (hata != null)
            {
                MessageBox.Show(hata, "SnipText", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            BeginInvoke(new MethodInvoker(Bellek.Bosalt));
        }

        // ---- simge alanı

        private void TepsiKur()
        {
            ContextMenu menu = new ContextMenu();
            MenuItem ayar = new MenuItem("Ayarlar", delegate { AyarlariGoster(null); });
            ayar.DefaultItem = true;
            menu.MenuItems.Add(ayar);
            acilisOgesi = new MenuItem("Windows açılışında başlat", AcilisDegistir);
            menu.MenuItems.Add(acilisOgesi);
            menu.MenuItems.Add("-");
            menu.MenuItems.Add(new MenuItem("Kapat", delegate { Kapat(); }));
            menu.Popup += delegate { acilisOgesi.Checked = AcilistaVar(); };

            tepsi = new NotifyIcon();
            tepsi.Icon = ikon;
            tepsi.Text = TepsiYazisi();
            tepsi.ContextMenu = menu;
            tepsi.DoubleClick += delegate { AyarlariGoster(null); };
            tepsi.Visible = true;
        }

        private static bool AcilistaVar()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(ACILIS_ANAHTARI))
                {
                    return k != null && k.GetValue(ACILIS_ADI) != null;
                }
            }
            catch { return false; }
        }

        private void AcilisDegistir(object sender, EventArgs e)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(ACILIS_ANAHTARI))
                {
                    if (k.GetValue(ACILIS_ADI) != null) k.DeleteValue(ACILIS_ADI, false);
                    else k.SetValue(ACILIS_ADI, "\"" + Application.ExecutablePath + "\" --sessiz");
                }
            }
            catch (Exception ex) { Gunluk.Yaz(ex); }
        }

        private void Kapat()
        {
            if (kapaniyor) return;
            kapaniyor = true;
            Devredisi();
            if (tepsi != null) { tepsi.Visible = false; tepsi.Dispose(); tepsi = null; }
            if (ayarPenceresi != null) { AyarPenceresi p = ayarPenceresi; ayarPenceresi = null; p.Close(); }
            Application.ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Devredisi();
                if (tepsi != null) { tepsi.Visible = false; tepsi.Dispose(); tepsi = null; }
                if (ikon != null) ikon.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---- yakalama

        private void Yakala()
        {
            if (mesgul || ayarPenceresi != null) return;
            mesgul = true;
            FareKancasi.Etkin = false; // alan seçerken fare tuşları yutulmasın

            Bitmap ekran = null;
            Bitmap kirpik = null;
            try
            {
                // Ekranın o anki halini dondur (bütün monitörler).
                Rectangle sanal = SystemInformation.VirtualScreen;
                ekran = new Bitmap(sanal.Width, sanal.Height, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(ekran))
                {
                    g.CopyFromScreen(sanal.X, sanal.Y, 0, 0, sanal.Size, CopyPixelOperation.SourceCopy);
                }

                bool tamam;
                Rectangle secim;
                using (SecimEkrani se = new SecimEkrani(ekran, sanal))
                {
                    tamam = se.ShowDialog() == DialogResult.OK;
                    secim = se.Secim;
                }

                if (tamam)
                {
                    secim.Intersect(new Rectangle(0, 0, ekran.Width, ekran.Height));
                    if (secim.Width >= 3 && secim.Height >= 3)
                    {
                        kirpik = ekran.Clone(secim, PixelFormat.Format24bppRgb);
                    }
                }
            }
            catch (Exception ex) { Gunluk.Yaz(ex); }
            finally
            {
                if (ekran != null) ekran.Dispose();
                mesgul = false;
                if (fareKisayolu && kisayolKayitli)
                {
                    FareKancasi.Yenile();
                    FareKancasi.Etkin = true;
                }
            }

            if (kirpik == null)
            {
                BeginInvoke(new MethodInvoker(Bellek.Bosalt)); // vazgeçildi: belleği geri ver
                return;
            }

            // Seçim ekranı çoktan kapandı; yazıyı ayrı bir iş parçacığında oku, bitince panoya koy.
            Bitmap resim = kirpik;
            string dil = ayarlar.Dil;
            Thread okuyucu = new Thread(delegate()
            {
                string metin = null;
                try { metin = MetinOkuyucu.Oku(resim, dil); }
                catch (Exception ex) { Gunluk.Yaz(ex); }
                finally { resim.Dispose(); }

                if (!string.IsNullOrEmpty(metin)) // yazı bulunamadıysa panoya dokunma
                {
                    try { BeginInvoke(new MethodInvoker(delegate { PanoyaYaz(metin); })); }
                    catch { }
                }
                Bellek.Bosalt(); // iş bitti: belleği geri ver, iş parçacığı da kapanır
            });
            okuyucu.IsBackground = true;
            okuyucu.SetApartmentState(ApartmentState.MTA);
            okuyucu.Start();
        }

        private static void PanoyaYaz(string metin)
        {
            try { Clipboard.SetDataObject(metin, true, 10, 100); }
            catch (Exception ex) { Gunluk.Yaz(ex); }
        }

        private static Icon IkonUret()
        {
            using (Bitmap b = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (GraphicsPath yol = new GraphicsPath())
                    {
                        int r = 7;
                        Rectangle k = new Rectangle(1, 1, 30, 30);
                        yol.AddArc(k.X, k.Y, r * 2, r * 2, 180, 90);
                        yol.AddArc(k.Right - r * 2, k.Y, r * 2, r * 2, 270, 90);
                        yol.AddArc(k.Right - r * 2, k.Bottom - r * 2, r * 2, r * 2, 0, 90);
                        yol.AddArc(k.X, k.Bottom - r * 2, r * 2, r * 2, 90, 90);
                        yol.CloseFigure();
                        using (SolidBrush f = new SolidBrush(Color.FromArgb(0, 120, 215))) g.FillPath(f, yol);
                    }
                    using (Font yazi = new Font("Segoe UI", 21, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString("T", yazi, Brushes.White, new RectangleF(0, 1, 32, 32), sf);
                    }
                }
                IntPtr h = b.GetHicon();
                try { return (Icon)Icon.FromHandle(h).Clone(); }
                finally { Native.DestroyIcon(h); }
            }
        }
    }

    // ------------------------------------------------------------------ Tuş seçme penceresi

    // Tuş atama kutusu: önce tıklanır ("dinleme" başlar), sonra basılan tuş ya da fare tuşu seçilir.
    // Tıklanmadan basılan tuşlar yok sayılır.
    internal sealed class TusDugmesi : Button
    {
        public event Action<bool> DinlemeDegisti;        // true: dinleme başladı, false: bitti
        public event Action<Keys> Onizleme;              // yalnızca Ctrl/Alt/Shift basılıyken
        public event Action<Keys, Keys, int> Secildi;    // (Ctrl/Alt/Shift, klavye tuşu, fare tuşu)

        private bool dinliyor;
        private bool tiklamayiYut;

        public TusDugmesi()
        {
            FlatStyle = FlatStyle.Flat;
            BackColor = SystemColors.Window;
            FlatAppearance.BorderColor = Color.FromArgb(150, 150, 150);
            FlatAppearance.MouseOverBackColor = Color.FromArgb(240, 246, 252);
            FlatAppearance.MouseDownBackColor = Color.FromArgb(229, 241, 251);
            UseMnemonic = false;
            Cursor = Cursors.Hand;
        }

        public bool Dinliyor { get { return dinliyor; } }

        private void Basla()
        {
            if (dinliyor) return;
            dinliyor = true;
            BackColor = Color.FromArgb(229, 241, 251);
            FlatAppearance.BorderColor = Color.FromArgb(0, 120, 215);
            if (DinlemeDegisti != null) DinlemeDegisti(true);
        }

        public void Bitir()
        {
            if (!dinliyor) return;
            dinliyor = false;
            BackColor = SystemColors.Window;
            FlatAppearance.BorderColor = Color.FromArgb(150, 150, 150);
            if (DinlemeDegisti != null) DinlemeDegisti(false);
        }

        protected override void OnClick(EventArgs e)
        {
            if (tiklamayiYut) { tiklamayiYut = false; return; }
            base.OnClick(e);
            Basla();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!dinliyor) return base.ProcessCmdKey(ref msg, keyData);

            Keys tus = keyData & Keys.KeyCode;
            Keys mods = keyData & Keys.Modifiers;
            if (tus == Keys.F4 && mods == Keys.Alt) return base.ProcessCmdKey(ref msg, keyData); // Alt+F4: pencereyi kapat
            if ((msg.LParam.ToInt64() & 0x40000000) != 0) return true;                           // basılı tutma tekrarı
            if (tus == Keys.ControlKey || tus == Keys.ShiftKey || tus == Keys.Menu)
            {
                if (Onizleme != null) Onizleme(mods);
                return true;
            }
            if (tus == Keys.LWin || tus == Keys.RWin || tus == Keys.None) return true;
            if (tus == Keys.Escape && mods == Keys.None) { Bitir(); return true; }               // Esc: vazgeç

            if (Secildi != null) Secildi(mods, tus, 0);
            return true;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (dinliyor)
            {
                // PrintScreen yalnızca tuş bırakılırken bildirilir.
                if (e.KeyCode == Keys.PrintScreen) { if (Secildi != null) Secildi(e.Modifiers, Keys.PrintScreen, 0); }
                else if (Control.ModifierKeys == Keys.None && Onizleme != null) Onizleme(Keys.None);
                return;
            }
            base.OnKeyUp(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (dinliyor)
            {
                int fare = 0;
                if (e.Button == MouseButtons.Left) fare = 1;
                else if (e.Button == MouseButtons.Right) fare = 2;
                else if (e.Button == MouseButtons.Middle) fare = 3;
                else if (e.Button == MouseButtons.XButton1) fare = 4;
                else if (e.Button == MouseButtons.XButton2) fare = 5;
                if (fare != 0)
                {
                    tiklamayiYut = true; // bu basış "kutuya tıklama" sayılmasın
                    if (Secildi != null) Secildi(Control.ModifierKeys, Keys.None, fare);
                    return;
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            tiklamayiYut = false;
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Bitir(); // başka yere tıklandı: dinlemeyi bırak
        }
    }

    internal sealed class AyarPenceresi : Form
    {
        private static readonly Color KIRMIZI = Color.FromArgb(196, 43, 28);
        private static readonly Color YESIL = Color.FromArgb(16, 124, 16);
        private static readonly Color TURUNCU = Color.FromArgb(157, 93, 0);
        private static readonly Color GRI = Color.FromArgb(90, 90, 90);
        private const string DINLEME_YAZISI = "Şimdi tuşa bas...";

        private readonly AnaPencere ana;
        private readonly TusDugmesi kutu;
        private readonly Label durum;
        private readonly Button uygulaDugmesi;
        private readonly Button baslatDugmesi;

        private string uygulanan; // kayıtlı (uygulanmış) kısayol, ayarlar.ini biçiminde; geçersizse null
        private string secilen;   // kutuda görünen geçerli seçim; yoksa null

        public AyarPenceresi(AnaPencere anaPencere, string hata, Icon ikon)
        {
            ana = anaPencere;

            SuspendLayout();

            Label baslik = new Label();
            baslik.Text = "SnipText";
            baslik.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            baslik.AutoSize = true;
            baslik.Location = new Point(18, 14);

            Label aciklama = new Label();
            aciklama.Text = "Kısayol tuşu: önce kutuya tıkla, sonra kullanmak istediğin tuşa bas.";
            aciklama.Location = new Point(20, 50);
            aciklama.Size = new Size(360, 20);

            kutu = new TusDugmesi();
            kutu.Font = new Font("Segoe UI", 13F);
            kutu.Location = new Point(20, 76);
            kutu.Size = new Size(360, 38);
            kutu.TabIndex = 0;
            kutu.DinlemeDegisti += DinlemeDegisti;
            kutu.Onizleme += OnizlemeGoster;
            kutu.Secildi += TusSecildi;

            durum = new Label();
            durum.Location = new Point(20, 122);
            durum.Size = new Size(360, 60);

            uygulaDugmesi = new Button();
            uygulaDugmesi.Text = "Uygula";
            uygulaDugmesi.Location = new Point(196, 190);
            uygulaDugmesi.Size = new Size(88, 30);
            uygulaDugmesi.TabIndex = 1;
            uygulaDugmesi.Click += delegate { Uygula(); };

            baslatDugmesi = new Button();
            baslatDugmesi.Text = "Başlat";
            baslatDugmesi.Location = new Point(292, 190);
            baslatDugmesi.Size = new Size(88, 30);
            baslatDugmesi.TabIndex = 2;
            baslatDugmesi.Click += delegate { BaslatTiklandi(); };

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(400, 236);
            Font = new Font("Segoe UI", 9F);
            Controls.Add(baslik);
            Controls.Add(aciklama);
            Controls.Add(kutu);
            Controls.Add(durum);
            Controls.Add(uygulaDugmesi);
            Controls.Add(baslatDugmesi);

            Text = "SnipText";
            Icon = ikon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            ResumeLayout(false);
            PerformLayout();

            // Kayıtlı kısayolu göster.
            Tus t;
            if (Kisayol.Coz(ana.GecerliKisayol, out t))
            {
                uygulanan = Kisayol.Sakla(t);
                secilen = uygulanan;
            }
            KutuyuYaz();
            if (hata != null) DurumYaz(hata, KIRMIZI);
            else OlaganDurum();
            uygulaDugmesi.Enabled = false;
            ActiveControl = baslatDugmesi;
        }

        protected override void WndProc(ref Message m)
        {
            // Alt tuşu tek başına pencere menüsünü açmasın (kısayol seçerken araya girer).
            if (m.Msg == 0x0112 && (m.WParam.ToInt64() & 0xFFF0) == 0xF100) return;
            base.WndProc(ref m);
        }

        private void DurumYaz(string yazi, Color renk)
        {
            durum.ForeColor = renk;
            durum.Text = yazi;
        }

        private void KutuyuYaz()
        {
            kutu.Text = secilen != null ? Kisayol.Goster(secilen) : "Tıkla ve tuş seç";
        }

        private void OlaganDurum()
        {
            if (secilen == null)
                DurumYaz("Henüz kısayol seçilmedi. Kutuya tıkla, sonra bir tuşa bas.", GRI);
            else if (secilen == uygulanan)
                DurumYaz("Şu anki kısayol: " + Kisayol.Goster(secilen) + ". Değiştirmek için kutuya tıkla; değiştirmeyeceksen Başlat'a bas.", GRI);
            else
                DurumYaz("Seçilen: " + Kisayol.Goster(secilen) + ". Kaydetmek için Uygula'ya bas.", GRI);
        }

        private void DinlemeDegisti(bool basladi)
        {
            if (basladi)
            {
                kutu.Text = DINLEME_YAZISI;
                DurumYaz("Dinliyorum: klavyeden bir tuşa bas ya da fare tuşunu bu kutunun üstünde tıkla. Vazgeçmek için Esc.", GRI);
            }
            else
            {
                KutuyuYaz();
                OlaganDurum();
            }
        }

        private void OnizlemeGoster(Keys mods)
        {
            kutu.Text = mods == Keys.None ? DINLEME_YAZISI : Kisayol.ModOnizleme(mods);
        }

        private void TusSecildi(Keys mods, Keys tus, int fare)
        {
            Tus t = new Tus();
            t.Mod = Kisayol.ModCevir(mods);
            t.Vk = tus;
            t.Fare = fare;

            string engel = Kisayol.Engel(t);
            if (engel != null)
            {
                kutu.Text = DINLEME_YAZISI; // dinlemeye devam: başka bir tuş denesin
                DurumYaz(engel, KIRMIZI);
                return;
            }

            secilen = Kisayol.Sakla(t);
            kutu.Bitir(); // kutuya seçilen tuşu yazar
            bool degisti = secilen != uygulanan;
            uygulaDugmesi.Enabled = degisti;

            string uyari = Kisayol.Uyari(t);
            if (uyari != null) DurumYaz(uyari + (degisti ? " Yine de istiyorsan Uygula'ya bas." : ""), TURUNCU);
        }

        private bool Uygula()
        {
            if (secilen == null)
            {
                DurumYaz("Önce bir kısayol seç: kutuya tıkla, sonra bir tuşa bas.", KIRMIZI);
                return false;
            }
            string hata = ana.KisayoluDene(secilen);
            if (hata != null)
            {
                DurumYaz(hata, KIRMIZI);
                return false;
            }
            if (!ana.KisayoluKaydet(secilen))
            {
                DurumYaz("Ayar dosyasına yazılamadı (ayarlar.ini). Klasörün yazılabilir olduğundan emin ol.", KIRMIZI);
                return false;
            }
            uygulanan = secilen;
            uygulaDugmesi.Enabled = false;
            DurumYaz("Kaydedildi: " + Kisayol.Goster(uygulanan) + ". Başlat'a basınca araç arka planda çalışmaya başlar.", YESIL);
            return true;
        }

        private void BaslatTiklandi()
        {
            if (secilen == null)
            {
                DurumYaz("Önce bir kısayol seç: kutuya tıkla, sonra bir tuşa bas.", KIRMIZI);
                return;
            }
            if (secilen != uygulanan && !Uygula()) return; // seçim değiştiyse önce kaydet

            string hata = ana.Baslat();
            if (hata != null)
            {
                DurumYaz(hata, KIRMIZI);
                return;
            }
            Close(); // pencere kapanır, araç simge alanında bekler
        }
    }

    // ------------------------------------------------------------------ Alan seçme ekranı

    internal sealed class SecimEkrani : Form
    {
        private const int WM_DPICHANGED = 0x02E0;

        private readonly Bitmap asil;
        private readonly Rectangle sanal;
        private readonly SolidBrush karartma = new SolidBrush(Color.FromArgb(105, 0, 0, 0));
        private readonly Pen cerceve = new Pen(Color.FromArgb(60, 160, 255), 1f);
        private Point bas;
        private Point son;
        private bool surukleniyor;

        public Rectangle Secim = Rectangle.Empty;

        public SecimEkrani(Bitmap ekran, Rectangle sanalEkran)
        {
            asil = ekran;
            sanal = sanalEkran;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Cursor = Cursors.Cross;
            Bounds = sanal;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW: Alt+Tab listesinde görünmesin
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DPICHANGED) return; // boyutumuzu Windows değiştirmesin
            base.WndProc(ref m);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (Bounds != sanal) Bounds = sanal;
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        private Rectangle SuankiSecim()
        {
            int x = Math.Min(bas.X, son.X), y = Math.Min(bas.Y, son.Y);
            return new Rectangle(x, y, Math.Abs(bas.X - son.X), Math.Abs(bas.Y - son.Y));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // Dondurulmuş ekranı çiz, seçim dışında kalan yeri karart. (Ayrı bir "karartılmış kopya" tutulmaz.)
            Graphics g = e.Graphics;
            Rectangle kirp = e.ClipRectangle;
            if (kirp.Width <= 0 || kirp.Height <= 0) return;

            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(asil, kirp, kirp, GraphicsUnit.Pixel);

            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.CompositingMode = CompositingMode.SourceOver;
            Rectangle s = surukleniyor ? SuankiSecim() : Rectangle.Empty;
            bool secimVar = s.Width > 0 && s.Height > 0;
            using (Region bolge = new Region(kirp))
            {
                if (secimVar) bolge.Exclude(s);
                g.FillRegion(karartma, bolge);
            }
            if (secimVar) g.DrawRectangle(cerceve, s.X, s.Y, s.Width - 1, s.Height - 1);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                bas = e.Location;
                son = e.Location;
                surukleniyor = true;
            }
            else
            {
                DialogResult = DialogResult.Cancel; // sağ tık: vazgeç
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!surukleniyor) return;
            Rectangle eski = SuankiSecim();
            son = e.Location;
            Rectangle yeni = SuankiSecim();
            Rectangle kirli = Rectangle.Union(eski, yeni);
            kirli.Inflate(2, 2);
            Invalidate(kirli);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !surukleniyor) return;
            son = e.Location;
            Rectangle s = SuankiSecim();
            surukleniyor = false;
            if (s.Width >= 4 && s.Height >= 4)
            {
                Secim = s;
                DialogResult = DialogResult.OK; // bırakıldığı an ekran kapanır
            }
            else
            {
                Invalidate(); // sadece tıklandı: yeniden seçmesini bekle
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                karartma.Dispose();
                cerceve.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // ------------------------------------------------------------------ Yazı tanıma (Windows OCR)

    internal static class MetinOkuyucu
    {
        private const int KENAR = 16;                 // yazı kenara yapışmasın diye eklenen boşluk
        private const double HEDEF_YUKSEKLIK = 32.0;  // OCR'ın en rahat okuduğu harf yüksekliği (piksel)
        private static readonly object kilit = new object();

        private struct Kutu { public double Sol, Ust, Sag, Alt; }

        // Arka plan (MTA) iş parçacığından çağrılmalıdır. OCR motorları her seferinde kurulur
        // (1 ms'den kısa sürer) ve iş bitince bırakılır; boşta bellekte bir şey tutulmaz.
        public static string Oku(Bitmap resim, string dil)
        {
            lock (kilit) { return OkuIc(resim, dil); }
        }

        private static string OkuIc(Bitmap resim, string dil)
        {
            OcrEngine ana, ingilizce;
            MotorlariSec(dil, out ana, out ingilizce);
            if (ana == null) throw new InvalidOperationException("Windows OCR motoru oluşturulamadı (dil paketi yok).");

            int enBuyuk = (int)OcrEngine.MaxImageDimension;

            // 1. geçiş: olduğu gibi oku ve harflerin ne kadar büyük olduğunu ölç.
            double olcek = OlcekSinirla(resim, 1.0, enBuyuk);
            Bitmap hazir = Hazirla(resim, olcek);
            try
            {
                OcrResult sonuc = Tani(ana, hazir);
                double yukseklik = OrtancaKelimeYuksekligi(sonuc);

                // 2. geçiş: harfleri ideal boyuta getirip yeniden oku (küçük ekran yazılarında fark yaratır).
                double yeni = olcek;
                if (yukseklik <= 0)
                {
                    yeni = OlcekSinirla(resim, 3.0, enBuyuk); // hiçbir şey okunamadı: yazı çok küçük olabilir
                }
                else
                {
                    double oran = HEDEF_YUKSEKLIK / yukseklik;
                    if (oran > 1.4 || oran < 0.7)
                        yeni = OlcekSinirla(resim, Math.Max(0.3, Math.Min(5.0, olcek * oran)), enBuyuk);
                }
                if (Math.Abs(yeni - olcek) / olcek > 0.15)
                {
                    Bitmap hazir2 = Hazirla(resim, yeni);
                    OcrResult ikinci = Tani(ana, hazir2);
                    if (KelimeSayisi(ikinci) * 10 >= KelimeSayisi(sonuc) * 7 && KelimeSayisi(ikinci) > 0)
                    {
                        hazir.Dispose();
                        hazir = hazir2;
                        sonuc = ikinci;
                    }
                    else hazir2.Dispose();
                }

                // Otomatik kipte teknik satırlar (adres, kod, dosya yolu) için İngilizce motora da sor.
                if (ingilizce != null && KelimeSayisi(sonuc) > 0)
                {
                    return Birlestir(sonuc, Tani(ingilizce, hazir));
                }
                return Birlestir(sonuc, null);
            }
            finally { hazir.Dispose(); }
        }

        // ---- motor seçimi

        private static void MotorlariSec(string dil, out OcrEngine ana, out OcrEngine ingilizce)
        {
            ana = null; ingilizce = null;
            string d = (dil ?? "").Trim().ToLowerInvariant();
            bool otomatik = d.Length == 0 || d == "otomatik" || d == "auto";

            if (!otomatik) ana = DildenMotor(d);
            if (ana == null) ana = DildenMotor("");
            if (otomatik && ana != null &&
                !ana.RecognizerLanguage.LanguageTag.ToLowerInvariant().StartsWith("en"))
            {
                ingilizce = DildenMotor("en");
            }
        }

        // "" = Windows'ta ayarlı dil; "en" yazılırsa en-GB / en-US gibi yüklü olan eşleşme bulunur.
        private static OcrEngine DildenMotor(string d)
        {
            OcrEngine motor = null;
            if (d.Length == 0)
            {
                motor = OcrEngine.TryCreateFromUserProfileLanguages();
                if (motor != null) return motor;
            }
            foreach (Windows.Globalization.Language l in OcrEngine.AvailableRecognizerLanguages)
            {
                string etiket = l.LanguageTag.ToLowerInvariant();
                if (d.Length == 0 || etiket == d || etiket.StartsWith(d + "-"))
                {
                    motor = OcrEngine.TryCreateFromLanguage(l);
                    if (motor != null) break;
                }
            }
            return motor;
        }

        // ---- görüntü hazırlama

        private static double OlcekSinirla(Bitmap resim, double istenen, int enBuyukBoyut)
        {
            double s = istenen;
            double sinirG = (enBuyukBoyut - 2.0 * KENAR) / resim.Width;
            double sinirY = (enBuyukBoyut - 2.0 * KENAR) / resim.Height;
            s = Math.Min(s, Math.Min(sinirG, sinirY));
            // Aşırı büyük resimlerde bellek ve süre patlamasın: en fazla ~16 milyon piksel.
            double pikselSiniri = Math.Sqrt(16000000.0 / ((double)resim.Width * resim.Height));
            s = Math.Min(s, pikselSiniri);
            return Math.Max(0.05, s);
        }

        private static Bitmap Hazirla(Bitmap kaynak, double olcek)
        {
            int g = Math.Max(1, (int)Math.Round(kaynak.Width * olcek));
            int y = Math.Max(1, (int)Math.Round(kaynak.Height * olcek));
            Bitmap b = new Bitmap(g + 2 * KENAR, y + 2 * KENAR, PixelFormat.Format32bppArgb);
            using (Graphics gr = Graphics.FromImage(b))
            {
                gr.Clear(Color.FromArgb(255, kaynak.GetPixel(0, 0))); // kenar boşluğu arka plan renginde olsun
                gr.InterpolationMode = Math.Abs(olcek - 1.0) < 0.001
                    ? InterpolationMode.NearestNeighbor
                    : InterpolationMode.HighQualityBicubic;
                gr.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (ImageAttributes oz = new ImageAttributes())
                {
                    oz.SetWrapMode(WrapMode.TileFlipXY);
                    gr.DrawImage(kaynak, new Rectangle(KENAR, KENAR, g, y),
                                 0, 0, kaynak.Width, kaynak.Height, GraphicsUnit.Pixel, oz);
                }
            }
            return b;
        }

        private static OcrResult Tani(OcrEngine motor, Bitmap b)
        {
            // Pikselleri (BGRA, satır başına genişlik*4 bayt) doğrudan OCR'a ver.
            int g = b.Width, y = b.Height;
            byte[] veri = new byte[g * 4 * y];
            BitmapData bd = b.LockBits(new Rectangle(0, 0, g, y), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(bd.Scan0, veri, 0, veri.Length); }
            finally { b.UnlockBits(bd); }

            IBuffer tampon;
            using (DataWriter yazici = new DataWriter())
            {
                yazici.WriteBytes(veri);
                tampon = yazici.DetachBuffer();
            }
            using (WSoftwareBitmap sb = WSoftwareBitmap.CreateCopyFromBuffer(tampon, WPixelFormat.Bgra8, g, y, WAlphaMode.Premultiplied))
            {
                return Bekle(motor.RecognizeAsync(sb));
            }
        }

        // İşlem bitene kadar işlemci harcamadan bekler.
        private static T Bekle<T>(Windows.Foundation.IAsyncOperation<T> islem)
        {
            if (islem.Status == Windows.Foundation.AsyncStatus.Started)
            {
                ManualResetEvent bitti = new ManualResetEvent(false);
                islem.Completed = delegate(Windows.Foundation.IAsyncOperation<T> i, Windows.Foundation.AsyncStatus d) { bitti.Set(); };
                if (!bitti.WaitOne(60000)) throw new TimeoutException("Yazı tanıma zamanında bitmedi.");
            }
            if (islem.Status != Windows.Foundation.AsyncStatus.Completed)
            {
                Exception hata = islem.ErrorCode;
                throw hata ?? new InvalidOperationException("Yazı tanıma tamamlanamadı.");
            }
            return islem.GetResults();
        }

        // ---- sonuçları değerlendirme

        private static int KelimeSayisi(OcrResult sonuc)
        {
            int n = 0;
            if (sonuc == null) return 0;
            foreach (OcrLine satir in sonuc.Lines) n += satir.Words.Count;
            return n;
        }

        private static double OrtancaKelimeYuksekligi(OcrResult sonuc)
        {
            List<double> liste = new List<double>();
            if (sonuc != null)
            {
                foreach (OcrLine satir in sonuc.Lines)
                    foreach (OcrWord kelime in satir.Words)
                        liste.Add(kelime.BoundingRect.Height);
            }
            if (liste.Count == 0) return 0;
            liste.Sort();
            return liste[liste.Count / 2];
        }

        private static bool KutuBul(OcrLine satir, out Kutu k)
        {
            k = new Kutu();
            bool ilk = true;
            foreach (OcrWord w in satir.Words)
            {
                Windows.Foundation.Rect r = w.BoundingRect;
                if (ilk)
                {
                    k.Sol = r.X; k.Ust = r.Y; k.Sag = r.X + r.Width; k.Alt = r.Y + r.Height;
                    ilk = false;
                }
                else
                {
                    k.Sol = Math.Min(k.Sol, r.X); k.Ust = Math.Min(k.Ust, r.Y);
                    k.Sag = Math.Max(k.Sag, r.X + r.Width); k.Alt = Math.Max(k.Alt, r.Y + r.Height);
                }
            }
            return !ilk;
        }

        private static bool AsciiDisiHarfVar(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] > 127 && char.IsLetter(s[i])) return true;
            }
            return false;
        }

        private static int DoluKarakter(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++) if (!char.IsWhiteSpace(s[i])) n++;
            return n;
        }

        // Ana dilin sonucunu satır satır yazar. Bir satırda Türkçe'ye özgü harf (ç, ğ, ı, ö, ş, ü...) yoksa
        // o satır büyük olasılıkla İngilizce ya da tekniktir (adres, kod, dosya yolu); orada İngilizce
        // motorun okuduğu hali daha isabetli olduğu için o kullanılır.
        private static string Birlestir(OcrResult ana, OcrResult ingilizce)
        {
            if (ana == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (OcrLine satir in ana.Lines)
            {
                string t = (satir.Text ?? "").Trim();
                if (t.Length == 0) continue;

                if (ingilizce != null && !AsciiDisiHarfVar(t))
                {
                    string e = IngilizceKarsiligi(satir, ingilizce);
                    if (e != null) t = e;
                }

                if (sb.Length > 0) sb.Append("\r\n");
                sb.Append(t);
            }
            return sb.ToString();
        }

        private static string IngilizceKarsiligi(OcrLine satir, OcrResult ingilizce)
        {
            Kutu a;
            if (!KutuBul(satir, out a)) return null;
            double aYukseklik = a.Alt - a.Ust;

            // Aynı hizadaki İngilizce satır(lar)ı topla.
            List<KeyValuePair<double, string>> parcalar = new List<KeyValuePair<double, string>>();
            Kutu birlesim = new Kutu();
            bool ilk = true;
            foreach (OcrLine es in ingilizce.Lines)
            {
                Kutu b;
                if (!KutuBul(es, out b)) continue;
                double dikey = Math.Min(a.Alt, b.Alt) - Math.Max(a.Ust, b.Ust);
                double kisa = Math.Min(aYukseklik, b.Alt - b.Ust);
                if (kisa <= 0 || dikey < 0.6 * kisa) continue;
                double orta = (b.Sol + b.Sag) / 2;
                if (orta < a.Sol || orta > a.Sag) continue;

                string metin = (es.Text ?? "").Trim();
                if (metin.Length == 0) continue;
                parcalar.Add(new KeyValuePair<double, string>(b.Sol, metin));
                if (ilk) { birlesim = b; ilk = false; }
                else
                {
                    birlesim.Sol = Math.Min(birlesim.Sol, b.Sol); birlesim.Sag = Math.Max(birlesim.Sag, b.Sag);
                    birlesim.Ust = Math.Min(birlesim.Ust, b.Ust); birlesim.Alt = Math.Max(birlesim.Alt, b.Alt);
                }
            }
            if (ilk) return null;

            // İki motor aynı yazı parçasını görmüş olmalı (yatayda büyük oranda örtüşme).
            double kesisim = Math.Min(a.Sag, birlesim.Sag) - Math.Max(a.Sol, birlesim.Sol);
            double toplam = Math.Max(a.Sag, birlesim.Sag) - Math.Min(a.Sol, birlesim.Sol);
            if (toplam <= 0 || kesisim < 0.85 * toplam) return null;

            parcalar.Sort(delegate(KeyValuePair<double, string> x, KeyValuePair<double, string> y) { return x.Key.CompareTo(y.Key); });
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<double, string> p in parcalar)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(p.Value);
            }
            string sonuc = sb.ToString();
            if (AsciiDisiHarfVar(sonuc)) return null; // İngilizce motor da emin değil (ø gibi harfler): ana dili koru

            // İngilizce motor satırın bir kısmını atladıysa (belirgin biçimde kısaysa) ana dili koru.
            if (DoluKarakter(sonuc) * 10 < DoluKarakter(satir.Text ?? "") * 9) return null;
            return sonuc;
        }
    }
}
