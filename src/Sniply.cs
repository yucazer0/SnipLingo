// Sniply
// İki kısayol, tek program:
//   Kopyala: kısayola bas -> ekranda bir alan seç -> o alandaki yazı sessizce panoya kopyalanır (internet gerekmez).
//   Çevir:   kısayola bas -> alan seç -> yazı Türkçeye (Türkçeyse İngilizceye) çevrilip seçilen alanın tam üstünde bir kutuda gösterilir
//            (okunan yazı çeviri için Google'ın çeviri hizmetine gönderilir; internet gerekir).
// Yazıyı Windows'un kendi OCR motoru okur. Hiçbir şey kurulmaz.
//
// Akış: exe açılır -> tuş seçme penceresi -> Uygula -> Başlat -> pencere kapanır, araç simge alanında bekler.
// Simgeye sağ tık -> Kapat.
//
// Güncelleme: açılışta ve 6 saatte bir GitHub'daki son sürüme bakılır; daha yenisi varsa "Güncelle" seçeneği
// çıkar. Tıklanınca yeni exe indirilir, doğrulanır, eskisinin yerine konur ve program yeniden başlar.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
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

[assembly: System.Reflection.AssemblyTitle("Sniply")]
[assembly: System.Reflection.AssemblyProduct("Sniply")]
[assembly: System.Reflection.AssemblyVersion(Sniply.Guncelleme.SURUM + ".0")]
[assembly: System.Reflection.AssemblyFileVersion(Sniply.Guncelleme.SURUM + ".0")]

namespace Sniply
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Arka plan çöp toplayıcısını kapat: fazladan iş parçacığı ve bellek harcamasın.
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.Batch;

            // Sınama kipi: Sniply.exe --dosya resim.png cikti.txt [okuma dili] [hedef dil] [ters dil]
            if (args.Length >= 3 && args[0] == "--dosya")
            {
                return DosyaKipi(args);
            }

            // --sessiz: pencere göstermeden doğrudan simge alanında başla (Windows açılışı için).
            // --guncellendi: program kendini az önce güncelledi; eski kopya kapanana kadar beklenir.
            bool sessiz = false;
            bool guncellendi = false;
            foreach (string a in args)
            {
                if (string.Equals(a, "--sessiz", StringComparison.OrdinalIgnoreCase)) sessiz = true;
                if (string.Equals(a, "--guncellendi", StringComparison.OrdinalIgnoreCase)) guncellendi = true;
            }

            bool ilk = false;
            Mutex tekOrnek = null;
            for (int n = 0; n < (guncellendi ? 100 : 1) && !ilk; n++)
            {
                if (n > 0) Thread.Sleep(100); // güncellemeden sonra: eski kopyanın kapanması en çok 10 sn beklenir
                tekOrnek = new Mutex(true, "SnipLingo_TekOrnek_7C1E", out ilk);
                if (!ilk) { tekOrnek.Dispose(); tekOrnek = null; }
            }
            if (ilk) Guncelleme.Temizle(); // önceki güncellemeden kalan eski dosya varsa sil

            using (tekOrnek)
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

                using (AnaPencere ana = new AnaPencere(Ayarlar.Yukle(), sessiz, guncellendi))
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
                    string dil = args.Length >= 4 ? args[3] : "en";
                    string hedef = args.Length >= 5 ? Cevirmen.DilKodu(args[4]) : "tr";
                    string ters = args.Length >= 6 ? Cevirmen.DilKodu(args[5]) : null;
                    string metin;
                    System.Diagnostics.Stopwatch saat = System.Diagnostics.Stopwatch.StartNew();
                    using (Bitmap b = new Bitmap(args[1]))
                    {
                        metin = MetinOkuyucu.Oku(b, dil, true);
                    }
                    long okuma = saat.ElapsedMilliseconds;
                    string kaynakDil = null, ceviri = "";
                    string cevrilenDil = hedef;
                    saat.Restart();
                    if (!string.IsNullOrEmpty(metin)) ceviri = Cevirmen.CevirIkiYonlu(metin, hedef, ters, out kaynakDil, out cevrilenDil);
                    long cevirme = saat.ElapsedMilliseconds;
                    File.WriteAllText(args[2],
                        "KAYNAK (okuma " + okuma + " ms):\r\n" + metin + "\r\n\r\nCEVIRI (" + kaynakDil + " -> " + cevrilenDil +
                        ", " + cevirme + " ms):\r\n" + ceviri.Replace("\n", "\r\n") + "\r\n",
                        new UTF8Encoding(false));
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
        public const int WM_FARE_KISAYOL = 0x8001; // WM_APP + 1; wParam = kısayol sırası (0: kopyala, 1: çevir)
        public const int ADET = 2;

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
        private static readonly int[] dugmeler = new int[ADET];  // 0 = o sıradaki kısayol fare tuşu değil
        private static readonly uint[] modlar = new uint[ADET];
        private static int yutulacak; // basması yutulan düğme; bırakması da yutulur (0 = yok)

        public static bool Etkin; // false iken tuş yutulmaz (alan seçme ekranı açıkken)

        // fareDugmeleri[i] = 0 ise i. kısayol fare tuşu değildir.
        public static bool Kur(int[] fareDugmeleri, uint[] modTuslari, IntPtr hedefPencere)
        {
            Kaldir();
            for (int i = 0; i < ADET; i++)
            {
                dugmeler[i] = fareDugmeleri[i];
                modlar[i] = modTuslari[i] & (Kisayol.MOD_CONTROL | Kisayol.MOD_ALT | Kisayol.MOD_SHIFT | Kisayol.MOD_WIN);
            }
            hedef = hedefPencere;
            yutulacak = 0;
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

        private static uint BasiliModlar()
        {
            uint m = 0;
            if (Basili(0x11)) m |= Kisayol.MOD_CONTROL;
            if (Basili(0x12)) m |= Kisayol.MOD_ALT;
            if (Basili(0x10)) m |= Kisayol.MOD_SHIFT;
            if (Basili(0x5B) || Basili(0x5C)) m |= Kisayol.MOD_WIN;
            return m;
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
                    if (d != 0)
                    {
                        if (basma)
                        {
                            if (Etkin && (dugmeler[0] == d || dugmeler[1] == d))
                            {
                                uint m = BasiliModlar();
                                for (int i = 0; i < ADET; i++)
                                {
                                    if (dugmeler[i] == d && modlar[i] == m)
                                    {
                                        yutulacak = d;
                                        Native.PostMessage(hedef, WM_FARE_KISAYOL, (IntPtr)i, IntPtr.Zero);
                                        return (IntPtr)1; // tuşu öteki programlara iletme
                                    }
                                }
                            }
                        }
                        else if (yutulacak == d)
                        {
                            yutulacak = 0;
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
        public string Kisayol = "Ctrl+Shift+X";  // yazıyı kopyalama kısayolu
        public string Ceviri = "Ctrl+Shift+Y";   // çeviri kısayolu
        public string Dil = "otomatik";          // kopyalarken yazıyı okuyan motor
        public string CeviriDil = "en";          // çevrilecek yazıyı okuyan motor (kurulu bir okuma dili)
        public string Hedef = "tr";              // çevirinin yapılacağı dil
        public string Ters = "en";               // seçilen yazı zaten hedef dildeyse (Türkçe) çevrileceği dil
        public string Kutu = "ustunde";          // çeviri kutusunun yeri: ustunde (seçimi örter) ya da altinda

        public bool KutuUstunde { get { return Kutu != "altinda"; } }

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
                        else if (ad == "ceviri") a.Ceviri = deger;
                        else if (ad == "dil") a.Dil = deger;
                        else if (ad == "ceviridil") a.CeviriDil = deger;
                        else if (ad == "hedef") a.Hedef = Cevirmen.DilKodu(deger);
                        else if (ad == "ters") a.Ters = Cevirmen.DilKodu(deger);
                        else if (ad == "kutu") a.Kutu = deger.ToLowerInvariant() == "altinda" ? "altinda" : "ustunde";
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
                    "; Sniply ayarlari\r\n" +
                    "; Kisayollari ve cevrilecek yazinin dilini buradan degil, Sniply.exe'yi acarak degistir.\r\n" +
                    "; kisayol = yaziyi kopyalar, ceviri = yaziyi cevirir\r\n" +
                    "kisayol=" + Kisayol + "\r\n" +
                    "ceviri=" + Ceviri + "\r\n" +
                    ";\r\n" +
                    "; dil: kopyalarken yaziyi okuyan motor.  otomatik   tr   en\r\n" +
                    "dil=" + Dil + "\r\n" +
                    ";\r\n" +
                    "; ceviridil: cevrilecek yaziyi okuyan motor (Windows'ta kurulu bir okuma dili: en, ru, ja ...)\r\n" +
                    "ceviridil=" + CeviriDil + "\r\n" +
                    ";\r\n" +
                    "; hedef: cevirinin yapilacagi dil.  tr = Turkce   en = Ingilizce   de = Almanca ...\r\n" +
                    "hedef=" + Hedef + "\r\n" +
                    ";\r\n" +
                    "; ters: sectigin yazi zaten hedef dildeyse (Turkce) cevrilecegi dil.  en = Ingilizce\r\n" +
                    "ters=" + Ters + "\r\n" +
                    ";\r\n" +
                    "; kutu: ceviri kutusunun yeri.  ustunde = sectigin alanin tam ustune oturur   altinda = alanin altinda cikar\r\n" +
                    "kutu=" + Kutu + "\r\n",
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

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromRect(ref RECT lprc, uint dwFlags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        // Verilen ekran bölgesinin bulunduğu monitörün ölçeği (1.0 = %100, 1.5 = %150).
        public static double EkranOlcegi(Rectangle r)
        {
            try
            {
                RECT rc = new RECT();
                rc.Left = r.Left; rc.Top = r.Top; rc.Right = r.Right; rc.Bottom = r.Bottom;
                IntPtr monitor = MonitorFromRect(ref rc, 2); // en yakın monitör
                uint x, y;
                if (monitor != IntPtr.Zero && GetDpiForMonitor(monitor, 0, out x, out y) == 0 && x >= 96) return x / 96.0;
            }
            catch { }
            return 1.0;
        }

        // Windows 11'de pencerenin köşelerini yuvarlatır ve çerçeve rengini verir. Eski Windows'ta false döner.
        public static bool KoseleriYuvarla(IntPtr pencere, int cerceveRengi)
        {
            try
            {
                int yuvarlak = 2; // DWMWCP_ROUND
                if (DwmSetWindowAttribute(pencere, 33, ref yuvarlak, 4) != 0) return false;
                DwmSetWindowAttribute(pencere, 34, ref cerceveRengi, 4);
                return true;
            }
            catch { return false; }
        }

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr min, IntPtr max);
    }

    // Boşta beklerken kullanılmayan belleği Windows'a geri verir.
    internal static class Bellek
    {
        // Ardışık seçimler için tek seferlik bir boşta kalma süresi.
        // Toplama ve sayfa bırakma ekran seçiminin kritik yolunda çalışmaz.
        private static readonly System.Threading.Timer bekle =
            new System.Threading.Timer(Temizle, null, Timeout.Infinite, Timeout.Infinite);
        private static int sonTemizlik;
        private static int calisiyor;

        public static void Bosalt()
        {
            bekle.Change(4000, Timeout.Infinite);
        }

        private static void Temizle(object durum)
        {
            if (Interlocked.Exchange(ref calisiyor, 1) != 0) return;
            try
            {
                int simdi = Environment.TickCount;
                if (sonTemizlik != 0 && unchecked((uint)(simdi - sonTemizlik)) < 15000 &&
                    GC.GetTotalMemory(false) < 16 * 1024 * 1024) return;
                sonTemizlik = simdi;
                if (GC.GetTotalMemory(false) >= 2 * 1024 * 1024)
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced);
                Native.SetProcessWorkingSetSize(Native.GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
            }
            finally { Interlocked.Exchange(ref calisiyor, 0); }
        }
    }

    // ------------------------------------------------------------------ Arka planda bekleyen görünmez pencere

    internal sealed class AnaPencere : Form
    {
        public static readonly uint WM_GOSTER = Native.RegisterWindowMessage("SnipLingo_AyarlariGoster_7C1E");
        public const string GIZLI_BASLIK = "SnipLingo_GizliPencere_7C1E"; // ikinci kopya bu adla bizi bulur

        private const int WM_HOTKEY = 0x0312;
        private const int DENEME_ID = 9; // bir kısayol denenirken kullanılan geçici numara (asılları 1 ve 2)
        private const string ACILIS_ANAHTARI = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ACILIS_ADI = "SnipLingo"; // Eski kurulumlarla tek başlangıç kaydı paylaşılır.

        private readonly Ayarlar ayarlar;
        private readonly Icon ikon;
        private NotifyIcon tepsi;
        private MenuItem acilisOgesi;
        private AyarPenceresi ayarPenceresi;
        private bool mesgul;
        private bool etkin;                              // kısayollar şu an çalışıyor mu
        private readonly bool[] kayitli = new bool[2];   // klavye kısayolu Windows'a kayıtlı mı (0: kopyala, 1: çevir)
        private bool fareKisayolu;
        private bool basladi;
        private bool kapaniyor;
        private SonucKutusu kutu;                    // ekrandaki çeviri kutusu (yoksa null)
        private System.Windows.Forms.Timer bekleme;  // çeviri gecikirse "Çevriliyor" kutusunu açar
        private Rectangle bekleyenYer;
        private int sira;                            // her seçimde artar; eski sonuçlar gösterilmez

        // güncelleme
        private const int ILK_DENETIM = 3000;                 // ms: açılıştan sonra ilk denetim
        private const int DENETIM_ARASI = 6 * 60 * 60 * 1000; // ms: sonraki denetimler (6 saat)
        private System.Windows.Forms.Timer denetimSaati;
        private MenuItem guncelleOgesi;
        private Icon ikonYeni;                       // noktalı simge (yeni sürüm varken gösterilir)
        private bool balonAyar;                      // ekrandaki bildirime tıklanınca ayar penceresi açılsın mı
        private Guncelleme.Bilgi yeniSurum;          // yayınlanmış daha yeni sürüm (yoksa null)
        private bool denetleniyor;
        private bool elleDenetim;                    // süren denetimi kullanıcı mı başlattı
        private bool guncelleniyor;
        private bool guncelBulundu;                  // son denetimde "güncel" çıktı
        private DateTime sonDenetim = DateTime.MinValue;
        private string bildirilen;                   // bildirimi gösterilmiş sürüm (aynısı yeniden bildirilmez)

        public AnaPencere(Ayarlar a, bool sessiz, bool guncellendi)
        {
            ayarlar = a;
            Text = GIZLI_BASLIK;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            IntPtr h = Handle; // pencere tutamacını oluştur (bu pencere hiç gösterilmez)
            ikon = IkonUret(false);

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

            if (guncellendi)
            {
                string yazi = "Sniply güncellendi. Yeni sürüm: " + Guncelleme.SURUM;
                if (ayarPenceresi != null) ayarPenceresi.BilgiYaz(yazi);
                else if (tepsi != null) Bildir(yazi, false);
            }

            denetimSaati = new System.Windows.Forms.Timer();
            denetimSaati.Interval = ILK_DENETIM;
            denetimSaati.Tick += delegate
            {
                denetimSaati.Interval = DENETIM_ARASI;
                Guncelleme.Temizle();
                GuncellemeDenetle(false);
            };
            denetimSaati.Start();
        }

        // ---- güncelleme

        // Ayar penceresinin sol altındaki satır.
        public string SurumSatiri()
        {
            if (guncelleniyor) return "Güncelleniyor...";
            if (denetleniyor && elleDenetim) return "Denetleniyor...";
            if (yeniSurum != null) return "Yeni sürüm " + yeniSurum.Yazi + ": Güncelle";
            return guncelBulundu ? "Sürüm " + Guncelleme.SURUM + " (güncel)" : "Sürüm " + Guncelleme.SURUM;
        }

        // Satıra tıklandı: yeni sürüm varsa güncelle, yoksa şimdi denetle.
        public void SurumTiklandi()
        {
            if (yeniSurum != null) Guncelle();
            else GuncellemeDenetle(true);
        }

        private void SurumuYenile()
        {
            if (ayarPenceresi != null) ayarPenceresi.SurumuYaz();
        }

        // Yeni sürüm varken simgeye nokta koyar ve üstüne gelince çıkan yazıyı değiştirir.
        // (Windows bildirimleri kapalı ya da "Rahatsız etmeyin" açık olsa da görünen kalıcı işaret.)
        private void TepsiyiYenile()
        {
            if (tepsi == null) return;
            if (yeniSurum != null && ikonYeni == null) ikonYeni = IkonUret(true);
            tepsi.Icon = yeniSurum != null ? ikonYeni : ikon;
            tepsi.Text = TepsiYazisi();
        }

        private void GuncellemeDenetle(bool elle)
        {
            if (kapaniyor || guncelleniyor) return;
            if (denetleniyor)
            {
                if (elle) { elleDenetim = true; SurumuYenile(); }
                return;
            }
            denetleniyor = true;
            elleDenetim = elle;
            SurumuYenile();
            Thread t = new Thread(delegate()
            {
                Guncelleme.Bilgi b = null;
                Exception hata = null;
                try { b = Guncelleme.Denetle(); }
                catch (Exception ex) { hata = ex; }
                try { BeginInvoke(new MethodInvoker(delegate { DenetimBitti(b, hata); })); }
                catch { } // program bu arada kapandı
            });
            t.IsBackground = true;
            t.Start();
        }

        private void DenetimBitti(Guncelleme.Bilgi b, Exception hata)
        {
            bool elle = elleDenetim;
            denetleniyor = false;
            elleDenetim = false;
            if (kapaniyor) return;

            if (hata == null)
            {
                sonDenetim = DateTime.UtcNow;
                yeniSurum = b;
                guncelBulundu = b == null;
                TepsiyiYenile();
            }
            SurumuYenile();

            if (hata != null)
            {
                // Kendiliğinden yapılan denetimde sessiz kal (internet olmayabilir); kullanıcı istediyse söyle.
                if (elle && ayarPenceresi != null)
                {
                    ayarPenceresi.HataYaz("Güncelleme denetlenemedi. İnternet bağlantını denetleyip yeniden dene.");
                }
            }
            else if (b != null && !elle && ayarPenceresi == null && tepsi != null && bildirilen != b.Yazi)
            {
                bildirilen = b.Yazi;
                Bildir("Yeni sürüm hazır: " + b.Yazi + ". Güncellemek için bu bildirime tıkla ya da simgeye sağ tıklayıp Güncelle'yi seç.", true);
            }
            if (!mesgul && kutu == null) Bellek.Bosalt();
        }

        // Bildirim ekrandayken Windows simgeye yapılan ilk tıklamayı da "bildirime tıklandı" diye iletiyor (menü
        // açılmıyor). Bu yüzden bildirime tıklama güncellemeyi başlatmaz (yanlışlıkla güncelleme olmasın);
        // yalnızca ayar penceresini açar, orada "Güncelle" bağlantısı görünür.
        private void Bildir(string yazi, bool tiklaAyar)
        {
            if (tepsi == null) return;
            balonAyar = tiklaAyar;
            tepsi.ShowBalloonTip(10000, "Sniply", yazi, ToolTipIcon.Info);
        }

        private void Guncelle()
        {
            if (guncelleniyor || kapaniyor || yeniSurum == null) return;
            guncelleniyor = true;
            SurumuYenile();
            Guncelleme.Bilgi b = yeniSurum;
            Thread t = new Thread(delegate()
            {
                string yol = null;
                Exception hata = null;
                try { yol = Guncelleme.Indir(b); }
                catch (Exception ex) { hata = ex; }
                try { BeginInvoke(new MethodInvoker(delegate { IndirmeBitti(yol, hata); })); }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void IndirmeBitti(string yol, Exception hata)
        {
            if (kapaniyor) return;
            if (hata == null)
            {
                try
                {
                    Guncelleme.Degistir(yol);
                    try
                    {
                        // Araç çalışır durumdaysa yenisi de sessizce simge alanında başlasın; değilse ayar penceresiyle.
                        System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(
                            Application.ExecutablePath, basladi ? "--sessiz --guncellendi" : "--guncellendi");
                        psi.UseShellExecute = false;
                        psi.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                        using (System.Diagnostics.Process.Start(psi)) { }
                    }
                    catch
                    {
                        Guncelleme.GeriAl();
                        throw;
                    }
                    Kapat(); // yeni kopya bu kopyanın kapanmasını bekliyor
                    return;
                }
                catch (Exception ex) { hata = ex; }
            }

            guncelleniyor = false;
            SurumuYenile();
            Gunluk.Yaz(hata);
            MessageBox.Show(Guncelleme.HataYazisi(hata), "Sniply", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        protected override void SetVisibleCore(bool value)
        {
            base.SetVisibleCore(false);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY || m.Msg == FareKancasi.WM_FARE_KISAYOL)
            {
                // Klavye kısayolunda wParam 1 (kopyala) ya da 2 (çevir); fare kısayolunda 0 ya da 1.
                long w = m.WParam.ToInt64();
                int no = m.Msg == WM_HOTKEY ? (int)w - 1 : (int)w;
                if ((no == KOPYALA || no == CEVIR) && ayarPenceresi == null)
                {
                    bool cevir = no == CEVIR;
                    BeginInvoke(new MethodInvoker(delegate { Yakala(cevir); }));
                }
                return;
            }
            if (WM_GOSTER != 0 && (uint)m.Msg == WM_GOSTER)
            {
                // exe ikinci kez açıldı: ayar penceresini göster
                BeginInvoke(new MethodInvoker(delegate { KutuyuKapat(); AyarlariGoster(null); }));
                return;
            }
            base.WndProc(ref m);
        }

        // ---- kısayollar (0: yazıyı kopyala, 1: çevir)

        public const int KOPYALA = 0;
        public const int CEVIR = 1;
        private static readonly string[] KISAYOL_ADI = { "Kopyalama kısayolu", "Çeviri kısayolu" };

        public string GecerliKisayol(int no) { return no == KOPYALA ? ayarlar.Kisayol : ayarlar.Ceviri; }
        public string CeviriDili { get { return ayarlar.CeviriDil; } }
        public string HedefDil { get { return ayarlar.Hedef; } }
        public string TersDil { get { return ayarlar.Ters; } }

        // Kısayollar şu an kullanılabilir mi diye dener (kalıcı kayıt yapmaz). Uygunsa null döner.
        public string KisayollariDene(string[] yazilar)
        {
            Tus[] t = new Tus[2];
            for (int i = 0; i < 2; i++)
            {
                if (!Kisayol.Coz(yazilar[i], out t[i])) return KISAYOL_ADI[i] + ": geçerli bir tuş seç.";
            }
            if (Kisayol.Sakla(t[0]) == Kisayol.Sakla(t[1])) return "İki kısayol aynı olamaz. Birini değiştir.";
            if (etkin) return null; // zaten bizde kayıtlıysa sorun yok
            for (int i = 0; i < 2; i++)
            {
                if (t[i].Fare != 0) continue; // fare tuşları başka programla çakışmaz
                if (!Native.RegisterHotKey(Handle, DENEME_ID, t[i].Mod | Kisayol.MOD_NOREPEAT, (uint)t[i].Vk))
                    return KISAYOL_ADI[i] + ": " + CakismaMesaji(t[i]);
                Native.UnregisterHotKey(Handle, DENEME_ID);
            }
            return null;
        }

        public bool AyarlariKaydet(string[] yazilar, string ceviriDil)
        {
            string e0 = ayarlar.Kisayol, e1 = ayarlar.Ceviri, e2 = ayarlar.CeviriDil;
            ayarlar.Kisayol = yazilar[0];
            ayarlar.Ceviri = yazilar[1];
            if (!string.IsNullOrEmpty(ceviriDil)) ayarlar.CeviriDil = ceviriDil;
            if (!ayarlar.Kaydet())
            {
                ayarlar.Kisayol = e0; ayarlar.Ceviri = e1; ayarlar.CeviriDil = e2;
                return false;
            }
            if (tepsi != null) tepsi.Text = TepsiYazisi();
            return true;
        }

        private string TepsiYazisi()
        {
            string s = yeniSurum != null
                ? "Sniply: yeni sürüm " + yeniSurum.Yazi + " hazır (sağ tık: Güncelle)"
                : "Sniply (kopyala: " + Kisayol.Goster(ayarlar.Kisayol) + ", çevir: " + Kisayol.Goster(ayarlar.Ceviri) + ")";
            return s.Length > 63 ? s.Substring(0, 63) : s; // Windows sınırı
        }

        private string Etkinlestir()
        {
            if (etkin) return null;
            Tus[] t = new Tus[2];
            for (int i = 0; i < 2; i++)
            {
                if (!Kisayol.Coz(GecerliKisayol(i), out t[i]))
                    return KISAYOL_ADI[i] + " geçersiz. Kutuya tıklayıp yeni bir tuş seç, sonra Uygula'ya bas.";
            }
            if (Kisayol.Sakla(t[0]) == Kisayol.Sakla(t[1])) return "İki kısayol aynı olamaz. Birini değiştir, sonra Uygula'ya bas.";

            int[] fare = new int[2];
            uint[] mod = new uint[2];
            bool fareVar = false;
            for (int i = 0; i < 2; i++)
            {
                if (t[i].Fare != 0)
                {
                    fare[i] = t[i].Fare;
                    mod[i] = t[i].Mod;
                    fareVar = true;
                    continue;
                }
                if (!Native.RegisterHotKey(Handle, i + 1, t[i].Mod | Kisayol.MOD_NOREPEAT, (uint)t[i].Vk))
                {
                    KlavyeyiBirak();
                    return KISAYOL_ADI[i] + ": " + CakismaMesaji(t[i]);
                }
                kayitli[i] = true;
            }
            // Fare izleyicisi yalnızca kısayollardan biri fare tuşuysa kurulur.
            if (fareVar && !FareKancasi.Kur(fare, mod, Handle))
            {
                KlavyeyiBirak();
                return "Fare tuşu izlenemedi. Başka bir kısayol seç.";
            }
            fareKisayolu = fareVar;
            etkin = true;
            return null;
        }

        private void KlavyeyiBirak()
        {
            for (int i = 0; i < 2; i++)
            {
                if (kayitli[i])
                {
                    Native.UnregisterHotKey(Handle, i + 1);
                    kayitli[i] = false;
                }
            }
        }

        private void Devredisi()
        {
            if (!etkin) return;
            KlavyeyiBirak();
            if (fareKisayolu) FareKancasi.Kaldir();
            fareKisayolu = false;
            etkin = false;
        }

        private static string CakismaMesaji(Tus t)
        {
            if (t.Vk == Keys.PrintScreen && t.Mod == 0)
                return "PrintScreen şu an Windows'un ekran alıntısı aracına bağlı. Windows Ayarlar > Erişilebilirlik > Klavye bölümünden Print Screen seçeneğini kapatırsan burada kullanabilirsin.";
            return Kisayol.Goster(t) + " şu an başka bir program tarafından kullanılıyor ya da Windows'a ayrılmış. Başka bir kısayol seç.";
        }

        // ---- başlatma / ayar penceresi

        // Kısayolu etkinleştirir ve simge alanına yerleşir. Sorun yoksa null döner.
        public string Baslat(bool? acilis = null)
        {
            string hata = Etkinlestir();
            if (hata != null) return hata;
            if (acilis.HasValue && !AcilisiKaydet(acilis.Value))
            {
                Devredisi();
                return "Windows başlangıç ayarı kaydedilemedi. İzinleri kontrol edip yeniden dene.";
            }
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

            // Pencere açılmışken sürüm bilgisi bayatsa tazele (ilk denetimi açılıştaki saat yapar).
            if (denetimSaati != null && yeniSurum == null && (DateTime.UtcNow - sonDenetim).TotalMinutes > 30)
            {
                GuncellemeDenetle(false);
            }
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
                MessageBox.Show(hata, "Sniply", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            BeginInvoke(new MethodInvoker(Bellek.Bosalt));
        }

        // ---- simge alanı

        private void TepsiKur()
        {
            ContextMenu menu = new ContextMenu();
            guncelleOgesi = new MenuItem("Güncelle", delegate { Guncelle(); });
            guncelleOgesi.Visible = false; // yalnızca yeni sürüm varken görünür
            menu.MenuItems.Add(guncelleOgesi);
            MenuItem ayar = new MenuItem("Ayarlar", delegate { AyarlariGoster(null); });
            ayar.DefaultItem = true;
            menu.MenuItems.Add(ayar);
            acilisOgesi = new MenuItem("Windows açılışında başlat", AcilisDegistir);
            menu.MenuItems.Add(acilisOgesi);
            menu.MenuItems.Add("-");
            menu.MenuItems.Add(new MenuItem("Kapat", delegate { Kapat(); }));
            menu.Popup += delegate
            {
                acilisOgesi.Checked = AcilistaVar();
                guncelleOgesi.Visible = yeniSurum != null;
                guncelleOgesi.Enabled = !guncelleniyor;
                if (yeniSurum != null) guncelleOgesi.Text = guncelleniyor ? "Güncelleniyor..." : "Güncelle (yeni sürüm " + yeniSurum.Yazi + ")";
            };

            tepsi = new NotifyIcon();
            tepsi.Icon = ikon;
            tepsi.Text = TepsiYazisi();
            tepsi.ContextMenu = menu;
            tepsi.BalloonTipClicked += delegate { if (balonAyar) { balonAyar = false; AyarlariGoster(null); } };
            tepsi.DoubleClick += delegate { AyarlariGoster(null); };
            tepsi.Visible = true;
            TepsiyiYenile();
        }

        public static bool AcilistaVar()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(ACILIS_ANAHTARI))
                    return k != null && k.GetValue(ACILIS_ADI) != null;
            }
            catch (Exception ex) { Gunluk.Yaz(ex); return false; }
        }

        private static bool AcilisiKaydet(bool etkinlestir)
        {
            try
            {
                string komut = "\"" + Application.ExecutablePath + "\" --sessiz";
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(ACILIS_ANAHTARI))
                {
                    object kayit = k == null ? null : k.GetValue(ACILIS_ADI);
                    if (etkinlestir ? komut.Equals(kayit) : kayit == null) return true;
                }
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(ACILIS_ANAHTARI))
                {
                    if (etkinlestir) k.SetValue(ACILIS_ADI, komut);
                    else k.DeleteValue(ACILIS_ADI, false);
                }
                return true;
            }
            catch (Exception ex) { Gunluk.Yaz(ex); return false; }
        }

        private void AcilisDegistir(object sender, EventArgs e)
        {
            bool secim = !AcilistaVar();
            if (!AcilisiKaydet(secim))
            {
                MessageBox.Show("Windows başlangıç ayarı kaydedilemedi.", "Sniply", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (ayarPenceresi != null) ayarPenceresi.AcilisiGoster(secim);
        }

        private void Kapat()
        {
            if (kapaniyor) return;
            kapaniyor = true;
            if (bekleme != null) bekleme.Stop();
            if (denetimSaati != null) denetimSaati.Stop();
            KutuyuKapat();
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
                if (bekleme != null) bekleme.Dispose();
                if (denetimSaati != null) denetimSaati.Dispose();
                if (ikonYeni != null) ikonYeni.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---- yakalama

        // cevir = false: yazıyı panoya kopyala.  cevir = true: yazıyı çevirip kutuda göster.
        private void Yakala(bool cevir)
        {
            if (mesgul || ayarPenceresi != null) return;
            mesgul = true;
            sira++;                       // önceki çeviri hâlâ yoldaysa artık gösterilmesin
            if (bekleme != null) bekleme.Stop();
            KutuyuKapat();
            FareKancasi.Etkin = false;    // alan seçerken fare tuşları yutulmasın
            if (cevir) Cevirmen.Isit(ayarlar.Hedef); // alan seçilirken çeviri bağlantısı hazırlansın

            Bitmap ekran = null;
            Bitmap kirpik = null;
            Rectangle yer = Rectangle.Empty; // seçimin ekrandaki yeri (kutu oraya konur)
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
                        yer = new Rectangle(secim.X + sanal.X, secim.Y + sanal.Y, secim.Width, secim.Height);
                    }
                }
            }
            catch (Exception ex) { Gunluk.Yaz(ex); }
            finally
            {
                if (ekran != null) ekran.Dispose();
                mesgul = false;
                if (fareKisayolu && etkin)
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

            // Seçim ekranı çoktan kapandı; yazıyı ayrı bir iş parçacığında oku ve çevir, bitince kutuyu aç.
            if (!cevir)
            {
                KopyalaBasla(kirpik);
                return;
            }

            Bitmap resim = kirpik;
            string dil = MetinOkuyucu.CeviriOkumaDili(ayarlar.CeviriDil);
            string hedef = ayarlar.Hedef;
            string ters = ayarlar.Ters;
            int no = sira;
            Rectangle kutuYeri = yer;
            Thread isci = new Thread(delegate()
            {
                string kaynak = null, yazi = null, altYazi = null;
                bool hata = false;
                try { kaynak = MetinOkuyucu.Oku(resim, dil, true); }
                catch (Exception ex)
                {
                    Gunluk.Yaz(ex);
                    hata = true;
                    yazi = "Yazı okunamadı (ayrıntısı hata.log dosyasında).";
                }
                finally { resim.Dispose(); }

                if (!hata)
                {
                    if (string.IsNullOrEmpty(kaynak))
                    {
                        hata = true;
                        yazi = "Bu alanda yazı bulunamadı.";
                    }
                    else
                    {
                        try
                        {
                            string kaynakDil, cevrilenDil;
                            yazi = Cevirmen.CevirIkiYonlu(kaynak, hedef, ters, out kaynakDil, out cevrilenDil);
                            if (!string.IsNullOrEmpty(kaynakDil))
                                altYazi = kaynakDil.ToUpperInvariant() + " → " + cevrilenDil.ToUpperInvariant();
                        }
                        catch (WebException ex)
                        {
                            hata = true;
                            yazi = Cevirmen.HataYazisi(ex);
                        }
                        catch (Exception ex)
                        {
                            Gunluk.Yaz(ex);
                            hata = true;
                            yazi = "Çeviri yapılamadı: çeviri hizmetinden beklenmeyen bir yanıt geldi.";
                        }
                    }
                }

                string gosterilecek = yazi;
                string alt = altYazi;
                bool hataMi = hata;
                try { BeginInvoke(new MethodInvoker(delegate { SonucuGoster(no, gosterilecek, hataMi, kutuYeri, alt); })); }
                catch { }
            });
            isci.IsBackground = true;
            isci.SetApartmentState(ApartmentState.MTA);
            isci.Start();

            // İnternet yavaşsa ekran boş kalmasın: çeviri kısa sürede gelmezse "Çevriliyor" kutusu çıkar.
            bekleyenYer = yer;
            if (bekleme == null)
            {
                bekleme = new System.Windows.Forms.Timer();
                bekleme.Interval = 400;
                bekleme.Tick += BeklemeDoldu;
            }
            bekleme.Start();
        }

        // Kopyalama: yazıyı ayrı bir iş parçacığında oku, bitince sessizce panoya koy.
        private void KopyalaBasla(Bitmap resim)
        {
            string dil = ayarlar.Dil;
            Thread okuyucu = new Thread(delegate()
            {
                string metin = null;
                try { metin = MetinOkuyucu.Oku(resim, dil, false); }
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

        private void BeklemeDoldu(object sender, EventArgs e)
        {
            bekleme.Stop();
            if (kapaniyor || mesgul || kutu != null) return;
            KutuAc("Çevriliyor…", false, true, bekleyenYer, null);
        }

        private void SonucuGoster(int no, string yazi, bool hata, Rectangle yer, string altYazi)
        {
            if (no != sira || kapaniyor) return; // bu arada yeni bir seçim başladı ya da vazgeçildi
            if (bekleme != null) bekleme.Stop();
            KutuyuKapat();
            KutuAc(yazi, hata, false, yer, altYazi);
        }

        private void KutuAc(string yazi, bool hata, bool bekliyor, Rectangle yer, string altYazi)
        {
            try
            {
                SonucKutusu k = new SonucKutusu(yazi, yer, hata, bekliyor, altYazi, ayarlar.KutuUstunde);
                k.FormClosed += KutuKapandi;
                kutu = k;
                k.Goster();
            }
            catch (Exception ex) { Gunluk.Yaz(ex); }
        }

        // Kutuyu kullanıcı kapattı (Esc, kutuya tıklama ya da başka bir yere tıklama).
        private void KutuKapandi(object sender, FormClosedEventArgs e)
        {
            SonucKutusu k = (SonucKutusu)sender;
            if (k != kutu) return;
            kutu = null;
            if (k.Bekliyor) sira++; // "Çevriliyor" kutusu kapatıldı: çeviri gelince gösterilmesin
            if (!kapaniyor) BeginInvoke(new MethodInvoker(Bellek.Bosalt)); // iş bitti: belleği geri ver
        }

        // Kutuyu biz kapatıyoruz (yeni seçim başladı ya da sonuç geldi).
        private void KutuyuKapat()
        {
            if (kutu == null) return;
            SonucKutusu k = kutu;
            kutu = null;
            k.FormClosed -= KutuKapandi;
            try { k.Close(); } catch { }
        }

        // nokta = true: sağ alt köşeye turuncu bir nokta koyar (yeni sürüm var işareti).
        private static Icon IkonUret(bool nokta)
        {
            Icon asil = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (!nokta) return asil;
            using (asil)
            using (Bitmap b = asil.ToBitmap())
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(b.Width / 32f, b.Height / 32f);
                    g.FillEllipse(Brushes.White, 16, 16, 16, 16);
                    using (SolidBrush vurgu = new SolidBrush(Color.FromArgb(255, 137, 0)))
                        g.FillEllipse(vurgu, 18, 18, 12, 12);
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
            BackColor = Tema.Tus;
            FlatAppearance.BorderColor = Color.FromArgb(89, 75, 92);
            FlatAppearance.MouseOverBackColor = Color.FromArgb(74, 53, 71);
            FlatAppearance.MouseDownBackColor = Color.FromArgb(95, 46, 42);
            UseMnemonic = false;
            Cursor = Cursors.Hand;
        }

        public bool Dinliyor { get { return dinliyor; } }

        private void Basla()
        {
            if (dinliyor) return;
            dinliyor = true;
            BackColor = Color.FromArgb(95, 46, 42);
            FlatAppearance.BorderColor = Color.FromArgb(255, 112, 74);
            if (DinlemeDegisti != null) DinlemeDegisti(true);
        }

        public void Bitir()
        {
            if (!dinliyor) return;
            dinliyor = false;
            BackColor = Tema.Tus;
            FlatAppearance.BorderColor = Color.FromArgb(89, 75, 92);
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

    // Dil listelerindeki bir satır.
    internal sealed class DilOgesi
    {
        public readonly string Etiket;
        public readonly string Ad;
        public DilOgesi(string etiket, string ad) { Etiket = etiket; Ad = ad; }
        public override string ToString() { return Ad; }
    }

    internal sealed class AyarPenceresi : Form
    {
        private static readonly Color KIRMIZI = Color.FromArgb(255, 132, 123);
        private static readonly Color YESIL = Color.FromArgb(116, 219, 176);
        private static readonly Color TURUNCU = Color.FromArgb(255, 182, 110);
        private static readonly Color GRI = Color.FromArgb(195, 184, 200);
        private const string DINLEME_YAZISI = "Şimdi tuşa bas...";

        private readonly AnaPencere ana;
        private readonly Icon simge;
        private readonly TusDugmesi[] kutular = new TusDugmesi[2]; // 0: kopyala, 1: çevir
        private readonly ComboBox dilKutusu;
        private readonly Label durum;
        private readonly Button uygulaDugmesi;
        private readonly Button baslatDugmesi;
        private readonly CheckBox acilisKutusu;

        public void AcilisiGoster(bool secim) { acilisKutusu.Checked = secim; }
        private readonly LinkLabel surumBagi;

        private readonly string[] uygulanan = new string[2]; // kayıtlı kısayollar (ayarlar.ini biçiminde); geçersizse null
        private readonly string[] secilen = new string[2];   // kutularda görünen geçerli seçimler; yoksa null
        private string uygulananDil;                         // kayıtlı "çevrilecek yazının dili" (dil etiketi)
        private bool dilDolduruluyor;

        public AyarPenceresi(AnaPencere anaPencere, string hata, Icon ikon)
        {
            ana = anaPencere;
            simge = ikon;

            SuspendLayout();
            List<Control> ogeler = new List<Control>();

            Tema.Pencere(this);
            PictureBox logo = new PictureBox();
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.Bounds = new Rectangle(24, 22, 48, 48);
            logo.Image = simge.ToBitmap();
            logo.Disposed += delegate { logo.Image.Dispose(); };
            ogeler.Add(logo);
            ogeler.Add(Tema.Etiket("Sniply", 84, 16, 19, true));
            ogeler.Add(Tema.Etiket("Ekrandan kopyala ve çevir", 86, 51, 9, false));
            ogeler.Add(Tema.Etiket("KISAYOLLAR", 24, 94, 9, true));
            ogeler.Add(Tema.Etiket("Değiştirmek için tuşa tıkla.", 327, 95, 9, false));

            string hedef = ana.HedefDil;
            for (int i = 0; i < 2; i++)
            {
                int no = i;
                int y = 124 + 74 * i;
                bool kopya = i == AnaPencere.KOPYALA;
                string islem = kopya ? "Yazıyı kopyala" : "Çevir";
                string bilgi = kopya ? "Seçilen metni panoya al" :
                    (hedef == "tr" && ana.TersDil == "en" ? "Yabancı dil → TR   ·   TR → EN" :
                    "Hedef " + hedef.ToUpperInvariant() + "   ·   Ters " + ana.TersDil.ToUpperInvariant());
                Label satir = Tema.Etiket(islem, 75, y + 10, 10.5f, true);
                Label detay = Tema.Etiket(bilgi, 76, y + 35, 9, false);
                satir.BackColor = detay.BackColor = Tema.Kart;
                ogeler.Add(satir);
                ogeler.Add(detay);
                TusDugmesi k = new TusDugmesi();
                k.AccessibleName = islem;
                k.Font = new Font("Segoe UI Semibold", 10F);
                k.Location = new Point(279, y + 12);
                k.Size = new Size(189, 40);
                k.TabIndex = i;
                k.DinlemeDegisti += delegate(bool basladi) { DinlemeDegisti(no, basladi); };
                k.Onizleme += delegate(Keys mods) { OnizlemeGoster(no, mods); };
                k.Secildi += delegate(Keys mods, Keys tus, int fare) { TusSecildi(no, mods, tus, fare); };
                kutular[i] = k;
                ogeler.Add(k);
            }

            Label dilAdi = new Label();
            dilAdi.Text = "Okuma dili";
            dilAdi.AutoSize = true;
            dilAdi.Location = new Point(25, 298);
            ogeler.Add(dilAdi);

            dilKutusu = new DilListesi();
            dilKutusu.DropDownStyle = ComboBoxStyle.DropDownList;
            dilKutusu.Location = new Point(130, 294);
            dilKutusu.Size = new Size(224, 25);
            dilKutusu.TabIndex = 2;
            dilKutusu.SelectedIndexChanged += delegate
            {
                if (dilDolduruluyor) return;
                uygulaDugmesi.Enabled = Degisti();
                OlaganDurum();
            };
            ogeler.Add(dilKutusu);

            LinkLabel rehber = new LinkLabel();
            rehber.Text = "Başka dil ekle";
            rehber.AutoSize = true;
            rehber.Location = new Point(377, 298);
            rehber.TabIndex = 3;
            rehber.LinkClicked += delegate { RehberiAc(); };
            ogeler.Add(rehber);

            acilisKutusu = new CheckBox();
            acilisKutusu.Text = "Windows açılışında başlat";
            acilisKutusu.Location = new Point(28, 343);
            acilisKutusu.AutoSize = true;
            acilisKutusu.TabIndex = 4;
            acilisKutusu.Checked = AnaPencere.AcilistaVar();
            ogeler.Add(acilisKutusu);

            durum = new Label();
            durum.Location = new Point(26, 383);
            durum.Size = new Size(456, 48);
            ogeler.Add(durum);

            surumBagi = new LinkLabel();
            surumBagi.Location = new Point(26, 452);
            surumBagi.Size = new Size(212, 39);
            surumBagi.TextAlign = ContentAlignment.MiddleLeft;
            surumBagi.TabIndex = 7;
            surumBagi.LinkClicked += delegate { ana.SurumTiklandi(); };
            ogeler.Add(surumBagi);

            uygulaDugmesi = new AyarDugmesi();
            uygulaDugmesi.Text = "Uygula";
            uygulaDugmesi.Location = new Point(252, 452);
            uygulaDugmesi.Size = new Size(104, 39);
            uygulaDugmesi.TabIndex = 5;
            uygulaDugmesi.Click += delegate { Uygula(); };
            ogeler.Add(uygulaDugmesi);

            baslatDugmesi = new Button();
            baslatDugmesi.Text = "Başlat";
            baslatDugmesi.Location = new Point(364, 452);
            baslatDugmesi.Size = new Size(104, 39);
            baslatDugmesi.TabIndex = 6;
            baslatDugmesi.Click += delegate { BaslatTiklandi(); };
            ogeler.Add(baslatDugmesi);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(506, 514);
            Font = new Font("Segoe UI", 9F);
            foreach (Control c in ogeler) { Tema.Bicim(c, c.Text == "Başlat"); Controls.Add(c); }

            Text = "Sniply";
            Icon = ikon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            ResumeLayout(false);
            PerformLayout();

            // Kayıtlı ayarları göster.
            for (int i = 0; i < 2; i++)
            {
                Tus t;
                if (Kisayol.Coz(ana.GecerliKisayol(i), out t))
                {
                    uygulanan[i] = Kisayol.Sakla(t);
                    secilen[i] = uygulanan[i];
                }
            }
            if (secilen[0] != null && secilen[0] == secilen[1]) { secilen[1] = null; uygulanan[1] = null; } // ikisi aynı olamaz
            DilleriDoldur(ana.CeviriDili);
            uygulananDil = SeciliDil();
            KutuyuYaz(0);
            KutuyuYaz(1);
            if (hata != null) DurumYaz(hata, KIRMIZI);
            else OlaganDurum();
            uygulaDugmesi.Enabled = false;
            ActiveControl = baslatDugmesi;
            SurumuYaz();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Tema.SatirlariCiz(e.Graphics, ClientSize.Width / 506f);
        }

        // ---- sürüm / güncelleme satırı (sol alt)

        public void SurumuYaz()
        {
            string yazi = ana.SurumSatiri();
            surumBagi.Text = yazi;
            surumBagi.LinkColor = yazi.Contains("Güncelle") ? Tema.Vurgu : GRI;
            // "…" ile biten yazılar bir işin sürdüğünü gösterir; o sırada tıklanamaz.
            bool suruyor = yazi.EndsWith("...", StringComparison.Ordinal);
            surumBagi.LinkArea = suruyor ? new LinkArea(0, 0) : new LinkArea(0, yazi.Length);
            int i = yazi.IndexOf(": Güncelle", StringComparison.Ordinal);
            if (i >= 0) surumBagi.LinkArea = new LinkArea(i + 2, yazi.Length - i - 2); // yalnızca "Güncelle" tıklanır
        }

        public void BilgiYaz(string yazi) { DurumYaz(yazi, YESIL); }

        public void HataYaz(string yazi) { DurumYaz(yazi, KIRMIZI); }

        protected override void WndProc(ref Message m)
        {
            // Alt tuşu tek başına pencere menüsünü açmasın (kısayol seçerken araya girer).
            if (m.Msg == 0x0112 && (m.WParam.ToInt64() & 0xFFF0) == 0xF100) return;
            base.WndProc(ref m);
        }

        // ---- çevrilecek yazının dili

        // Listeyi Windows'ta kurulu okuma dilleriyle doldurur ve verilen dili (yoksa Türkçe olmayan ilk dili) seçer.
        private void DilleriDoldur(string secili)
        {
            dilDolduruluyor = true;
            dilKutusu.Items.Clear();
            foreach (KeyValuePair<string, string> d in MetinOkuyucu.KuruluDiller())
            {
                dilKutusu.Items.Add(new DilOgesi(d.Key, d.Value));
            }
            string s = (secili ?? "").Trim().ToLowerInvariant();
            int sec = -1;
            for (int i = 0; i < dilKutusu.Items.Count && sec < 0; i++)
            {
                string e = ((DilOgesi)dilKutusu.Items[i]).Etiket.ToLowerInvariant();
                if (s.Length > 0 && (e == s || e.StartsWith(s + "-"))) sec = i;
            }
            for (int i = 0; i < dilKutusu.Items.Count && sec < 0; i++)
            {
                if (!((DilOgesi)dilKutusu.Items[i]).Etiket.ToLowerInvariant().StartsWith("tr")) sec = i;
            }
            if (sec < 0 && dilKutusu.Items.Count > 0) sec = 0;
            if (sec >= 0) dilKutusu.SelectedIndex = sec;
            dilDolduruluyor = false;
        }

        private string SeciliDil()
        {
            DilOgesi o = dilKutusu.SelectedItem as DilOgesi;
            return o != null ? o.Etiket : null;
        }

        private void RehberiAc()
        {
            using (DilRehberi r = new DilRehberi(simge))
            {
                r.ShowDialog(this);
            }
            DilleriDoldur(SeciliDil()); // bu arada yeni bir dil kurulduysa listeye gelsin
            uygulaDugmesi.Enabled = Degisti();
        }

        // ---- durum

        private bool Degisti()
        {
            return secilen[0] != uygulanan[0] || secilen[1] != uygulanan[1] || SeciliDil() != uygulananDil;
        }

        private void DurumYaz(string yazi, Color renk)
        {
            durum.ForeColor = renk;
            durum.Text = yazi;
        }

        private void KutuyuYaz(int no)
        {
            kutular[no].Text = secilen[no] != null ? Kisayol.Goster(secilen[no]) : "Tıkla ve tuş seç";
        }

        private void OlaganDurum()
        {
            if (secilen[0] == null || secilen[1] == null)
                DurumYaz("Seçilmemiş kısayol var. Kutuya tıkla, sonra bir tuşa bas.", GRI);
            else if (!Degisti())
                DurumYaz("Kopyalama çevrimdışı çalışır. Çeviri için seçtiğin metin Google’a gönderilir.", GRI);
            else
                DurumYaz("Değişiklik var. Kaydetmek için Uygula'ya bas.", GRI);
        }

        // ---- tuş seçimi

        private void DinlemeDegisti(int no, bool basladi)
        {
            if (basladi)
            {
                kutular[no].Text = DINLEME_YAZISI;
                DurumYaz("Dinliyorum: klavyeden bir tuşa bas ya da fare tuşunu bu kutunun üstünde tıkla. Vazgeçmek için Esc.", GRI);
            }
            else
            {
                KutuyuYaz(no);
                OlaganDurum();
            }
        }

        private void OnizlemeGoster(int no, Keys mods)
        {
            kutular[no].Text = mods == Keys.None ? DINLEME_YAZISI : Kisayol.ModOnizleme(mods);
        }

        private void TusSecildi(int no, Keys mods, Keys tus, int fare)
        {
            Tus t = new Tus();
            t.Mod = Kisayol.ModCevir(mods);
            t.Vk = tus;
            t.Fare = fare;

            string engel = Kisayol.Engel(t);
            string yeni = engel == null ? Kisayol.Sakla(t) : null;
            if (engel == null && yeni == secilen[1 - no])
                engel = Kisayol.Goster(t) + " öbür kısayolda kullanılıyor. Başka bir tuş seç.";
            if (engel != null)
            {
                kutular[no].Text = DINLEME_YAZISI; // dinlemeye devam: başka bir tuş denesin
                DurumYaz(engel, KIRMIZI);
                return;
            }

            secilen[no] = yeni;
            kutular[no].Bitir(); // kutuya seçilen tuşu yazar
            uygulaDugmesi.Enabled = Degisti();

            string uyari = Kisayol.Uyari(t);
            if (uyari != null)
                DurumYaz(uyari + (secilen[no] != uygulanan[no] ? " Yine de istiyorsan Uygula'ya bas." : ""), TURUNCU);
        }

        private bool Uygula()
        {
            if (secilen[0] == null || secilen[1] == null)
            {
                DurumYaz("Önce iki kısayolu da seç: kutuya tıkla, sonra bir tuşa bas.", KIRMIZI);
                return false;
            }
            string hata = ana.KisayollariDene(secilen);
            if (hata != null)
            {
                DurumYaz(hata, KIRMIZI);
                return false;
            }
            if (!ana.AyarlariKaydet(secilen, SeciliDil()))
            {
                DurumYaz("Ayar dosyasına yazılamadı (ayarlar.ini). Klasörün yazılabilir olduğundan emin ol.", KIRMIZI);
                return false;
            }
            uygulanan[0] = secilen[0];
            uygulanan[1] = secilen[1];
            uygulananDil = SeciliDil();
            uygulaDugmesi.Enabled = false;
            DurumYaz("Kaydedildi. Başlat'a basınca araç arka planda çalışmaya başlar.", YESIL);
            return true;
        }

        private void BaslatTiklandi()
        {
            if (secilen[0] == null || secilen[1] == null)
            {
                DurumYaz("Önce iki kısayolu da seç: kutuya tıkla, sonra bir tuşa bas.", KIRMIZI);
                return;
            }
            if (Degisti() && !Uygula()) return; // değişiklik varsa önce kaydet

            string hata = ana.Baslat(acilisKutusu.Checked);
            if (hata != null)
            {
                DurumYaz(hata, KIRMIZI);
                return;
            }
            Close(); // pencere kapanır, araç simge alanında bekler
        }
    }

    // ------------------------------------------------------------------ Dil ekleme rehberi

    // Başka bir dilde yazı okutmak isteyenlere Windows'un yazı tanıma paketini nasıl kuracaklarını anlatır.
    // Program hiçbir şey kurmaz; yalnızca komutu hazırlar, kurulumu kullanıcı kendi yapar.
    internal sealed class DilRehberi : Form
    {
        // Windows'un yazı tanıma paketi bulunan, en çok gerek duyulan diller.
        private static readonly string[][] DILLER =
        {
            new string[] { "Rusça", "ru-RU" },
            new string[] { "Japonca", "ja-JP" },
            new string[] { "Korece", "ko-KR" },
            new string[] { "Çince (Basitleştirilmiş)", "zh-CN" },
            new string[] { "Çince (Geleneksel)", "zh-TW" },
            new string[] { "Arapça", "ar-SA" },
            new string[] { "Almanca", "de-DE" },
            new string[] { "Fransızca", "fr-FR" },
            new string[] { "İspanyolca", "es-ES" },
            new string[] { "İtalyanca", "it-IT" },
            new string[] { "Portekizce (Brezilya)", "pt-BR" },
            new string[] { "Lehçe", "pl-PL" },
            new string[] { "Felemenkçe", "nl-NL" },
            new string[] { "Yunanca", "el-GR" },
            new string[] { "İngilizce (ABD)", "en-US" }
        };

        private readonly ComboBox dilKutusu;
        private readonly TextBox komut;
        private readonly Button kopyala;

        public DilRehberi(Icon ikon)
        {
            SuspendLayout();
            List<Control> ogeler = new List<Control>();

            Label baslik = new Label();
            baslik.Text = "Başka bir dil nasıl eklenir?";
            baslik.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            baslik.AutoSize = true;
            baslik.Location = new Point(18, 14);
            ogeler.Add(baslik);

            Label giris = new Label();
            giris.Text =
                "Sniply yazıyı Windows'un kendi yazı tanıma motoruyla okur. Windows her dil için ayrı, ücretsiz bir paket kullanır. " +
                "Bir dilin paketi kurulu değilse o dildeki yazı doğru okunamaz; çevirisi de yanlış çıkar.\r\n\r\n" +
                "Latin harfli diller (Almanca, Fransızca, İspanyolca gibi) İngilizce paketiyle de okunur ama aksanlı harflerde hata olabilir. " +
                "Rusça, Japonca, Arapça gibi farklı alfabeler için o dilin paketi şarttır.";
            giris.Location = new Point(20, 46);
            giris.Size = new Size(500, 118);
            ogeler.Add(giris);

            StringBuilder kurulu = new StringBuilder();
            foreach (KeyValuePair<string, string> d in MetinOkuyucu.KuruluDiller())
            {
                if (kurulu.Length > 0) kurulu.Append(", ");
                kurulu.Append(d.Value);
            }
            Label kuruluYazi = new Label();
            kuruluYazi.Text = "Şu an kurulu diller: " + (kurulu.Length > 0 ? kurulu.ToString() : "hiçbiri");
            kuruluYazi.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            kuruluYazi.Location = new Point(20, 168);
            kuruluYazi.Size = new Size(500, 34);
            ogeler.Add(kuruluYazi);

            Label adim1 = new Label();
            adim1.Text = "1. Eklemek istediğin dili seç:";
            adim1.AutoSize = true;
            adim1.Location = new Point(20, 211);
            ogeler.Add(adim1);

            dilKutusu = new DilListesi();
            dilKutusu.DropDownStyle = ComboBoxStyle.DropDownList;
            dilKutusu.Location = new Point(196, 207);
            dilKutusu.Size = new Size(200, 23);
            dilKutusu.TabIndex = 0;
            foreach (string[] d in DILLER) dilKutusu.Items.Add(new DilOgesi(d[1], d[0]));
            dilKutusu.SelectedIndexChanged += delegate { KomutuYaz(); };
            ogeler.Add(dilKutusu);

            Label adim2 = new Label();
            adim2.Text = "2. Bu komutu kopyala:";
            adim2.AutoSize = true;
            adim2.Location = new Point(20, 240);
            ogeler.Add(adim2);

            komut = new TextBox();
            komut.Multiline = true;
            komut.ReadOnly = true;
            komut.Font = new Font("Consolas", 9F);
            komut.BackColor = SystemColors.Window;
            komut.Location = new Point(20, 260);
            komut.Size = new Size(500, 40);
            komut.TabIndex = 1;
            ogeler.Add(komut);

            kopyala = new Button();
            kopyala.Text = "Komutu kopyala";
            kopyala.Location = new Point(20, 306);
            kopyala.Size = new Size(130, 28);
            kopyala.TabIndex = 2;
            kopyala.Click += delegate { Kopyala(); };
            ogeler.Add(kopyala);

            Label adimlar = new Label();
            adimlar.Text =
                "3. Başlat düğmesine sağ tıkla; \"Terminal (Yönetici)\" ya da \"Windows PowerShell (Yönetici)\" seç.\r\n" +
                "4. Açılan pencereye Ctrl+V ile yapıştır, Enter'a bas. Bitince \"Online : True\" yazar " +
                "(internet gerekir, yaklaşık bir dakika sürer).\r\n" +
                "5. Sniply’yi kapatıp yeniden aç. Yeni dil \"Okuma dili\" listesinde görünür; oradan seç.\r\n\r\n" +
                "Not: Windows Ayarlar > Zaman ve dil > Dil ve bölge bölümünden dili eklemek de çoğu zaman bu paketi kurar. " +
                "Dil listede görünmezse yukarıdaki komutu kullan.";
            adimlar.Location = new Point(20, 344);
            adimlar.Size = new Size(500, 152);
            ogeler.Add(adimlar);

            Button ayarlar = new Button();
            ayarlar.Text = "Windows dil ayarlarını aç";
            ayarlar.Location = new Point(20, 504);
            ayarlar.Size = new Size(170, 28);
            ayarlar.TabIndex = 3;
            ayarlar.Click += delegate
            {
                try { System.Diagnostics.Process.Start("ms-settings:regionlanguage"); }
                catch (Exception ex) { Gunluk.Yaz(ex); }
            };
            ogeler.Add(ayarlar);

            Button kapat = new Button();
            kapat.Text = "Kapat";
            kapat.Location = new Point(432, 504);
            kapat.Size = new Size(88, 28);
            kapat.TabIndex = 4;
            kapat.Click += delegate { Close(); };
            ogeler.Add(kapat);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(540, 546);
            Font = new Font("Segoe UI", 9F);
            foreach (Control c in ogeler) { Tema.Bicim(c, c.Text == "Başlat"); Controls.Add(c); }

            Tema.Pencere(this);
            Text = "Sniply - dil ekleme rehberi";
            Icon = ikon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            CancelButton = kapat;

            ResumeLayout(false);
            PerformLayout();

            dilKutusu.SelectedIndex = 0;
            ActiveControl = dilKutusu;
        }

        // Microsoft'un belgelediği yol: dilin yazı tanıma paketini bulup kurar (yönetici PowerShell'de çalıştırılır).
        private void KomutuYaz()
        {
            DilOgesi d = dilKutusu.SelectedItem as DilOgesi;
            if (d == null) return;
            komut.Text = "Get-WindowsCapability -Online | Where-Object { $_.Name -like 'Language.OCR*" + d.Etiket +
                         "*' } | Add-WindowsCapability -Online";
            kopyala.Text = "Komutu kopyala";
        }

        private void Kopyala()
        {
            try
            {
                Clipboard.SetDataObject(komut.Text, true, 10, 100);
                kopyala.Text = "Kopyalandı";
            }
            catch (Exception ex)
            {
                Gunluk.Yaz(ex);
                kopyala.Text = "Kopyalanamadı";
            }
        }
    }

    // ------------------------------------------------------------------ Alan seçme ekranı

    internal sealed class SecimEkrani : Form
    {
        private const int WM_DPICHANGED = 0x02E0;

        private readonly Bitmap asil;
        private readonly Rectangle sanal;
        private readonly SolidBrush karartma = new SolidBrush(Color.FromArgb(105, 0, 0, 0));
        private readonly Pen cerceve = new Pen(Color.FromArgb(255, 103, 64), 1f);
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
            if (eski == yeni) return;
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
        // Çeviri kısayolunda yazıyı hangi motorla okuyacağımızı verir: seçili dil İngilizce ya da Türkçe ise
        // ikisi birlikte kullanılır (Türkçe yazı da doğru okunsun); başka bir dil seçildiyse yalnızca o.
        public static string CeviriOkumaDili(string ceviriDil)
        {
            string d = (ceviriDil ?? "").Trim().ToLowerInvariant();
            if (d.Length == 0 || d == "en" || d.StartsWith("en-") || d == "tr" || d.StartsWith("tr-")) return "tr+en";
            return d;
        }

        public static string Oku(Bitmap resim, string dil, bool paragraf)
        {
            lock (kilit) { return OkuIc(resim, dil, paragraf); }
        }

        private static string OkuIc(Bitmap resim, string dil, bool paragraf)
        {
            OcrEngine ana, ingilizce;
            MotorlariSec(dil, out ana, out ingilizce);
            if (ana == null) throw new InvalidOperationException("Windows OCR motoru oluşturulamadı (dil paketi yok).");

            // Japonca ve Çincede kelimeler arasında boşluk olmaz; motor ise her harfi ayrı kelime sayar.
            string anaDil = ana.RecognizerLanguage.LanguageTag.ToLowerInvariant();
            bool bosluksuz = anaDil.StartsWith("ja") || anaDil.StartsWith("zh");

            int enBuyuk = (int)OcrEngine.MaxImageDimension;

            // 1. geçiş: olduğu gibi oku ve harflerin ne kadar büyük olduğunu ölç.
            double olcek = OlcekSinirla(resim, 1.0, enBuyuk);
            WSoftwareBitmap hazir = OkumaResmi(resim, olcek);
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
                    WSoftwareBitmap hazir2 = OkumaResmi(resim, yeni);
                    try
                    {
                        OcrResult ikinci = Tani(ana, hazir2);
                        int sayi = KelimeSayisi(ikinci);
                        if (sayi > 0 && sayi * 10 >= KelimeSayisi(sonuc) * 7)
                        {
                            WSoftwareBitmap eski = hazir;
                            hazir = hazir2;
                            hazir2 = eski;
                            sonuc = ikinci;
                        }
                    }
                    finally { hazir2.Dispose(); }
                }

                // Otomatik kipte teknik satırlar (adres, kod, dosya yolu) için İngilizce motora da sor.
                if (ingilizce != null && KelimeSayisi(sonuc) > 0)
                {
                    return Birlestir(sonuc, Tani(ingilizce, hazir), paragraf, bosluksuz);
                }
                return Birlestir(sonuc, null, paragraf, bosluksuz);
            }
            finally { hazir.Dispose(); }
        }

        // Windows'ta kurulu yazı tanıma dilleri: (dil etiketi, görünen ad). Okunamazsa boş liste döner.
        public static List<KeyValuePair<string, string>> KuruluDiller()
        {
            List<KeyValuePair<string, string>> liste = new List<KeyValuePair<string, string>>();
            Thread t = new Thread(delegate()
            {
                try
                {
                    foreach (Windows.Globalization.Language l in OcrEngine.AvailableRecognizerLanguages)
                    {
                        liste.Add(new KeyValuePair<string, string>(l.LanguageTag, l.DisplayName));
                    }
                }
                catch (Exception ex) { Gunluk.Yaz(ex); }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            t.Join();
            return liste;
        }

        // Satırdaki kelimeleri boşluksuz birleştirir (Japonca, Çince). Latin harfli kelimelerle sayılar
        // ("Windows 11" gibi) arasındaki boşluk korunur.
        private static string Bitistir(OcrLine satir)
        {
            StringBuilder sb = new StringBuilder();
            foreach (OcrWord w in satir.Words)
            {
                string k = (w.Text ?? "").Trim();
                if (k.Length == 0) continue;
                if (sb.Length > 0)
                {
                    char once = sb[sb.Length - 1];
                    if (once < 128 && k[0] < 128 && char.IsLetterOrDigit(once) && char.IsLetterOrDigit(k[0])) sb.Append(' ');
                }
                sb.Append(k);
            }
            return sb.ToString();
        }

        // ---- motor seçimi

        private static void MotorlariSec(string dil, out OcrEngine ana, out OcrEngine ingilizce)
        {
            ana = null; ingilizce = null;
            string d = (dil ?? "").Trim().ToLowerInvariant();
            bool otomatik = d.Length == 0 || d == "otomatik" || d == "auto";
            if (d == "tr+en")
            {
                // Çeviri için: yazı Türkçe de olabilir İngilizce de. Türkçe motor ana, İngilizce motor yardımcı.
                ana = DildenMotor("tr");
                otomatik = true;
            }
            else if (!otomatik) ana = DildenMotor(d);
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

        // İki dil motoru aynı piksel tamponunu okuyabilir. Ara GDI görüntüsünü hemen bırak.
        private static WSoftwareBitmap OkumaResmi(Bitmap kaynak, double olcek)
        {
            using (Bitmap b = Hazirla(kaynak, olcek))
            using (DataWriter yazici = new DataWriter())
            {
                int g = b.Width, y = b.Height;
                BitmapData bd = b.LockBits(new Rectangle(0, 0, g, y), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    // Tam ekran seçiminde ikinci bir büyük yönetilen dizi oluşturmadan aktar.
                    int kalan = checked(g * y * 4);
                    byte[] parca = new byte[Math.Min(kalan, 81920)];
                    IntPtr adres = bd.Scan0;
                    while (kalan > 0)
                    {
                        if (kalan < parca.Length) parca = new byte[kalan];
                        Marshal.Copy(adres, parca, 0, parca.Length);
                        yazici.WriteBytes(parca);
                        adres = IntPtr.Add(adres, parca.Length);
                        kalan -= parca.Length;
                    }
                }
                finally { b.UnlockBits(bd); }
                return WSoftwareBitmap.CreateCopyFromBuffer(yazici.DetachBuffer(), WPixelFormat.Bgra8, g, y, WAlphaMode.Premultiplied);
            }
        }

        private static OcrResult Tani(OcrEngine motor, WSoftwareBitmap resim)
        {
            return Bekle(motor.RecognizeAsync(resim));
        }

        // İşlem bitene kadar işlemci harcamadan bekler.
        private static T Bekle<T>(Windows.Foundation.IAsyncOperation<T> islem)
        {
            if (islem.Status == Windows.Foundation.AsyncStatus.Started)
            {
                using (ManualResetEvent bitti = new ManualResetEvent(false))
                {
                    islem.Completed = delegate(Windows.Foundation.IAsyncOperation<T> i, Windows.Foundation.AsyncStatus d)
                    {
                        try { bitti.Set(); } catch (ObjectDisposedException) { }
                    };
                    if (!bitti.WaitOne(60000)) throw new TimeoutException("Yazı tanıma zamanında bitmedi.");
                }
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
        // paragraf = true ise bir cümlenin alt satıra taşan parçaları tek satırda birleştirilir;
        // böylece çeviri cümleyi yarım yarım değil bütün olarak görür.
        // bosluksuz = true ise (Japonca, Çince) harfler arasına boşluk konmaz.
        private static string Birlestir(OcrResult ana, OcrResult ingilizce, bool paragraf, bool bosluksuz)
        {
            if (ana == null) return "";
            List<string> yazilar = new List<string>();
            List<Kutu> kutular = new List<Kutu>();
            List<double> ilkKelime = new List<double>(); // satırın ilk kelimesinin genişliği
            List<int> kelime = new List<int>();          // satırdaki kelime sayısı
            foreach (OcrLine satir in ana.Lines)
            {
                string t = bosluksuz ? Bitistir(satir) : (satir.Text ?? "").Trim();
                if (t.Length == 0) continue;

                if (ingilizce != null && !AsciiDisiHarfVar(t))
                {
                    string e = IngilizceKarsiligi(satir, ingilizce);
                    if (e != null) t = e;
                }

                Kutu k;
                if (!KutuBul(satir, out k)) k = new Kutu();
                double ilk = 0;
                int n = 0;
                foreach (OcrWord w in satir.Words)
                {
                    if (n == 0) ilk = w.BoundingRect.Width;
                    n++;
                }
                yazilar.Add(t);
                kutular.Add(k);
                ilkKelime.Add(ilk);
                kelime.Add(n);
            }

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < yazilar.Count; i++)
            {
                if (i > 0) sb.Append(paragraf && Devami(yazilar, kutular, ilkKelime, kelime, i) ? (bosluksuz ? "" : " ") : "\r\n");
                sb.Append(yazilar[i]);
            }
            return sb.ToString();
        }

        // İki satır aynı yazı bloğunda alt alta mı (aynı boy, arada boş satır yok, aynı sütun)?
        private static bool Bitisik(Kutu a, Kutu b)
        {
            double ha = a.Alt - a.Ust, hb = b.Alt - b.Ust;
            if (ha <= 0 || hb <= 0) return false;
            double h = Math.Max(ha, hb);
            if (h > 1.7 * Math.Min(ha, hb)) return false;             // farklı boyda yazı (başlık + metin gibi)
            double bosluk = b.Ust - a.Alt;
            if (bosluk < -0.3 * h || bosluk > 1.0 * h) return false;  // alt alta değil ya da arada boşluk var
            return Math.Min(a.Sag, b.Sag) - Math.Max(a.Sol, b.Sol) > 0; // yatayda örtüşüyor (aynı sütun)
        }

        // i. satır, bir önceki satırdaki cümlenin alt satıra taşmış devamı mı?
        private static bool Devami(List<string> yazilar, List<Kutu> kutular, List<double> ilkKelime, List<int> kelime, int i)
        {
            Kutu a = kutular[i - 1], b = kutular[i];
            if (!Bitisik(a, b)) return false;

            string once = yazilar[i - 1], sonra = yazilar[i];
            char son = once[once.Length - 1];
            if (son == ':') return false; // "Şunları yap:" gibi bir giriş satırı; ardından gelen ayrı kalır

            char bas = sonra[0];
            if ("•·-–—*▪■►>".IndexOf(bas) >= 0) return false;         // madde işareti: yeni madde
            int r = 0;
            while (r < sonra.Length && char.IsDigit(sonra[r])) r++;
            if (r > 0 && r < sonra.Length && (sonra[r] == '.' || sonra[r] == ')') &&
                (r + 1 >= sonra.Length || sonra[r + 1] == ' ')) return false; // "1." "2)" gibi numaralı madde

            // Bloğun sağ kenarı: alt alta bitişik satırların en sağa uzananı.
            int ilkSatir = i - 1, sonSatir = i;
            while (ilkSatir > 0 && Bitisik(kutular[ilkSatir - 1], kutular[ilkSatir])) ilkSatir--;
            while (sonSatir < kutular.Count - 1 && Bitisik(kutular[sonSatir], kutular[sonSatir + 1])) sonSatir++;
            double sagKenar = a.Sag;
            for (int j = ilkSatir; j <= sonSatir; j++) sagKenar = Math.Max(sagKenar, kutular[j].Sag);

            // Bu satırın ilk kelimesi önceki satırın sonuna sığıyor idiyse satır bilerek bölünmüştür (liste, menü).
            double h = Math.Max(a.Alt - a.Ust, b.Alt - b.Ust);
            if (ilkKelime[i] + 0.3 * h <= sagKenar - a.Sag) return false;

            // Alt satır küçük harfle başlıyorsa cümle sürüyordur. Büyük harfle başlıyorsa ancak üst satır
            // uzunsa (en az 5 kelime) birleştirilir; kısa satırlar (menü, düğme adları) ayrı kalır.
            return char.IsLower(bas) || kelime[i - 1] >= 5;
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

    // ------------------------------------------------------------------ Çeviri

    // Google'ın anahtar gerektirmeyen çeviri ucunu kullanır. Seçilen yazı çeviri için bu adrese gönderilir.
    // Başka bir hizmete geçmek gerekirse yalnızca bu sınıf değişir.
    internal static class Cevirmen
    {
        private const string ADRES = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&dt=t&tl=";
        private const int PARCA = 4000; // tek istekte gönderilen en çok karakter (uzun yazı parçalara bölünür)
        private const int SURE = 6000;  // ms: bu sürede yanıt gelmezse vazgeçilir
        private static int isiniyor;

        static Cevirmen()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            ServicePointManager.Expect100Continue = false; // sunucudan onay beklemeden gönder (gecikmeyi önler)
            ServicePointManager.UseNagleAlgorithm = false;
        }

        // ayarlar.ini'deki hedef dili denetler; geçersizse Türkçe.
        public static string DilKodu(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length < 2 || s.Length > 8) return "tr";
            foreach (char c in s)
            {
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '-')) return "tr";
            }
            return s;
        }

        // Bağlantıyı önceden kurar (alan seçilirken çağrılır); böylece asıl çeviri beklemeden gider.
        public static void Isit(string hedef)
        {
            if (Interlocked.CompareExchange(ref isiniyor, 1, 0) != 0) return;
            Thread t = new Thread(delegate()
            {
                try { Iste(hedef, "a"); }
                catch { }
                finally { Interlocked.Exchange(ref isiniyor, 0); }
            });
            t.IsBackground = true;
            t.Start();
        }

        // Yazıyı hedef dile çevirir. Hata olursa WebException (ağ) ya da başka bir istisna fırlatır.
        private static readonly char[] TURKCEYE_OZGU = { 'ğ', 'Ğ', 'ı', 'İ', 'ş', 'Ş' };

        private static bool AyniDil(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            return string.Equals(a.Split('-')[0], b.Split('-')[0], StringComparison.OrdinalIgnoreCase);
        }

        // İki yönlü çeviri: yazı hedef dilde değilse hedef dile (Türkçe), zaten hedef dildeyse ters dile
        // (İngilizce) çevirir. cevrilenDil: çevirinin yapıldığı dil. ters boşsa tek yönlü çalışır.
        public static string CevirIkiYonlu(string metin, string hedef, string ters, out string kaynakDil, out string cevrilenDil)
        {
            cevrilenDil = hedef;
            if (string.IsNullOrEmpty(ters) || AyniDil(ters, hedef)) return Cevir(metin, hedef, out kaynakDil);

            // Türkçeye özgü harf varsa yazı büyük olasılıkla Türkçedir: boşuna istek atmamak için önce ters dile çevrilir.
            bool tersOnce = AyniDil(hedef, "tr") && metin.IndexOfAny(TURKCEYE_OZGU) >= 0;
            string sonuc = Cevir(metin, tersOnce ? ters : hedef, out kaynakDil);
            bool kaynakHedefDilde = AyniDil(kaynakDil, hedef);
            string kaynak2;
            if (tersOnce)
            {
                if (kaynakHedefDilde || string.IsNullOrEmpty(kaynakDil)) { cevrilenDil = ters; return sonuc; }
                sonuc = Cevir(metin, hedef, out kaynak2); // tahmin tutmadı: yazı başka bir dildeymiş
                if (!string.IsNullOrEmpty(kaynak2)) kaynakDil = kaynak2;
                return sonuc;
            }
            if (kaynakHedefDilde)
            {
                sonuc = Cevir(metin, ters, out kaynak2);
                cevrilenDil = ters;
            }
            return sonuc;
        }

        public static string Cevir(string metin, string hedef, out string kaynakDil)
        {
            kaynakDil = null;
            metin = metin.Replace("\r\n", "\n").Replace('\r', '\n');
            StringBuilder sb = new StringBuilder();
            int i = 0;
            while (i < metin.Length)
            {
                int uzunluk = metin.Length - i;
                string ayirici = "";
                int atla = 0;
                if (uzunluk > PARCA)
                {
                    // Uzun yazı: satır sonundan, olmazsa boşluktan böl.
                    uzunluk = PARCA;
                    int kes = metin.LastIndexOf('\n', i + PARCA - 1, PARCA);
                    if (kes <= i) kes = metin.LastIndexOf(' ', i + PARCA - 1, PARCA);
                    if (kes > i)
                    {
                        uzunluk = kes - i;
                        ayirici = metin[kes].ToString();
                        atla = 1;
                    }
                    else if (char.IsHighSurrogate(metin[i + uzunluk - 1])) uzunluk--;
                }
                string parca = metin.Substring(i, uzunluk);
                i += uzunluk + atla;

                string dil;
                sb.Append(ParcaCevir(parca, hedef, out dil));
                if (kaynakDil == null) kaynakDil = dil;
                if (i < metin.Length) sb.Append(ayirici);
            }
            string sonuc = sb.ToString().Trim();
            return sonuc.Length == 0 ? metin : sonuc;
        }

        public static string HataYazisi(WebException ex)
        {
            HttpWebResponse y = ex.Response as HttpWebResponse;
            if (y != null)
                return "Çeviri hizmeti isteği kabul etmedi (kod " + (int)y.StatusCode + "). Biraz sonra yeniden dene.";
            if (ex.Status == WebExceptionStatus.Timeout)
                return "Çeviri hizmeti zamanında yanıt vermedi. İnternet yavaş olabilir; yeniden dene.";
            return "Çeviri yapılamadı: internet bağlantısı kurulamadı.";
        }

        private static string ParcaCevir(string parca, string hedef, out string kaynakDil)
        {
            kaynakDil = null;
            if (parca.Trim().Length == 0) return parca;

            string yanit;
            try { yanit = Iste(hedef, parca); }
            catch (WebException ex)
            {
                // Açık tutulan bağlantıyı karşı taraf kapatmış olabilir: yeni bağlantıyla bir kez daha dene.
                if (ex.Status != WebExceptionStatus.KeepAliveFailure && ex.Status != WebExceptionStatus.ConnectionClosed &&
                    ex.Status != WebExceptionStatus.ReceiveFailure && ex.Status != WebExceptionStatus.SendFailure) throw;
                yanit = Iste(hedef, parca);
            }

            // Yanıt biçimi: [ [ ["çeviri","asıl",...], ... ], null, "kaynak dil", ... ]
            List<object> kok = Json.Coz(yanit) as List<object>;
            if (kok == null || kok.Count == 0) throw new FormatException("Çeviri yanıtı beklenen biçimde değil.");
            StringBuilder sb = new StringBuilder();
            List<object> parcalar = kok[0] as List<object>;
            if (parcalar != null)
            {
                foreach (object o in parcalar)
                {
                    List<object> p = o as List<object>;
                    if (p != null && p.Count > 0 && p[0] is string) sb.Append((string)p[0]);
                }
            }
            if (kok.Count > 2 && kok[2] is string) kaynakDil = (string)kok[2];
            return sb.ToString();
        }

        private static string Iste(string hedef, string metin)
        {
            byte[] govde = Encoding.ASCII.GetBytes("q=" + Uri.EscapeDataString(metin));
            HttpWebRequest istek = (HttpWebRequest)WebRequest.Create(ADRES + hedef);
            istek.Method = "POST";
            istek.ContentType = "application/x-www-form-urlencoded";
            istek.UserAgent = "Mozilla/5.0";
            istek.KeepAlive = true;
            istek.Timeout = SURE;
            istek.ReadWriteTimeout = SURE;
            istek.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            istek.ContentLength = govde.Length;

            // İsteğin kendi süre sınırı bağlantı kurma aşamasını kapsamıyor (ağ yanıt vermezse çok uzun bekleyebiliyor).
            // Bu yüzden istek ayrı bir iş parçacığında yapılır ve süre dolunca kesin olarak bırakılır.
            string sonuc = null;
            Exception hata = null;
            Thread t = new Thread(delegate()
            {
                try { sonuc = Gonder(istek, govde); }
                catch (Exception ex) { hata = ex; }
            });
            t.IsBackground = true;
            t.Start();
            if (!t.Join(SURE))
            {
                try { istek.Abort(); } catch { }
                throw new WebException("Çeviri isteği zamanında yanıtlanmadı.", WebExceptionStatus.Timeout);
            }
            if (hata != null) throw hata;
            return sonuc;
        }

        private static string Gonder(HttpWebRequest istek, byte[] govde)
        {
            using (Stream s = istek.GetRequestStream())
            {
                s.Write(govde, 0, govde.Length);
            }
            using (HttpWebResponse yanit = (HttpWebResponse)istek.GetResponse())
            using (StreamReader okur = new StreamReader(yanit.GetResponseStream(), Encoding.UTF8))
            {
                return okur.ReadToEnd();
            }
        }
    }

    // ------------------------------------------------------------------ Güncelleme

    // GitHub'daki son sürüme bakar; daha yenisi varsa Sniply.exe dosyasını indirir, doğrular ve
    // çalışan dosyanın yerine koyar. Yeni sürüm yayınlamak için: SURUM'u artır, release.ps1'i çalıştır.
    internal static class Guncelleme
    {
        public const string SURUM = "1.1.0";
        private const string SON_SURUM = "https://api.github.com/repos/yucazer0/SnipLingo/releases/latest";
        private const string DOSYA = "Sniply.exe";            // sürümdeki dosyanın adı
        private const int SURE = 15000;                          // ms: sürüm sorgusu en çok bu kadar sürer
        private const int INDIRME_SURESI = 120000;               // ms: indirme en çok bu kadar sürer
        private const long EN_BUYUK = 50L * 1024 * 1024;         // bundan büyük dosya indirilmez

        internal sealed class Bilgi
        {
            public Version Surum;
            public string Yazi;   // "1.0.1"
            public string Adres;  // exe'nin indirme adresi
            public long Boyut;
            public string Ozet;   // SHA-256 (küçük harf, onaltılık); GitHub vermediyse null
        }

        private static HttpWebRequest Istek(string adres, string kabul)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            HttpWebRequest istek = (HttpWebRequest)WebRequest.Create(adres);
            istek.Method = "GET";
            istek.UserAgent = "Sniply/" + SURUM;
            istek.Accept = kabul;
            istek.Timeout = SURE;
            istek.ReadWriteTimeout = SURE;
            istek.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            return istek;
        }

        // İşi ayrı bir iş parçacığında yapar ve süreyi kesin olarak sınırlar: HttpWebRequest'in kendi zaman
        // aşımı bağlantı kurma / vekil sunucu aşamasını kapsamıyor, yanıt vermeyen ağda çok uzun bekleyebiliyor.
        private static void Sinirli(HttpWebRequest istek, int sure, ThreadStart yapilacak)
        {
            Exception hata = null;
            Thread t = new Thread(delegate()
            {
                try { yapilacak(); }
                catch (Exception ex) { hata = ex; }
            });
            t.IsBackground = true;
            t.Start();
            if (!t.Join(sure))
            {
                try { istek.Abort(); } catch { }
                t.Join(3000); // yarıda kalan iş dosyayı bıraksın
                throw new WebException("Güncelleme sunucusu zamanında yanıt vermedi.", WebExceptionStatus.Timeout);
            }
            if (hata != null) throw hata;
        }

        // "v1.2.3" ya da "1.2.3" -> Version. Karşılaştırma doğru olsun diye eksik haneler 0 sayılır.
        public static bool SurumCoz(string yazi, out Version surum)
        {
            surum = null;
            yazi = (yazi ?? "").Trim();
            if (yazi.StartsWith("v", StringComparison.OrdinalIgnoreCase)) yazi = yazi.Substring(1);
            string[] p = yazi.Split('.');
            if (p.Length < 1 || p.Length > 4) return false;
            int[] n = new int[4];
            for (int i = 0; i < p.Length; i++)
            {
                if (p[i].Length == 0 || p[i].Length > 6) return false;
                foreach (char c in p[i]) if (c < '0' || c > '9') return false;
                n[i] = int.Parse(p[i]);
            }
            surum = new Version(n[0], n[1], n[2], n[3]);
            return true;
        }

        private static string Al(Dictionary<string, object> nesne, string ad)
        {
            object o;
            return nesne.TryGetValue(ad, out o) ? o as string : null;
        }

        // Bu programdan daha yeni bir sürüm yayınlandıysa bilgisini, yoksa null döndürür. Ağ hatasında istisna atar.
        public static Bilgi Denetle()
        {
            string yanit = null;
            try
            {
                HttpWebRequest istek = Istek(SON_SURUM, "application/vnd.github+json");
                Sinirli(istek, SURE, delegate()
                {
                    using (HttpWebResponse r = (HttpWebResponse)istek.GetResponse())
                    using (StreamReader okuyucu = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
                    {
                        yanit = okuyucu.ReadToEnd();
                    }
                });
            }
            catch (WebException ex)
            {
                HttpWebResponse r = ex.Response as HttpWebResponse;
                if (r != null && r.StatusCode == HttpStatusCode.NotFound) return null; // henüz hiç sürüm yayınlanmamış
                throw;
            }

            Dictionary<string, object> kok = Json.Coz(yanit) as Dictionary<string, object>;
            if (kok == null) throw new FormatException("Sürüm bilgisi okunamadı.");
            Version simdiki, son;
            SurumCoz(SURUM, out simdiki);
            if (!SurumCoz(Al(kok, "tag_name"), out son)) throw new FormatException("Sürüm adı anlaşılamadı.");
            if (son <= simdiki) return null;

            object dosyalar;
            kok.TryGetValue("assets", out dosyalar);
            List<object> liste = dosyalar as List<object>;
            if (liste == null) return null;
            foreach (object o in liste)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null || !string.Equals(Al(d, "name"), DOSYA, StringComparison.OrdinalIgnoreCase)) continue;

                Bilgi b = new Bilgi();
                b.Surum = son;
                b.Yazi = son.Revision > 0 ? son.ToString(4) : son.ToString(3);
                b.Adres = Al(d, "browser_download_url") ?? "";
                Uri u;
                if (!Uri.TryCreate(b.Adres, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps ||
                    !string.Equals(u.Host, "github.com", StringComparison.OrdinalIgnoreCase))
                {
                    throw new FormatException("İndirme adresi beklenen yerde değil.");
                }
                if (!long.TryParse(Al(d, "size"), out b.Boyut) || b.Boyut < 1024 || b.Boyut > EN_BUYUK)
                {
                    throw new FormatException("Dosya boyutu beklenen aralıkta değil.");
                }
                string ozet = Al(d, "digest") ?? "";
                if (ozet.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) && ozet.Length == 7 + 64)
                {
                    b.Ozet = ozet.Substring(7).ToLowerInvariant();
                }
                return b;
            }
            return null; // sürüm var ama içinde exe yok
        }

        // Yeni exe'yi programın yanına "<exe>.yeni" adıyla indirir ve doğrular; dosyanın yolunu döndürür.
        public static string Indir(Bilgi b)
        {
            string yeni = Application.ExecutablePath + ".yeni";
            try
            {
                HttpWebRequest istek = Istek(b.Adres, "application/octet-stream");
                istek.AutomaticDecompression = DecompressionMethods.None;
                long toplam = 0;
                Sinirli(istek, INDIRME_SURESI, delegate()
                {
                    using (HttpWebResponse r = (HttpWebResponse)istek.GetResponse())
                    using (Stream gelen = r.GetResponseStream())
                    using (FileStream dosya = new FileStream(yeni, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] tampon = new byte[32768];
                        int n;
                        while ((n = gelen.Read(tampon, 0, tampon.Length)) > 0)
                        {
                            toplam += n;
                            if (toplam > b.Boyut) throw new InvalidDataException("İndirilen dosya beklenenden büyük.");
                            dosya.Write(tampon, 0, n);
                        }
                    }
                });
                if (toplam != b.Boyut) throw new InvalidDataException("İndirilen dosya eksik.");

                using (FileStream dosya = new FileStream(yeni, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (dosya.ReadByte() != 'M' || dosya.ReadByte() != 'Z') throw new InvalidDataException("İndirilen dosya bir program değil.");
                    if (b.Ozet != null)
                    {
                        dosya.Position = 0;
                        StringBuilder sb = new StringBuilder(64);
                        using (System.Security.Cryptography.SHA256 sha = new System.Security.Cryptography.SHA256CryptoServiceProvider())
                        {
                            foreach (byte x in sha.ComputeHash(dosya)) sb.Append(x.ToString("x2"));
                        }
                        if (sb.ToString() != b.Ozet) throw new InvalidDataException("İndirilen dosyanın özeti tutmuyor.");
                    }
                }
                return yeni;
            }
            catch
            {
                try { File.Delete(yeni); } catch { }
                throw;
            }
        }

        // Çalışan exe'yi "<exe>.eski" yapar, indirileni yerine koyar. (Windows çalışan dosyanın adını değiştirmeye izin verir.)
        public static void Degistir(string yeni)
        {
            string exe = Application.ExecutablePath;
            string eski = exe + ".eski";
            if (File.Exists(eski)) File.Delete(eski);
            File.Move(exe, eski);
            try { File.Move(yeni, exe); }
            catch
            {
                try { File.Move(eski, exe); } catch { }
                throw;
            }
        }

        // Değiştirmeden sonra yeni kopya başlatılamadıysa eski dosyayı yerine koyar.
        public static void GeriAl()
        {
            string exe = Application.ExecutablePath;
            try
            {
                if (!File.Exists(exe + ".eski")) return;
                if (File.Exists(exe)) File.Delete(exe);
                File.Move(exe + ".eski", exe);
            }
            catch { }
        }

        // Önceki güncellemeden kalan dosyaları siler.
        public static void Temizle()
        {
            string exe = Application.ExecutablePath;
            try { if (File.Exists(exe + ".eski")) File.Delete(exe + ".eski"); } catch { }
            try { if (File.Exists(exe + ".yeni")) File.Delete(exe + ".yeni"); } catch { }
        }

        public static string HataYazisi(Exception ex)
        {
            if (ex is WebException) return "Güncelleme indirilemedi. İnternet bağlantını denetleyip yeniden dene.";
            if (ex is InvalidDataException) return "İndirilen dosya doğrulanamadı, bu yüzden güncelleme yapılmadı. Biraz sonra yeniden dene.";
            if (ex is UnauthorizedAccessException || ex is IOException)
            {
                return "Güncelleme kurulamadı: programın bulunduğu klasöre yazılamıyor.\n\n" +
                       "Sniply.exe dosyasını Masaüstü gibi bir klasöre taşıyıp yeniden dene.";
            }
            return "Güncelleme yapılamadı: " + ex.Message;
        }
    }

    // Çeviri ve sürüm yanıtlarını çözmek için küçük bir JSON okuyucu (ek kitaplık yüklenmesin diye).
    // Diziler List<object>, nesneler Dictionary<string, object>, yazılar string olarak döner; sayılar yazı olarak bırakılır.
    internal sealed class Json
    {
        private readonly string s;
        private int i;

        private Json(string yazi) { s = yazi; }

        public static object Coz(string yazi)
        {
            return new Json(yazi ?? "").Deger();
        }

        private void Bosluk()
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
        }

        private object Deger()
        {
            Bosluk();
            if (i >= s.Length) throw new FormatException("JSON erken bitti.");
            char c = s[i];
            if (c == '[')
            {
                i++;
                List<object> liste = new List<object>();
                Bosluk();
                if (i < s.Length && s[i] == ']') { i++; return liste; }
                while (true)
                {
                    liste.Add(Deger());
                    Bosluk();
                    if (i >= s.Length) throw new FormatException("JSON erken bitti.");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return liste; }
                    throw new FormatException("JSON dizisi bozuk.");
                }
            }
            if (c == '{')
            {
                i++;
                Dictionary<string, object> nesne = new Dictionary<string, object>();
                Bosluk();
                if (i < s.Length && s[i] == '}') { i++; return nesne; }
                while (true)
                {
                    Bosluk();
                    string ad = Yazi();
                    Bosluk();
                    if (i >= s.Length || s[i] != ':') throw new FormatException("JSON nesnesi bozuk.");
                    i++;
                    nesne[ad] = Deger();
                    Bosluk();
                    if (i >= s.Length) throw new FormatException("JSON erken bitti.");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return nesne; }
                    throw new FormatException("JSON nesnesi bozuk.");
                }
            }
            if (c == '"') return Yazi();

            int bas = i;
            while (i < s.Length && ",]} \t\r\n".IndexOf(s[i]) < 0) i++;
            if (i == bas) throw new FormatException("JSON değeri bozuk.");
            string t = s.Substring(bas, i - bas);
            if (t == "null") return null;
            if (t == "true") return true;
            if (t == "false") return false;
            return t;
        }

        private string Yazi()
        {
            if (i >= s.Length || s[i] != '"') throw new FormatException("JSON yazısı bekleniyordu.");
            i++;
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw new FormatException("JSON yazısı kapanmadı.");
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) throw new FormatException("JSON yazısı kapanmadı.");
                char k = s[i++];
                switch (k)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("JSON kaçış dizisi bozuk.");
                        sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: sb.Append(k); break; // \" \\ \/
                }
            }
        }
    }

    // ------------------------------------------------------------------ Çevirinin gösterildiği kutu

    // ayarlar.ini'de kutu=ustunde ise seçilen alanın tam üstüne oturup onu örter (yazı sığmazsa büyür);
    // kutu=altinda ise alanın hemen altında (sığmazsa üstünde) açılır. Esc, kutuya tıklama ya da başka bir yere
    // tıklama kapatır. Sağ alttaki Kopyala düğmesi (ya da Enter) çeviriyi panoya kopyalayıp kutuyu kapatır;
    // Ctrl+C kutuyu kapatmadan kopyalar; uzun yazıda fare tekerleği kaydırır.
    internal sealed class SonucKutusu : Form
    {
        private const int WM_DPICHANGED = 0x02E0;
        private const TextFormatFlags BICIM = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl |
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;
        private const TextFormatFlags TEK_SATIR = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        private static readonly Color ZEMIN = Color.FromArgb(29, 24, 33);
        private static readonly Color YAZI = Color.FromArgb(238, 238, 238);
        private static readonly Color UYARI = Color.FromArgb(255, 196, 128);
        private static readonly Color SOLUK = Color.FromArgb(150, 152, 157);
        private static readonly Color CERCEVE = Color.FromArgb(255, 103, 64);
        private static readonly Color DUGME_USTUNDE = Color.FromArgb(255, 145, 104); // fare düğmenin üstündeyken
        private static readonly Color DUGME_TAMAM = Color.FromArgb(88, 201, 122);    // kopyalandıktan sonra
        private static readonly Color DUGME_YAZI = Color.FromArgb(16, 18, 22);

        public readonly bool Bekliyor; // "Çevriliyor" kutusu mu

        private readonly string metin;
        private readonly string altYazi;
        private readonly bool hata;
        private readonly Font yaziTipi;
        private readonly Font kucukTip;
        private readonly int dolgu;
        private readonly int icerikGenislik;
        private readonly int icerikYukseklik;
        private readonly int gorunen;   // yazı alanının ekranda görünen yüksekliği
        private readonly int altSerit;  // alttaki ipucu satırının yüksekliği (yoksa 0)
        private readonly bool yuvarlak;
        private readonly int dugmeBoy;    // Kopyala düğmesinin yüksekliği (düğme yoksa 0)
        private readonly int dugmeDolgu;  // düğme yazısının sağında ve solundaki boşluk
        private string ipucu;
        private int kaydirma;
        private bool kapandi;
        private bool kopyalandi;
        private bool dugmeUstunde;
        private System.Windows.Forms.Timer kapanis; // düğmeyle kopyalandıktan az sonra kutuyu kapatır

        public SonucKutusu(string yazi, Rectangle secim, bool hataMi, bool bekliyor, string alt, bool ustunde)
        {
            metin = (yazi ?? "").Replace("\r\n", "\n");
            hata = hataMi;
            Bekliyor = bekliyor;
            altYazi = alt;

            Rectangle alan = Screen.FromRectangle(secim).WorkingArea;
            double olcek = Native.EkranOlcegi(secim);
            int kenar = (int)Math.Round(8 * olcek);  // seçimle ve ekran kenarıyla aradaki boşluk
            dolgu = (int)Math.Round(14 * olcek);

            yaziTipi = new Font("Segoe UI", (float)(15 * olcek), FontStyle.Regular, GraphicsUnit.Pixel);
            kucukTip = new Font("Segoe UI", (float)(12 * olcek), FontStyle.Regular, GraphicsUnit.Pixel);
            bool ipucuVar = !bekliyor && !hataMi;
            dugmeBoy = ipucuVar ? kucukTip.Height + (int)Math.Round(10 * olcek) : 0;
            dugmeDolgu = (int)Math.Round(12 * olcek);
            altSerit = ipucuVar ? dugmeBoy + (int)Math.Round(8 * olcek) : 0;
            int altBosluk = ipucuVar ? (int)Math.Round(10 * olcek) : dolgu;
            ipucu = "Esc: kapat   ·   Enter: kopyala";

            int genislik, yukseklik, x, y;
            if (ustunde)
            {
                // Kutu seçilen alanın tam üstüne oturur ve onu örter. Yazı alana sığmazsa kutu aşağı doğru,
                // alan ipucu satırına dar gelirse sağa doğru büyür; ekrandan taşacaksa içeri kaydırılır.
                int enGenis = Math.Max(60, alan.Width - 2 * dolgu);
                int enAz = Math.Min(enGenis, (int)((ipucuVar ? 280 : 110) * olcek));
                int enYuksek = alan.Height - dolgu - altSerit - altBosluk;
                icerikGenislik = Math.Max(enAz, Math.Min(enGenis, secim.Width - 2 * dolgu));
                int boy = TextRenderer.MeasureText(metin, yaziTipi, new Size(icerikGenislik, int.MaxValue), BICIM).Height;
                int rahat = Math.Min(enGenis, (int)(760 * olcek));
                if (boy > enYuksek && icerikGenislik < rahat)
                {
                    // Dar alana çok uzun yazı: ekran boyunu aşmasın diye kutu genişletilir.
                    icerikGenislik = rahat;
                    boy = TextRenderer.MeasureText(metin, yaziTipi, new Size(icerikGenislik, int.MaxValue), BICIM).Height;
                }
                icerikYukseklik = Math.Max(yaziTipi.Height, boy);
                int secimIci = secim.Height - dolgu - altSerit - altBosluk; // seçimin içine sığan yazı yüksekliği
                gorunen = Math.Max(yaziTipi.Height, Math.Min(Math.Max(icerikYukseklik, secimIci), enYuksek));
                if (icerikYukseklik > gorunen) ipucu += "   ·   Tekerlek: kaydır";

                genislik = icerikGenislik + 2 * dolgu;
                yukseklik = dolgu + gorunen + altSerit + altBosluk;
                x = Math.Max(alan.Left, Math.Min(secim.Left, alan.Right - genislik));
                y = Math.Max(alan.Top, Math.Min(secim.Top, alan.Bottom - yukseklik));
            }
            else
            {
                // Genişlik: yazı kısaysa kutu da dar olur; uzunsa okunaklı bir satır boyunda alt satıra sarılır.
                int enCok = Math.Min(Math.Max(secim.Width, (int)(460 * olcek)), (int)(760 * olcek));
                enCok = Math.Max(60, Math.Min(enCok, alan.Width - 2 * kenar) - 2 * dolgu);
                int enAz = Math.Min(enCok, (int)((ipucuVar ? 280 : 110) * olcek));
                Size dogal = TextRenderer.MeasureText(metin, yaziTipi, new Size(int.MaxValue, int.MaxValue), TEK_SATIR);
                icerikGenislik = Math.Max(enAz, Math.Min(enCok, dogal.Width + 1));
                icerikYukseklik = Math.Max(yaziTipi.Height,
                    TextRenderer.MeasureText(metin, yaziTipi, new Size(icerikGenislik, int.MaxValue), BICIM).Height);

                // Yükseklik: ekrana sığmayacak kadar uzunsa kutu ekran boyunda kalır, yazı tekerlekle kaydırılır.
                int enYuksek = alan.Height - 2 * kenar - dolgu - altSerit - altBosluk;
                gorunen = Math.Max(yaziTipi.Height, Math.Min(icerikYukseklik, enYuksek));
                if (icerikYukseklik > gorunen) ipucu += "   ·   Tekerlek: kaydır";

                genislik = icerikGenislik + 2 * dolgu;
                yukseklik = dolgu + gorunen + altSerit + altBosluk;

                x = Math.Max(alan.Left + kenar, Math.Min(secim.Left, alan.Right - kenar - genislik));
                y = secim.Bottom + kenar;                       // önce seçimin altı
                if (y + yukseklik > alan.Bottom - kenar)
                {
                    int ust = secim.Top - kenar - yukseklik;        // sığmıyorsa seçimin üstü
                    if (ust >= alan.Top + kenar) y = ust;
                    else y = Math.Max(alan.Top + kenar, alan.Bottom - kenar - yukseklik); // o da olmuyorsa ekrana sığdır
                }
            }

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            BackColor = ZEMIN;
            Text = "Sniply";
            AccessibleName = metin; // ekran okuyucular çeviriyi okuyabilsin
            Bounds = new Rectangle(x, y, genislik, yukseklik);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);

            // Windows 11: yuvarlak köşe + renkli ince çerçeve. Eski Windows'ta çerçeveyi kendimiz çizeriz.
            yuvarlak = Native.KoseleriYuvarla(Handle, CERCEVE.R | (CERCEVE.G << 8) | (CERCEVE.B << 16));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080;   // WS_EX_TOOLWINDOW: Alt+Tab listesinde görünmesin
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW: hafif gölge
                return cp;
            }
        }

        public void Goster()
        {
            Show();
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DPICHANGED) return; // boyutumuzu Windows değiştirmesin
            base.WndProc(ref m);
        }

        private void Kapan()
        {
            if (kapandi) return;
            kapandi = true;
            BeginInvoke(new MethodInvoker(delegate { if (!IsDisposed) Close(); }));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            kapandi = true;
            base.OnFormClosing(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Kapan(); // başka bir yere tıklandı
        }

        // Kopyala düğmesinin kutu içindeki yeri (sağ alt köşe).
        private Rectangle DugmeYeri()
        {
            if (dugmeBoy == 0) return Rectangle.Empty;
            int en = TextRenderer.MeasureText(kopyalandi ? "Kopyalandı" : "Kopyala", kucukTip, Size.Empty, TEK_SATIR).Width + 2 * dugmeDolgu;
            return new Rectangle(dolgu + icerikGenislik - en, dolgu + gorunen + altSerit - dugmeBoy, en, dugmeBoy);
        }

        // Düğmeye tıklandı ya da Enter'a basıldı: çeviriyi kopyala, "Kopyalandı"yı kısa bir an göster, kutuyu kapat.
        private void KopyalaVeKapan()
        {
            if (Bekliyor || hata || kapandi) return;
            if (!Kopyala()) return;
            if (kapanis == null)
            {
                kapanis = new System.Windows.Forms.Timer();
                kapanis.Interval = 450;
                kapanis.Tick += delegate { kapanis.Stop(); Kapan(); };
            }
            kapanis.Stop();
            kapanis.Start();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && DugmeYeri().Contains(e.Location)) { KopyalaVeKapan(); return; }
            Kapan(); // düğme dışında kutuya tıklamak kapatır
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool ustunde = DugmeYeri().Contains(e.Location);
            if (ustunde == dugmeUstunde) return;
            dugmeUstunde = ustunde;
            Cursor = ustunde ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!dugmeUstunde) return;
            dugmeUstunde = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Kaydir(-(e.Delta * 3 * yaziTipi.Height) / 120);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Kapan(); return true; }
            if (keyData == Keys.Enter) { KopyalaVeKapan(); return true; }
            if (keyData == (Keys.Control | Keys.C))
            {
                if (!Bekliyor && !hata) Kopyala();
                return true;
            }
            if (keyData == Keys.Down) { Kaydir(yaziTipi.Height); return true; }
            if (keyData == Keys.Up) { Kaydir(-yaziTipi.Height); return true; }
            if (keyData == Keys.PageDown) { Kaydir(gorunen - yaziTipi.Height); return true; }
            if (keyData == Keys.PageUp) { Kaydir(-(gorunen - yaziTipi.Height)); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private bool Kopyala()
        {
            bool oldu = false;
            try
            {
                Clipboard.SetDataObject(metin.Replace("\n", "\r\n"), true, 10, 100);
                kopyalandi = true; // düğme "Kopyalandı" yazar
                oldu = true;
            }
            catch (Exception ex)
            {
                Gunluk.Yaz(ex);
                ipucu = "Kopyalanamadı";
            }
            Invalidate();
            return oldu;
        }

        private void Kaydir(int fark)
        {
            int yeni = Math.Max(0, Math.Min(kaydirma + fark, Math.Max(0, icerikYukseklik - gorunen)));
            if (yeni == kaydirma) return;
            kaydirma = yeni;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(ZEMIN);

            g.SetClip(new Rectangle(dolgu, dolgu, icerikGenislik, gorunen));
            TextRenderer.DrawText(g, metin, yaziTipi,
                new Rectangle(dolgu, dolgu - kaydirma, icerikGenislik, icerikYukseklik + yaziTipi.Height),
                hata ? UYARI : (Bekliyor ? SOLUK : YAZI), ZEMIN, BICIM);
            g.ResetClip();

            if (icerikYukseklik > gorunen) // kaydırma izi
            {
                int izBoy = Math.Max(12, (int)((long)gorunen * gorunen / icerikYukseklik));
                int izYer = dolgu + (int)((long)kaydirma * (gorunen - izBoy) / (icerikYukseklik - gorunen));
                using (SolidBrush f = new SolidBrush(Color.FromArgb(95, 97, 103)))
                {
                    g.FillRectangle(f, ClientSize.Width - dolgu / 2 - 1, izYer, 3, izBoy);
                }
            }

            if (altSerit > 0)
            {
                // Sağ altta Kopyala düğmesi, solunda ipucu; araya sığıyorsa dil bilgisi (EN → TR).
                Rectangle d = DugmeYeri();
                Color dolguRengi = kopyalandi ? DUGME_TAMAM : (dugmeUstunde ? DUGME_USTUNDE : CERCEVE);
                int r = Math.Max(2, d.Height / 3);
                SmoothingMode eski = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath yol = new GraphicsPath())
                using (SolidBrush f = new SolidBrush(dolguRengi))
                {
                    yol.AddArc(d.X, d.Y, r * 2, r * 2, 180, 90);
                    yol.AddArc(d.Right - r * 2 - 1, d.Y, r * 2, r * 2, 270, 90);
                    yol.AddArc(d.Right - r * 2 - 1, d.Bottom - r * 2 - 1, r * 2, r * 2, 0, 90);
                    yol.AddArc(d.X, d.Bottom - r * 2 - 1, r * 2, r * 2, 90, 90);
                    yol.CloseFigure();
                    g.FillPath(f, yol);
                }
                g.SmoothingMode = eski;
                TextRenderer.DrawText(g, kopyalandi ? "Kopyalandı" : "Kopyala", kucukTip, d, DUGME_YAZI, dolguRengi,
                    TEK_SATIR | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                int y = d.Top + (d.Height - kucukTip.Height) / 2;
                int bos = icerikGenislik - d.Width - dolgu; // düğmenin solunda kalan yer
                string sol = ipucu;
                int solEn = TextRenderer.MeasureText(sol, kucukTip, Size.Empty, TEK_SATIR).Width;
                if (solEn > bos)
                {
                    sol = "Esc: kapat";
                    solEn = TextRenderer.MeasureText(sol, kucukTip, Size.Empty, TEK_SATIR).Width;
                }
                if (solEn <= bos)
                {
                    TextRenderer.DrawText(g, sol, kucukTip, new Point(dolgu, y), SOLUK, ZEMIN, TEK_SATIR);
                    if (altYazi != null)
                    {
                        int altEn = TextRenderer.MeasureText(altYazi, kucukTip, Size.Empty, TEK_SATIR).Width;
                        if (solEn + dolgu + altEn <= bos)
                            TextRenderer.DrawText(g, altYazi, kucukTip, new Point(d.Left - dolgu - altEn, y), SOLUK, ZEMIN, TEK_SATIR);
                    }
                }
            }
            if (!yuvarlak)
            {
                using (Pen p = new Pen(CERCEVE))
                {
                    g.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                yaziTipi.Dispose();
                kucukTip.Dispose();
                if (kapanis != null) kapanis.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
