using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;

namespace FinansTakip.Core
{
    /// <summary>
    /// Otomatik yedekleme motoru.
    /// Veri degisen her islemden sonra kendini tetikler, yedegi arka planda alir
    /// ve eski yedekleri belirlenen sayida tutar.
    /// </summary>
    public static class Yedekleyici
    {
        /// <summary>Yedeklerin tutulacagi klasor (exe yaninda "Yedekler").</summary>
        public static string Klasor { get; private set; }

        /// <summary>Kac adet yedek saklanacak. Fazlasi en eskiden baslayarak silinir.</summary>
        public static int SaklanacakAdet { get; set; } = 40;

        /// <summary>Otomatik yedek acik mi? Ayarlar tablosunda saklanir.</summary>
        public static bool Etkin { get; set; } = true;

        public static string SonYedekYolu { get; private set; } = string.Empty;
        public static DateTime SonYedekZamani { get; private set; } = DateTime.MinValue;

        /// <summary>Bir yedek basariyla alindiginda tetiklenir. Parametre: yedek dosyasinin yolu.</summary>
        public static event EventHandler<string> YedekAlindi;

        /// <summary>Yedek alinamadiginda tetiklenir. Parametre: kullaniciya gosterilebilir mesaj.</summary>
        public static event EventHandler<string> YedekBasarisiz;

        private static System.Threading.Timer _gecikmeZamanlayici;   // System.Threading.Timer (arka plan)
        private static readonly object _kilit = new object();
        private static SynchronizationContext _baglam;
        private static bool _basladi;
        private static bool _calisiyor;
        private static string _bekleyenSebep = string.Empty;

        /// <summary>Iki hizli islem tek yedege birlestirilsin diye beklenen sure.</summary>
        private const int GecikmeMs = 1200;

        // ------------------------------------------------------------------

        /// <summary>
        /// Motoru baslatir ve veri degisim olayina baglanir.
        /// Veritabani.Hazirla() basarili olduktan sonra, arayuz is parcaciginda cagrilmalidir.
        /// </summary>
        public static void Baslat()
        {
            if (_basladi) return;
            _basladi = true;

            try
            {
                _baglam = SynchronizationContext.Current;
                Klasor = Path.Combine(AppContext.BaseDirectory, "Yedekler");
                if (!Directory.Exists(Klasor)) Directory.CreateDirectory(Klasor);

                string ayar = Veritabani.AyarOku("OtoYedek", "1");
                Etkin = ayar != "0";

                string adet = Veritabani.AyarOku("YedekSaklamaAdedi", null);
                int n;
                if (!string.IsNullOrEmpty(adet) && int.TryParse(adet, out n) && n >= 5 && n <= 500)
                    SaklanacakAdet = n;

                Veritabani.Degisti += VeriDegisti;
            }
            catch (Exception ex) { Veritabani.Hata("Yedekleyici.Baslat", ex); }
        }

        public static void Durdur()
        {
            try
            {
                Veritabani.Degisti -= VeriDegisti;
                lock (_kilit)
                {
                    if (_gecikmeZamanlayici != null)
                    {
                        _gecikmeZamanlayici.Dispose();
                        _gecikmeZamanlayici = null;
                    }
                }
            }
            catch (Exception ex) { Veritabani.Hata("Yedekleyici.Durdur", ex); }
            _basladi = false;
        }

        /// <summary>Otomatik yedegi acar/kapatir ve tercihi kalici olarak saklar.</summary>
        public static void EtkinAyarla(bool etkin)
        {
            Etkin = etkin;
            Veritabani.AyarYaz("OtoYedek", etkin ? "1" : "0");
        }

        // ------------------------------------------------------------------

        private static void VeriDegisti(object gonderen, string sebep)
        {
            if (!Etkin) return;
            Tetikle(sebep);
        }

        /// <summary>
        /// Yedeklemeyi kuyruga alir. Kisa araliklarla gelen cagrilar tek yedege birlesir.
        /// </summary>
        public static void Tetikle(string sebep)
        {
            try
            {
                lock (_kilit)
                {
                    _bekleyenSebep = string.IsNullOrEmpty(sebep) ? "Değişiklik" : sebep;

                    if (_gecikmeZamanlayici == null)
                        _gecikmeZamanlayici = new System.Threading.Timer(SureDoldu, null, GecikmeMs, Timeout.Infinite);
                    else
                        _gecikmeZamanlayici.Change(GecikmeMs, Timeout.Infinite);
                }
            }
            catch (Exception ex) { Veritabani.Hata("Yedekleyici.Tetikle", ex); }
        }

        private static void SureDoldu(object durum)
        {
            string sebep;
            lock (_kilit)
            {
                if (_calisiyor)
                {
                    // Yedek surerken yeni istek geldiyse birazdan tekrar dene.
                    if (_gecikmeZamanlayici != null)
                        _gecikmeZamanlayici.Change(GecikmeMs, Timeout.Infinite);
                    return;
                }
                _calisiyor = true;
                sebep = _bekleyenSebep;
            }

            try
            {
                SimdiYedekle(sebep);
            }
            finally
            {
                lock (_kilit) { _calisiyor = false; }
            }
        }

        /// <summary>
        /// Yedegi hemen alir (beklemeden). Arka plan is parcacigindan da cagrilabilir.
        /// Basarili olursa yedek dosyasinin yolunu, olmazsa null dondurur.
        /// </summary>
        public static string SimdiYedekle(string sebep)
        {
            try
            {
                if (string.IsNullOrEmpty(Klasor))
                    Klasor = Path.Combine(AppContext.BaseDirectory, "Yedekler");
                if (!Directory.Exists(Klasor)) Directory.CreateDirectory(Klasor);

                string ad = "FinansTakip-" +
                            DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".db";
                string yol = Path.Combine(Klasor, ad);

                if (!Veritabani.Yedekle(yol))
                {
                    Bildir(YedekBasarisiz, "Otomatik yedek alınamadı. Klasör yazma iznini kontrol edin.");
                    return null;
                }

                SonYedekYolu = yol;
                SonYedekZamani = DateTime.Now;
                Veritabani.AyarYaz("SonYedekZamani",
                    SonYedekZamani.ToString(Veritabani.ZamanBicimi, CultureInfo.InvariantCulture));

                Temizle();
                Bildir(YedekAlindi, yol);
                return yol;
            }
            catch (Exception ex)
            {
                Veritabani.Hata("Yedekleyici.SimdiYedekle", ex);
                Bildir(YedekBasarisiz, "Otomatik yedek alınamadı: " + ex.Message);
                return null;
            }
        }

        /// <summary>Sayisi asan en eski yedekleri siler.</summary>
        private static void Temizle()
        {
            try
            {
                var dosyalar = Listele();
                if (dosyalar.Count <= SaklanacakAdet) return;

                for (int i = SaklanacakAdet; i < dosyalar.Count; i++)
                {
                    try { dosyalar[i].Delete(); }
                    catch (Exception ex) { Veritabani.Hata("Yedekleyici.Temizle:" + dosyalar[i].Name, ex); }
                }
            }
            catch (Exception ex) { Veritabani.Hata("Yedekleyici.Temizle", ex); }
        }

        /// <summary>Yedekleri yeniden eskiye dogru siralanmis olarak dondurur.</summary>
        public static List<FileInfo> Listele()
        {
            var sonuc = new List<FileInfo>();
            try
            {
                if (string.IsNullOrEmpty(Klasor) || !Directory.Exists(Klasor)) return sonuc;

                var klasor = new DirectoryInfo(Klasor);
                sonuc.AddRange(klasor.GetFiles("FinansTakip-*.db"));
                sonuc.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            }
            catch (Exception ex) { Veritabani.Hata("Yedekleyici.Listele", ex); }
            return sonuc;
        }

        public static int YedekSayisi()
        {
            return Listele().Count;
        }

        /// <summary>Toplam yedek boyutu (bayt).</summary>
        public static long ToplamBoyut()
        {
            long t = 0;
            try { foreach (var f in Listele()) t += f.Length; }
            catch (Exception ex) { Veritabani.Hata("Yedekleyici.ToplamBoyut", ex); }
            return t;
        }

        /// <summary>"1,4 MB" gibi okunur boyut metni.</summary>
        public static string BoyutMetni(long bayt)
        {
            if (bayt >= 1024L * 1024L) return (bayt / 1024.0 / 1024.0).ToString("#,##0.0", Tema.Tr) + " MB";
            if (bayt >= 1024L) return (bayt / 1024.0).ToString("#,##0") + " KB";
            return bayt + " B";
        }

        private static void Bildir(EventHandler<string> olay, string veri)
        {
            if (olay == null) return;
            try
            {
                if (_baglam != null) _baglam.Post(_ => { try { olay(null, veri); } catch { } }, null);
                else olay(null, veri);
            }
            catch (Exception ex) { Veritabani.Hata("Yedekleyici.Bildir", ex); }
        }
    }
}
