using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading;

namespace FinansTakip.Core
{
    public enum BildirimTuru
    {
        /// <summary>Vadesi gecmis, hala kapanmamis kayit.</summary>
        Gecikme,
        /// <summary>Vadesi bugun olan kayit.</summary>
        Bugun,
        /// <summary>Vadesi yaklasan kayit (1 / 3 / 7 / 10 gun esikleri).</summary>
        Yaklasan,
        /// <summary>Kullanicinin yaptigi islem: ekleme, duzenleme, silme, odeme.</summary>
        Islem,
        /// <summary>Otomatik ya da elle alinan yedek.</summary>
        Yedek,
        /// <summary>Arsive dusme / arsivden cikma.</summary>
        Arsiv,
        /// <summary>Program duyurulari.</summary>
        Sistem
    }

    public enum BildirimOnemi
    {
        Bilgi = 0,
        Uyari = 1,
        Kritik = 2
    }

    /// <summary>Bildirim merkezinde gorunen tek bir satir.</summary>
    public sealed class Bildirim
    {
        public long Id { get; set; }

        /// <summary>Ayni bildirimin tekrar uretilmesini engelleyen benzersiz anahtar.</summary>
        public string Anahtar { get; set; } = string.Empty;

        public BildirimTuru Tur { get; set; } = BildirimTuru.Sistem;
        public BildirimOnemi Onem { get; set; } = BildirimOnemi.Bilgi;
        public string Baslik { get; set; } = string.Empty;
        public string Mesaj { get; set; } = string.Empty;
        public long KayitId { get; set; }
        public DateTime Zaman { get; set; } = DateTime.Now;
        public bool Okundu { get; set; }

        /// <summary>Turune gore ana renk.</summary>
        public Color Renk
        {
            get
            {
                switch (Tur)
                {
                    case BildirimTuru.Gecikme: return Tema.KritikKoyu;
                    case BildirimTuru.Bugun: return Tema.Kritik;
                    case BildirimTuru.Yaklasan: return Tema.Uyari;
                    case BildirimTuru.Islem: return Tema.Bilgi;
                    case BildirimTuru.Yedek: return Tema.Tamam;
                    case BildirimTuru.Arsiv: return Tema.Tamam;
                    default: return Tema.Notr;
                }
            }
        }

        /// <summary>Segoe UI ile guvenle cizilebilen tek karakterlik simge.</summary>
        public string Simge
        {
            get
            {
                switch (Tur)
                {
                    case BildirimTuru.Gecikme: return "!";
                    case BildirimTuru.Bugun: return "●";
                    case BildirimTuru.Yaklasan: return "▲";
                    case BildirimTuru.Islem: return "✎";
                    case BildirimTuru.Yedek: return "✓";
                    case BildirimTuru.Arsiv: return "✓";
                    default: return "i";
                }
            }
        }

        public string TurEtiketi
        {
            get
            {
                switch (Tur)
                {
                    case BildirimTuru.Gecikme: return "Gecikme";
                    case BildirimTuru.Bugun: return "Bugün";
                    case BildirimTuru.Yaklasan: return "Yaklaşan";
                    case BildirimTuru.Islem: return "İşlem";
                    case BildirimTuru.Yedek: return "Yedek";
                    case BildirimTuru.Arsiv: return "Arşiv";
                    default: return "Sistem";
                }
            }
        }

        /// <summary>"az önce", "12 dk önce", "3 saat önce", "Dün 14:20", "12.08 14:20".</summary>
        public string ZamanMetni
        {
            get
            {
                try
                {
                    TimeSpan fark = DateTime.Now - Zaman;
                    if (fark.TotalSeconds < 60) return "az önce";
                    if (fark.TotalMinutes < 60) return (int)fark.TotalMinutes + " dk önce";
                    if (Zaman.Date == DateTime.Today) return (int)fark.TotalHours + " saat önce";
                    if (Zaman.Date == DateTime.Today.AddDays(-1)) return "Dün " + Zaman.ToString("HH:mm", Tema.Tr);
                    return Zaman.ToString("dd.MM HH:mm", Tema.Tr);
                }
                catch { return string.Empty; }
            }
        }
    }

    /// <summary>
    /// Bildirim uretim motoru. Vade taramasi yapar, tekrarlari engeller,
    /// yeni bildirim olusunca arayuze haber verir.
    /// </summary>
    public static class BildirimMotoru
    {
        /// <summary>Kac gun kala bildirim uretilecegi. Buyukten kucuge.</summary>
        public static readonly int[] Esikler = { 10, 7, 3, 1, 0 };

        /// <summary>Tek tek gecikme bildirimi yerine ozet uretmeye baslanacak sinir.</summary>
        private const int GecikmeOzetSiniri = 8;

        private static SynchronizationContext _baglam;
        private static bool _basladi;

        /// <summary>Yeni (daha once uretilmemis) bir bildirim olustugunda tetiklenir. Toast icin.</summary>
        public static event EventHandler<Bildirim> YeniBildirim;

        /// <summary>Bildirim listesi ya da okunmamis sayisi degistiginde tetiklenir.</summary>
        public static event EventHandler Degisti;

        /// <summary>Arayuz is parcacigini yakalar. MainForm yuklenirken bir kez cagrilir.</summary>
        public static void Baslat()
        {
            if (_basladi) return;
            _basladi = true;
            _baglam = SynchronizationContext.Current;
        }

        private static void ArayuzdeCalistir(Action is_)
        {
            if (is_ == null) return;
            try
            {
                if (_baglam != null) _baglam.Post(_ => { try { is_(); } catch { } }, null);
                else is_();
            }
            catch (Exception ex) { Veritabani.Hata("BildirimMotoru.ArayuzdeCalistir", ex); }
        }

        private static void DegistiBildir()
        {
            ArayuzdeCalistir(() => { try { Degisti?.Invoke(null, EventArgs.Empty); } catch { } });
        }

        // ------------------------------------------------------------------
        // Uretim
        // ------------------------------------------------------------------

        /// <summary>
        /// Vade taramasi yapar. Ayni kayit + ayni esik icin bildirim daha once uretildiyse
        /// tekrar uretmez. Yeni uretilen bildirim sayisini dondurur.
        /// </summary>
        public static int Tara()
        {
            int uretilen = 0;
            try
            {
                string bugunAnahtari = DateTime.Today.ToString(Veritabani.TarihBicimi, CultureInfo.InvariantCulture);

                // --- 1) Vadesi yaklasanlar ---
                foreach (var k in Veritabani.Yaklasanlar(Esikler[0]))
                {
                    int kalan = k.KalanGun;
                    if (Array.IndexOf(Esikler, kalan) < 0) continue;

                    BildirimTuru tur = kalan == 0 ? BildirimTuru.Bugun : BildirimTuru.Yaklasan;
                    BildirimOnemi onem = kalan == 0 ? BildirimOnemi.Kritik
                                        : kalan <= 3 ? BildirimOnemi.Uyari
                                        : BildirimOnemi.Bilgi;

                    string baslik = kalan == 0
                        ? "Bugün vadesi geldi"
                        : (kalan == 1 ? "Yarın vadesi geliyor" : kalan + " gün kaldı");

                    // Anahtara vade tarihi de girer: kaydin tarihi degistirilirse (erteleme)
                    // eski anahtar gecersizlesir ve yeni vade icin uyari yeniden uretilebilir.
                    string vadeAnahtari = "vade:" + k.Id + ":" +
                                          k.Tarih.ToString(Veritabani.TarihBicimi, CultureInfo.InvariantCulture) +
                                          ":" + kalan;

                    if (Uret(tur, onem, baslik, KayitOzeti(k), k.Id, vadeAnahtari)) uretilen++;
                }

                // --- 2) Vadesi gecmisler ---
                var gecikmisler = Veritabani.GecmisBekleyenler();
                if (gecikmisler.Count >= GecikmeOzetSiniri)
                {
                    decimal toplam = 0m;
                    foreach (var k in gecikmisler) if (k.FinansalMi) toplam += k.Tutar;

                    string mesaj = "Toplam " + Tema.ParaBicimle(toplam) +
                                   " tutarında " + gecikmisler.Count + " kayıt vadesini geçti.";
                    if (Uret(BildirimTuru.Gecikme, BildirimOnemi.Kritik,
                             gecikmisler.Count + " kayıt gecikmiş durumda", mesaj, 0,
                             "gecikme-ozet:" + bugunAnahtari)) uretilen++;
                }
                else
                {
                    foreach (var k in gecikmisler)
                    {
                        int gun = -k.KalanGun;
                        if (Uret(BildirimTuru.Gecikme, BildirimOnemi.Kritik,
                                 gun + " gün gecikti", KayitOzeti(k), k.Id,
                                 "gecikme:" + k.Id + ":" + bugunAnahtari)) uretilen++;
                    }
                }

                if (uretilen > 0) DegistiBildir();
            }
            catch (Exception ex) { Veritabani.Hata("BildirimMotoru.Tara", ex); }

            return uretilen;
        }

        private static string KayitOzeti(Kayit k)
        {
            if (k == null) return string.Empty;
            string s = k.TipEtiketi + " · " + k.Ad;
            if (k.FinansalMi) s += " · " + Tema.ParaBicimle(k.Tutar);
            return s + " · " + k.Tarih.ToString("d MMMM yyyy", Tema.Tr);
        }

        /// <summary>
        /// Bildirimi kaydeder. Anahtar daha once kullanildiysa hicbir sey yapmaz ve false doner.
        /// </summary>
        public static bool Uret(BildirimTuru tur, BildirimOnemi onem, string baslik, string mesaj,
                                long kayitId, string anahtar)
        {
            try
            {
                var b = new Bildirim
                {
                    Anahtar = string.IsNullOrWhiteSpace(anahtar) ? Guid.NewGuid().ToString("N") : anahtar,
                    Tur = tur,
                    Onem = onem,
                    Baslik = baslik ?? string.Empty,
                    Mesaj = mesaj ?? string.Empty,
                    KayitId = kayitId,
                    Zaman = DateTime.Now,
                    Okundu = false
                };

                long id = Veritabani.BildirimEkle(b);
                if (id <= 0) return false;   // ayni anahtar zaten vardi

                ArayuzdeCalistir(() => { try { YeniBildirim?.Invoke(null, b); } catch { } });
                return true;
            }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimMotoru.Uret", ex);
                return false;
            }
        }

        /// <summary>Kullanici islemi icin anlik bildirim (her cagrida yeni kayit olusur).</summary>
        public static void Olay(string baslik, string mesaj,
                                BildirimOnemi onem = BildirimOnemi.Bilgi,
                                long kayitId = 0,
                                BildirimTuru tur = BildirimTuru.Islem)
        {
            if (Uret(tur, onem, baslik, mesaj, kayitId, null)) DegistiBildir();
        }

        // ------------------------------------------------------------------
        // Okuma / yonetim
        // ------------------------------------------------------------------

        public static List<Bildirim> Getir(int limit = 200, bool sadeceOkunmamis = false)
        {
            return Veritabani.BildirimleriGetir(limit, sadeceOkunmamis);
        }

        public static int OkunmamisSayisi()
        {
            return Veritabani.BildirimOkunmamisSayisi();
        }

        public static void OkunduYap(long id)
        {
            if (Veritabani.BildirimOkunduYap(id)) DegistiBildir();
        }

        public static void TumunuOkunduYap()
        {
            if (Veritabani.BildirimTumunuOkunduYap() > 0) DegistiBildir();
        }

        /// <summary>Okunmus bildirimleri (ya da hepsini) siler.</summary>
        public static void Temizle(bool sadeceOkunmus = true)
        {
            if (Veritabani.BildirimTemizle(sadeceOkunmus) > 0) DegistiBildir();
        }

        /// <summary>Silinen bir kayda bagli bildirimleri temizler.</summary>
        public static void KayitSilindi(long kayitId)
        {
            if (kayitId <= 0) return;
            if (Veritabani.BildirimleriSil(kayitId) > 0) DegistiBildir();
        }
    }
}
