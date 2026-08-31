using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Data.Sqlite;

namespace FinansTakip.Core
{
    /// <summary>Bir tarih araligi icin hesaplanan finansal ozet.</summary>
    public sealed class Ozet
    {
        public decimal BekleyenTutar { get; set; }
        public decimal OdenenTutar { get; set; }
        public int BekleyenAdet { get; set; }
        public int OdenenAdet { get; set; }
        public int GecikmisAdet { get; set; }
        public int NotAdet { get; set; }
        public decimal ToplamTutar => BekleyenTutar + OdenenTutar;
        public int ToplamAdet => BekleyenAdet + OdenenAdet + NotAdet;
    }

    /// <summary>
    /// Gomulu SQLite veri katmani. Saf ADO.NET, Entity Framework yok.
    /// Veritabani dosyasi exe ile ayni klasorde durur; klasoru kopyalamak tasimak icin yeterlidir.
    /// </summary>
    public static class Veritabani
    {
        public const string TarihBicimi = "yyyy-MM-dd";
        public const string ZamanBicimi = "yyyy-MM-dd HH:mm:ss";

        private static string _baglantiMetni;
        private static readonly object _kilit = new object();

        /// <summary>Veritabani dosyasinin tam yolu.</summary>
        public static string DosyaYolu { get; private set; }

        /// <summary>Hata gunlugu dosyasinin tam yolu.</summary>
        public static string GunlukYolu { get; private set; }

        /// <summary>Son yakalanan hatanin mesaji (kullaniciya gosterilebilir).</summary>
        public static string SonHata { get; private set; } = string.Empty;

        /// <summary>
        /// Veriyi degistiren her basarili islemden sonra tetiklenir.
        /// Otomatik yedekleyici ve bildirim motoru bunu dinler.
        /// Parametre: islem sebebi ("Ekle", "Guncelle", "Sil", "Durum", "ArsivdenCikar").
        /// </summary>
        public static event EventHandler<string> Degisti;

        private static void DegistiBildir(string sebep)
        {
            try { Degisti?.Invoke(null, sebep); }
            catch (Exception ex) { Hata("DegistiBildir", ex); }
        }

        // ==================================================================
        // Kurulum ve sema
        // ==================================================================

        /// <summary>
        /// Veritabanini bulur ya da olusturur, semayi kurar ve gerekiyorsa yukseltir.
        /// Uygulama acilirken bir kez cagrilir. Basarisizsa false doner.
        /// </summary>
        public static bool Hazirla()
        {
            try
            {
                string klasor = AppContext.BaseDirectory;
                DosyaYolu = Path.Combine(klasor, "FinansTakip.db");
                GunlukYolu = Path.Combine(klasor, "hata_kaydi.log");

                _baglantiMetni = new SqliteConnectionStringBuilder
                {
                    DataSource = DosyaYolu,
                    Mode = SqliteOpenMode.ReadWriteCreate,
                    Pooling = true
                }.ToString();

                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    // WAL kapali: tek .db dosyasi kalsin ki flash bellege kopyalamak guvenli olsun.
                    komut.CommandText =
                        "PRAGMA journal_mode = DELETE;" +
                        "PRAGMA synchronous = FULL;" +

                        "CREATE TABLE IF NOT EXISTS Kayitlar (" +
                        "  Id INTEGER PRIMARY KEY AUTOINCREMENT," +
                        "  Tarih TEXT NOT NULL," +
                        "  Tip TEXT NOT NULL," +
                        "  Baslik TEXT," +
                        "  Tutar REAL NOT NULL DEFAULT 0," +
                        "  Durum TEXT NOT NULL DEFAULT 'Bekliyor'," +
                        "  OlusturmaTarihi TEXT" +
                        ");" +

                        "CREATE TABLE IF NOT EXISTS Bildirimler (" +
                        "  Id INTEGER PRIMARY KEY AUTOINCREMENT," +
                        "  Anahtar TEXT NOT NULL UNIQUE," +
                        "  Tur TEXT NOT NULL," +
                        "  Onem INTEGER NOT NULL DEFAULT 1," +
                        "  Baslik TEXT NOT NULL," +
                        "  Mesaj TEXT," +
                        "  KayitId INTEGER NOT NULL DEFAULT 0," +
                        "  Zaman TEXT NOT NULL," +
                        "  Okundu INTEGER NOT NULL DEFAULT 0," +
                        "  Gizli INTEGER NOT NULL DEFAULT 0" +
                        ");" +

                        "CREATE TABLE IF NOT EXISTS Ayarlar (" +
                        "  Anahtar TEXT PRIMARY KEY," +
                        "  Deger TEXT" +
                        ");" +

                        "CREATE INDEX IF NOT EXISTS IX_Kayitlar_Tarih ON Kayitlar (Tarih);" +
                        "CREATE INDEX IF NOT EXISTS IX_Kayitlar_Durum ON Kayitlar (Durum);" +
                        "CREATE INDEX IF NOT EXISTS IX_Bildirimler_Zaman ON Bildirimler (Zaman);";
                    komut.ExecuteNonQuery();
                }

                SemayiYukselt();

                SonHata = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                Hata("Hazirla", ex);
                return false;
            }
        }

        /// <summary>Eski surumden gelen veritabanina yeni sutunlari ekler (veri kaybi olmadan).</summary>
        private static void SemayiYukselt()
        {
            try
            {
                var mevcut = new List<string>();
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    komut.CommandText = "PRAGMA table_info(Kayitlar);";
                    using (var okuyucu = komut.ExecuteReader())
                        while (okuyucu.Read()) mevcut.Add(okuyucu.GetString(1));
                }

                var eklenecek = new List<string>();
                if (!mevcut.Contains("OdemeTarihi")) eklenecek.Add("ALTER TABLE Kayitlar ADD COLUMN OdemeTarihi TEXT;");
                if (!mevcut.Contains("Arsiv")) eklenecek.Add("ALTER TABLE Kayitlar ADD COLUMN Arsiv INTEGER NOT NULL DEFAULT 0;");
                if (!mevcut.Contains("ArsivTarihi")) eklenecek.Add("ALTER TABLE Kayitlar ADD COLUMN ArsivTarihi TEXT;");

                if (eklenecek.Count > 0)
                {
                    using (var baglanti = Ac())
                    using (var komut = baglanti.CreateCommand())
                    {
                        komut.CommandText = string.Join(string.Empty, eklenecek);
                        komut.ExecuteNonQuery();
                    }
                }

                // Bildirimler tablosuna "Gizli" bayragi (listeden kaldirildi ama anahtar korunuyor).
                var bildirimSutunlari = new List<string>();
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    komut.CommandText = "PRAGMA table_info(Bildirimler);";
                    using (var okuyucu = komut.ExecuteReader())
                        while (okuyucu.Read()) bildirimSutunlari.Add(okuyucu.GetString(1));
                }

                if (bildirimSutunlari.Count > 0 && !bildirimSutunlari.Contains("Gizli"))
                {
                    using (var baglanti = Ac())
                    using (var komut = baglanti.CreateCommand())
                    {
                        komut.CommandText = "ALTER TABLE Bildirimler ADD COLUMN Gizli INTEGER NOT NULL DEFAULT 0;";
                        komut.ExecuteNonQuery();
                    }
                }

                // Eski kayitlarda Durum = Odendi ise arsiv bayragini tutarli hale getir.
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    komut.CommandText =
                        "UPDATE Kayitlar SET Arsiv = 1, " +
                        "  ArsivTarihi = COALESCE(ArsivTarihi, OlusturmaTarihi, Tarih || ' 00:00:00'), " +
                        "  OdemeTarihi = COALESCE(OdemeTarihi, Tarih) " +
                        "WHERE Durum = 'Odendi' AND Arsiv = 0;" +
                        "UPDATE Kayitlar SET Arsiv = 0, ArsivTarihi = NULL, OdemeTarihi = NULL " +
                        "WHERE Durum <> 'Odendi' AND Arsiv = 1;" +
                        "CREATE INDEX IF NOT EXISTS IX_Kayitlar_Arsiv ON Kayitlar (Arsiv);";
                    komut.ExecuteNonQuery();
                }
            }
            catch (Exception ex) { Hata("SemayiYukselt", ex); }
        }

        private static SqliteConnection Ac()
        {
            var b = new SqliteConnection(_baglantiMetni);
            b.Open();
            return b;
        }

        private const string SecimAlanlari =
            "SELECT Id, Tarih, Tip, Baslik, Tutar, Durum, OlusturmaTarihi, OdemeTarihi, Arsiv, ArsivTarihi FROM Kayitlar ";

        // ==================================================================
        // Okuma - aktif kayitlar
        // ==================================================================

        /// <summary>Iki tarih arasindaki AKTIF (arsivlenmemis) kayitlar.</summary>
        public static List<Kayit> AraligiGetir(DateTime baslangic, DateTime bitis)
        {
            return AraligiGetir(baslangic, bitis, false);
        }

        /// <summary>Iki tarih arasindaki kayitlar. <paramref name="arsivDahil"/> true ise odenmisler de gelir.</summary>
        public static List<Kayit> AraligiGetir(DateTime baslangic, DateTime bitis, bool arsivDahil)
        {
            var liste = new List<Kayit>();
            try
            {
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    komut.CommandText =
                        SecimAlanlari +
                        "WHERE Tarih BETWEEN $bas AND $bit " +
                        (arsivDahil ? string.Empty : "AND Arsiv = 0 ") +
                        "ORDER BY Tarih ASC, " +
                        "  CASE Durum WHEN 'Bekliyor' THEN 0 ELSE 1 END ASC, " +
                        "  Tutar DESC, Id ASC";
                    komut.Parameters.AddWithValue("$bas", Bicimle(baslangic));
                    komut.Parameters.AddWithValue("$bit", Bicimle(bitis));
                    Doldur(komut, liste);
                }
            }
            catch (Exception ex) { Hata("AraligiGetir", ex); }
            return liste;
        }

        /// <summary>Tek bir gunun TUM kayitlari (arsivdekiler dahil). Gun detay ekranini besler.</summary>
        public static List<Kayit> GunuGetir(DateTime gun)
        {
            return AraligiGetir(gun.Date, gun.Date, true);
        }

        /// <summary>
        /// Bugunden itibaren <paramref name="gunSayisi"/> gun icindeki aktif kayitlar (bugun dahil).
        /// Sag paneldeki "Yakin Zamandakiler" listesini besler.
        /// </summary>
        public static List<Kayit> Yaklasanlar(int gunSayisi)
        {
            if (gunSayisi < 0) gunSayisi = 0;
            return AraligiGetir(DateTime.Today, DateTime.Today.AddDays(gunSayisi), false);
        }

        /// <summary>Vadesi gecmis ve hala kapanmamis kayitlar (en eskiden yeniye).</summary>
        public static List<Kayit> GecmisBekleyenler()
        {
            var liste = new List<Kayit>();
            try
            {
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    komut.CommandText =
                        SecimAlanlari +
                        "WHERE Tarih < $bugun AND Arsiv = 0 AND Durum = $bekliyor " +
                        "ORDER BY Tarih ASC, Id ASC";
                    komut.Parameters.AddWithValue("$bugun", Bicimle(DateTime.Today));
                    komut.Parameters.AddWithValue("$bekliyor", Durumlar.Bekliyor);
                    Doldur(komut, liste);
                }
            }
            catch (Exception ex) { Hata("GecmisBekleyenler", ex); }
            return liste;
        }

        public static Kayit Getir(long id)
        {
            try
            {
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    komut.CommandText = SecimAlanlari + "WHERE Id = $id LIMIT 1";
                    komut.Parameters.AddWithValue("$id", id);
                    var liste = new List<Kayit>();
                    Doldur(komut, liste);
                    return liste.Count > 0 ? liste[0] : null;
                }
            }
            catch (Exception ex) { Hata("Getir", ex); return null; }
        }

        /// <summary>Baslik icinde metin arar (arsiv dahil).</summary>
        public static List<Kayit> Ara(string metin)
        {
            var liste = new List<Kayit>();
            try
            {
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    if (string.IsNullOrWhiteSpace(metin))
                    {
                        komut.CommandText = SecimAlanlari + "ORDER BY Tarih DESC LIMIT 200";
                    }
                    else
                    {
                        komut.CommandText = SecimAlanlari +
                            "WHERE Baslik LIKE $q COLLATE NOCASE ORDER BY Tarih DESC LIMIT 500";
                        komut.Parameters.AddWithValue("$q", "%" + metin.Trim() + "%");
                    }
                    Doldur(komut, liste);
                }
            }
            catch (Exception ex) { Hata("Ara", ex); }
            return liste;
        }

        // ==================================================================
        // Okuma - arsiv
        // ==================================================================

        /// <summary>Tamamlanmis / odenmis kayitlar. Arsiv ekraninin veri kaynagi.</summary>
        public static List<Kayit> ArsiviGetir(ArsivFiltre filtre)
        {
            var liste = new List<Kayit>();
            if (filtre == null) filtre = new ArsivFiltre();

            try
            {
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    var sorgu = new StringBuilder(SecimAlanlari);
                    sorgu.Append("WHERE Arsiv = 1 ");

                    string alan = filtre.TarihAlani == "Vade" ? "Tarih" : "COALESCE(OdemeTarihi, Tarih)";

                    if (filtre.Baslangic.HasValue)
                    {
                        sorgu.Append("AND date(").Append(alan).Append(") >= date($bas) ");
                        komut.Parameters.AddWithValue("$bas", Bicimle(filtre.Baslangic.Value));
                    }
                    if (filtre.Bitis.HasValue)
                    {
                        sorgu.Append("AND date(").Append(alan).Append(") <= date($bit) ");
                        komut.Parameters.AddWithValue("$bit", Bicimle(filtre.Bitis.Value));
                    }
                    if (!string.IsNullOrWhiteSpace(filtre.Tip))
                    {
                        sorgu.Append("AND Tip = $tip ");
                        komut.Parameters.AddWithValue("$tip", filtre.Tip);
                    }
                    if (!string.IsNullOrWhiteSpace(filtre.AramaMetni))
                    {
                        sorgu.Append("AND Baslik LIKE $q COLLATE NOCASE ");
                        komut.Parameters.AddWithValue("$q", "%" + filtre.AramaMetni.Trim() + "%");
                    }

                    string sirala;
                    switch (filtre.SiralamaSutunu)
                    {
                        case "Vade": sirala = "Tarih"; break;
                        case "Tutar": sirala = "Tutar"; break;
                        case "Tip": sirala = "Tip"; break;
                        case "Baslik": sirala = "Baslik COLLATE NOCASE"; break;
                        default: sirala = "COALESCE(OdemeTarihi, Tarih)"; break;
                    }
                    sorgu.Append("ORDER BY ").Append(sirala).Append(filtre.Artan ? " ASC" : " DESC").Append(", Id DESC");

                    komut.CommandText = sorgu.ToString();
                    Doldur(komut, liste);
                }
            }
            catch (Exception ex) { Hata("ArsiviGetir", ex); }
            return liste;
        }

        /// <summary>Arsiv listesinin toplamlarini cikarir.</summary>
        public static Ozet ArsivOzeti(ArsivFiltre filtre)
        {
            var o = new Ozet();
            try
            {
                foreach (var k in ArsiviGetir(filtre))
                {
                    if (!k.FinansalMi) { o.NotAdet++; continue; }
                    o.OdenenTutar += k.Tutar;
                    o.OdenenAdet++;
                }
            }
            catch (Exception ex) { Hata("ArsivOzeti", ex); }
            return o;
        }

        public static int ArsivAdedi()
        {
            return Sayi("SELECT COUNT(*) FROM Kayitlar WHERE Arsiv = 1", "ArsivAdedi");
        }

        /// <summary>Kaydi arsivden geri alir: Durum = Bekliyor, odeme bilgisi silinir.</summary>
        public static bool ArsivdenCikar(long id)
        {
            if (id <= 0) return false;
            try
            {
                lock (_kilit)
                {
                    using (var baglanti = Ac())
                    using (var komut = baglanti.CreateCommand())
                    {
                        komut.CommandText =
                            "UPDATE Kayitlar SET Durum = $bekliyor, Arsiv = 0, ArsivTarihi = NULL, " +
                            "OdemeTarihi = NULL WHERE Id = $id";
                        komut.Parameters.AddWithValue("$bekliyor", Durumlar.Bekliyor);
                        komut.Parameters.AddWithValue("$id", id);
                        if (komut.ExecuteNonQuery() <= 0) return false;
                    }
                }
                VadeBildirimleriniSil(id);
                DegistiBildir("ArsivdenCikar");
                return true;
            }
            catch (Exception ex) { Hata("ArsivdenCikar", ex); return false; }
        }

        // ==================================================================
        // Ozet ve sayimlar
        // ==================================================================

        /// <summary>Verilen aralik icin finansal ozet (arsivdekiler dahil).</summary>
        public static Ozet AraligiOzetle(DateTime baslangic, DateTime bitis)
        {
            var o = new Ozet();
            try
            {
                foreach (var k in AraligiGetir(baslangic, bitis, true))
                {
                    if (!k.FinansalMi)
                    {
                        o.NotAdet++;
                        continue;
                    }
                    if (k.OdendiMi) { o.OdenenTutar += k.Tutar; o.OdenenAdet++; }
                    else
                    {
                        o.BekleyenTutar += k.Tutar;
                        o.BekleyenAdet++;
                        if (k.Gecikmis) o.GecikmisAdet++;
                    }
                }
            }
            catch (Exception ex) { Hata("AraligiOzetle", ex); }
            return o;
        }

        public static int ToplamKayit()
        {
            return Sayi("SELECT COUNT(*) FROM Kayitlar", "ToplamKayit");
        }

        private static int Sayi(string sorgu, string nerede)
        {
            try
            {
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    komut.CommandText = sorgu;
                    object s = komut.ExecuteScalar();
                    return s == null || s == DBNull.Value ? 0 : Convert.ToInt32(s, CultureInfo.InvariantCulture);
                }
            }
            catch (Exception ex) { Hata(nerede, ex); return 0; }
        }

        // ==================================================================
        // Yazma
        // ==================================================================

        /// <summary>Yeni kayit ekler, olusan Id degerini dondurur. Hata halinde -1.</summary>
        public static long Ekle(Kayit k)
        {
            if (k == null) return -1;
            try
            {
                long id;
                lock (_kilit)
                {
                    using (var baglanti = Ac())
                    using (var komut = baglanti.CreateCommand())
                    {
                        komut.CommandText =
                            "INSERT INTO Kayitlar (Tarih, Tip, Baslik, Tutar, Durum, OlusturmaTarihi, " +
                            "OdemeTarihi, Arsiv, ArsivTarihi) " +
                            "VALUES ($tarih, $tip, $baslik, $tutar, $durum, $olusturma, " +
                            "$odeme, $arsiv, $arsivTarih); SELECT last_insert_rowid();";
                        Parametreler(komut, k);
                        komut.Parameters.AddWithValue("$olusturma", Bicimle(DateTime.Now, true));

                        object s = komut.ExecuteScalar();
                        id = s == null || s == DBNull.Value ? -1 : Convert.ToInt64(s, CultureInfo.InvariantCulture);
                        k.Id = id;
                    }
                }
                if (id > 0) DegistiBildir("Ekle");
                return id;
            }
            catch (Exception ex) { Hata("Ekle", ex); return -1; }
        }

        /// <summary>Mevcut kaydi gunceller.</summary>
        public static bool Guncelle(Kayit k)
        {
            if (k == null || k.Id <= 0) return false;
            try
            {
                bool oldu;
                bool tarihDegisti;

                lock (_kilit)
                {
                    using (var baglanti = Ac())
                    {
                        // Vade degistiyse o kayda ait eski vade uyarilari listede kalmamali.
                        string eskiTarih = null;
                        using (var oku = baglanti.CreateCommand())
                        {
                            oku.CommandText = "SELECT Tarih FROM Kayitlar WHERE Id = $id";
                            oku.Parameters.AddWithValue("$id", k.Id);
                            object s = oku.ExecuteScalar();
                            if (s != null && s != DBNull.Value) eskiTarih = Convert.ToString(s, CultureInfo.InvariantCulture);
                        }
                        tarihDegisti = eskiTarih != null && eskiTarih != Bicimle(k.Tarih);

                        using (var komut = baglanti.CreateCommand())
                        {
                            komut.CommandText =
                                "UPDATE Kayitlar SET Tarih = $tarih, Tip = $tip, Baslik = $baslik, " +
                                "Tutar = $tutar, Durum = $durum, OdemeTarihi = $odeme, " +
                                "Arsiv = $arsiv, ArsivTarihi = $arsivTarih WHERE Id = $id";
                            Parametreler(komut, k);
                            komut.Parameters.AddWithValue("$id", k.Id);
                            oldu = komut.ExecuteNonQuery() > 0;
                        }
                    }
                }

                if (oldu && tarihDegisti) VadeBildirimleriniSil(k.Id);
                if (oldu) DegistiBildir("Guncelle");
                return oldu;
            }
            catch (Exception ex) { Hata("Guncelle", ex); return false; }
        }

        public static bool Sil(long id)
        {
            if (id <= 0) return false;
            try
            {
                bool oldu;
                lock (_kilit)
                {
                    using (var baglanti = Ac())
                    using (var komut = baglanti.CreateCommand())
                    {
                        komut.CommandText = "DELETE FROM Kayitlar WHERE Id = $id";
                        komut.Parameters.AddWithValue("$id", id);
                        oldu = komut.ExecuteNonQuery() > 0;
                    }
                }
                if (oldu) DegistiBildir("Sil");
                return oldu;
            }
            catch (Exception ex) { Hata("Sil", ex); return false; }
        }

        /// <summary>
        /// Tek tikla "Odendi" / "Bekliyor" gecisi.
        /// Odendi yapilinca kayit arsive duser ve odeme tarihi bugun olarak damgalanir.
        /// </summary>
        public static bool DurumAyarla(long id, string durum)
        {
            if (id <= 0) return false;
            try
            {
                bool odendi = durum == Durumlar.Odendi;
                bool oldu;
                lock (_kilit)
                {
                    using (var baglanti = Ac())
                    using (var komut = baglanti.CreateCommand())
                    {
                        if (odendi)
                        {
                            komut.CommandText =
                                "UPDATE Kayitlar SET Durum = $durum, Arsiv = 1, " +
                                "OdemeTarihi = COALESCE(OdemeTarihi, $bugun), ArsivTarihi = $simdi " +
                                "WHERE Id = $id";
                            komut.Parameters.AddWithValue("$bugun", Bicimle(DateTime.Today));
                            komut.Parameters.AddWithValue("$simdi", Bicimle(DateTime.Now, true));
                        }
                        else
                        {
                            komut.CommandText =
                                "UPDATE Kayitlar SET Durum = $durum, Arsiv = 0, " +
                                "OdemeTarihi = NULL, ArsivTarihi = NULL WHERE Id = $id";
                        }
                        komut.Parameters.AddWithValue("$durum", odendi ? Durumlar.Odendi : Durumlar.Bekliyor);
                        komut.Parameters.AddWithValue("$id", id);
                        oldu = komut.ExecuteNonQuery() > 0;
                    }
                }
                // Bekliyor'a donen kayit yeniden aktiflesir; eski vade kilitleri kaldirilmazsa
                // bir daha hicbir vade uyarisi uretilemez.
                if (oldu && !odendi) VadeBildirimleriniSil(id);
                if (oldu) DegistiBildir("Durum");
                return oldu;
            }
            catch (Exception ex) { Hata("DurumAyarla", ex); return false; }
        }

        // ==================================================================
        // Ayarlar (kucuk anahtar/deger deposu)
        // ==================================================================

        public static string AyarOku(string anahtar, string varsayilan = null)
        {
            try
            {
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    komut.CommandText = "SELECT Deger FROM Ayarlar WHERE Anahtar = $a LIMIT 1";
                    komut.Parameters.AddWithValue("$a", anahtar ?? string.Empty);
                    object s = komut.ExecuteScalar();
                    if (s == null || s == DBNull.Value) return varsayilan;
                    return Convert.ToString(s, CultureInfo.InvariantCulture);
                }
            }
            catch (Exception ex) { Hata("AyarOku", ex); return varsayilan; }
        }

        public static void AyarYaz(string anahtar, string deger)
        {
            try
            {
                lock (_kilit)
                {
                    using (var baglanti = Ac())
                    using (var komut = baglanti.CreateCommand())
                    {
                        komut.CommandText =
                            "INSERT INTO Ayarlar (Anahtar, Deger) VALUES ($a, $d) " +
                            "ON CONFLICT(Anahtar) DO UPDATE SET Deger = excluded.Deger";
                        komut.Parameters.AddWithValue("$a", anahtar ?? string.Empty);
                        komut.Parameters.AddWithValue("$d", (object)deger ?? DBNull.Value);
                        komut.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex) { Hata("AyarYaz", ex); }
        }

        // ==================================================================
        // Bildirim deposu (BildirimMotoru kullanir)
        // ==================================================================

        /// <summary>Bildirimi ekler. Ayni Anahtar zaten varsa 0 doner (tekrar uretilmez).</summary>
        internal static long BildirimEkle(Bildirim b)
        {
            if (b == null) return 0;
            try
            {
                lock (_kilit)
                {
                    using (var baglanti = Ac())
                    using (var komut = baglanti.CreateCommand())
                    {
                        komut.CommandText =
                            "INSERT OR IGNORE INTO Bildirimler (Anahtar, Tur, Onem, Baslik, Mesaj, KayitId, Zaman, Okundu) " +
                            "VALUES ($anahtar, $tur, $onem, $baslik, $mesaj, $kayitId, $zaman, 0); " +
                            "SELECT CASE WHEN changes() = 0 THEN 0 ELSE last_insert_rowid() END;";
                        komut.Parameters.AddWithValue("$anahtar", b.Anahtar ?? Guid.NewGuid().ToString("N"));
                        komut.Parameters.AddWithValue("$tur", b.Tur.ToString());
                        komut.Parameters.AddWithValue("$onem", (int)b.Onem);
                        komut.Parameters.AddWithValue("$baslik", b.Baslik ?? string.Empty);
                        komut.Parameters.AddWithValue("$mesaj", (object)(b.Mesaj ?? string.Empty));
                        komut.Parameters.AddWithValue("$kayitId", b.KayitId);
                        komut.Parameters.AddWithValue("$zaman", Bicimle(b.Zaman == DateTime.MinValue ? DateTime.Now : b.Zaman, true));

                        object s = komut.ExecuteScalar();
                        long id = s == null || s == DBNull.Value ? 0 : Convert.ToInt64(s, CultureInfo.InvariantCulture);
                        b.Id = id;
                        return id;
                    }
                }
            }
            catch (Exception ex) { Hata("BildirimEkle", ex); return 0; }
        }

        internal static List<Bildirim> BildirimleriGetir(int limit, bool sadeceOkunmamis)
        {
            var liste = new List<Bildirim>();
            try
            {
                using (var baglanti = Ac())
                using (var komut = baglanti.CreateCommand())
                {
                    komut.CommandText =
                        "SELECT Id, Anahtar, Tur, Onem, Baslik, Mesaj, KayitId, Zaman, Okundu FROM Bildirimler " +
                        "WHERE Gizli = 0 " +
                        (sadeceOkunmamis ? "AND Okundu = 0 " : string.Empty) +
                        "ORDER BY Okundu ASC, Onem DESC, Zaman DESC LIMIT $limit";
                    komut.Parameters.AddWithValue("$limit", limit <= 0 ? 200 : limit);

                    using (var okuyucu = komut.ExecuteReader())
                    {
                        while (okuyucu.Read())
                        {
                            liste.Add(new Bildirim
                            {
                                Id = okuyucu.GetInt64(0),
                                Anahtar = okuyucu.IsDBNull(1) ? string.Empty : okuyucu.GetString(1),
                                Tur = BildirimTuruCoz(okuyucu.IsDBNull(2) ? null : okuyucu.GetString(2)),
                                Onem = (BildirimOnemi)(okuyucu.IsDBNull(3) ? 1 : okuyucu.GetInt32(3)),
                                Baslik = okuyucu.IsDBNull(4) ? string.Empty : okuyucu.GetString(4),
                                Mesaj = okuyucu.IsDBNull(5) ? string.Empty : okuyucu.GetString(5),
                                KayitId = okuyucu.IsDBNull(6) ? 0 : okuyucu.GetInt64(6),
                                Zaman = ZamanCoz(okuyucu.IsDBNull(7) ? null : okuyucu.GetString(7)),
                                Okundu = !okuyucu.IsDBNull(8) && okuyucu.GetInt32(8) != 0
                            });
                        }
                    }
                }
            }
            catch (Exception ex) { Hata("BildirimleriGetir", ex); }
            return liste;
        }

        internal static int BildirimOkunmamisSayisi()
        {
            return Sayi("SELECT COUNT(*) FROM Bildirimler WHERE Okundu = 0 AND Gizli = 0",
                        "BildirimOkunmamisSayisi");
        }

        internal static bool BildirimOkunduYap(long id)
        {
            return BildirimKomut("UPDATE Bildirimler SET Okundu = 1 WHERE Id = " +
                                 id.ToString(CultureInfo.InvariantCulture), "BildirimOkunduYap") > 0;
        }

        internal static int BildirimTumunuOkunduYap()
        {
            return BildirimKomut("UPDATE Bildirimler SET Okundu = 1 WHERE Okundu = 0 AND Gizli = 0",
                                 "BildirimTumunuOkunduYap");
        }

        /// <summary>
        /// Bildirimleri listeden kaldirir. sadeceOkunmus = true ise okunmamislar korunur.
        /// Vade / gecikme satirlari ayni zamanda tekrar-uretim kilididir (Anahtar sutunu UNIQUE);
        /// fiziksel silinirlerse ayni uyari her taramada yeniden dogar. Bu yuzden otomatik uretilen
        /// turler silinmez, yalnizca Gizli = 1 yapilarak listeden cikarilir.
        /// </summary>
        internal static int BildirimTemizle(bool sadeceOkunmus)
        {
            string kosul = sadeceOkunmus ? "AND Okundu = 1 " : string.Empty;

            int etkilenen = BildirimKomut(
                "UPDATE Bildirimler SET Gizli = 1 WHERE Gizli = 0 " + kosul +
                "AND Tur IN " + OtomatikTurler, "BildirimTemizle.Gizle");

            etkilenen += BildirimKomut(
                "DELETE FROM Bildirimler WHERE Tur NOT IN " + OtomatikTurler + " " + kosul,
                "BildirimTemizle.Sil");

            return etkilenen;
        }

        /// <summary>Vade taramasinin kendiliginden urettigi bildirim turleri.</summary>
        private const string OtomatikTurler = "('Gecikme','Bugun','Yaklasan')";

        /// <summary>
        /// Bir kaydin vade / gecikme bildirimlerini (ve tekrar-uretim kilitlerini) siler.
        /// Kayit yeniden aktiflesince uyarilarin bastan uretilebilmesi icin gereklidir.
        /// </summary>
        private static void VadeBildirimleriniSil(long kayitId)
        {
            if (kayitId <= 0) return;
            BildirimKomut("DELETE FROM Bildirimler WHERE KayitId = " +
                          kayitId.ToString(CultureInfo.InvariantCulture) +
                          " AND Tur IN " + OtomatikTurler, "VadeBildirimleriniSil");
        }

        /// <summary>Bir kayit silinince ona bagli bildirimleri de temizler.</summary>
        internal static int BildirimleriSil(long kayitId)
        {
            return BildirimKomut("DELETE FROM Bildirimler WHERE KayitId = " +
                                 kayitId.ToString(CultureInfo.InvariantCulture), "BildirimleriSil");
        }

        private static int BildirimKomut(string sorgu, string nerede)
        {
            try
            {
                lock (_kilit)
                {
                    using (var baglanti = Ac())
                    using (var komut = baglanti.CreateCommand())
                    {
                        komut.CommandText = sorgu;
                        return komut.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex) { Hata(nerede, ex); return 0; }
        }

        private static BildirimTuru BildirimTuruCoz(string s)
        {
            BildirimTuru t;
            if (!string.IsNullOrEmpty(s) && Enum.TryParse(s, true, out t)) return t;
            return BildirimTuru.Sistem;
        }

        // ==================================================================
        // Yedekleme ve disa aktarma
        // ==================================================================

        /// <summary>Veritabaninin bir kopyasini alir.</summary>
        public static bool Yedekle(string hedefDosya)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(hedefDosya)) return false;
                string klasor = Path.GetDirectoryName(hedefDosya);
                if (!string.IsNullOrEmpty(klasor) && !Directory.Exists(klasor)) Directory.CreateDirectory(klasor);

                lock (_kilit)
                {
                    // SQLite'in kendi guvenli yedekleme yolu: VACUUM INTO (tutarli anlik goruntu)
                    try
                    {
                        if (File.Exists(hedefDosya)) File.Delete(hedefDosya);
                        using (var baglanti = Ac())
                        using (var komut = baglanti.CreateCommand())
                        {
                            komut.CommandText = "VACUUM INTO $hedef;";
                            komut.Parameters.AddWithValue("$hedef", hedefDosya);
                            komut.ExecuteNonQuery();
                        }
                        return File.Exists(hedefDosya);
                    }
                    catch
                    {
                        // Son care: duz dosya kopyasi
                        File.Copy(DosyaYolu, hedefDosya, true);
                        return true;
                    }
                }
            }
            catch (Exception ex) { Hata("Yedekle", ex); return false; }
        }

        /// <summary>Verilen kayitlari Excel'in dogrudan acabildigi CSV dosyasina yazar.</summary>
        public static bool CsvyeAktar(List<Kayit> kayitlar, string hedefDosya)
        {
            try
            {
                if (kayitlar == null || string.IsNullOrWhiteSpace(hedefDosya)) return false;

                var yazi = new StringBuilder();
                yazi.AppendLine("sep=;");
                yazi.AppendLine("Vade Tarihi;Ödeme Tarihi;Tür;Açıklama;Tutar;Durum;Kapanış");

                foreach (var k in kayitlar)
                {
                    yazi.Append(Csv(k.TarihMetni)).Append(';');
                    yazi.Append(Csv(k.OdemeTarihiMetni)).Append(';');
                    yazi.Append(Csv(k.TipEtiketi)).Append(';');
                    yazi.Append(Csv(k.Ad)).Append(';');
                    yazi.Append(Csv(k.FinansalMi ? k.Tutar.ToString("#,##0.00", Tema.Tr) : string.Empty)).Append(';');
                    yazi.Append(Csv(k.DurumEtiketi)).Append(';');
                    yazi.Append(Csv(k.KapanisPerformansi));
                    yazi.AppendLine();
                }

                // Excel'in Turkce karakterleri dogru okumasi icin BOM'lu UTF-8
                File.WriteAllText(hedefDosya, yazi.ToString(), new UTF8Encoding(true));
                return true;
            }
            catch (Exception ex) { Hata("CsvyeAktar", ex); return false; }
        }

        private static string Csv(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            if (s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        // ==================================================================
        // Ic yardimcilar
        // ==================================================================

        private static string Bicimle(DateTime d, bool zamanlaBirlikte = false)
        {
            return d.ToString(zamanlaBirlikte ? ZamanBicimi : TarihBicimi, CultureInfo.InvariantCulture);
        }

        private static void Parametreler(SqliteCommand komut, Kayit k)
        {
            string tip = KayitTipleri.FinansalMi(k.Tip) || k.Tip == KayitTipleri.Not ? k.Tip : KayitTipleri.Not;
            decimal tutar = KayitTipleri.FinansalMi(tip) ? decimal.Round(k.Tutar, 2) : 0m;
            bool odendi = k.Durum == Durumlar.Odendi;

            DateTime? odemeTarihi = odendi ? (k.OdemeTarihi ?? DateTime.Today) : (DateTime?)null;
            DateTime? arsivTarihi = odendi ? (k.ArsivTarihi ?? DateTime.Now) : (DateTime?)null;

            komut.Parameters.AddWithValue("$tarih", Bicimle(k.Tarih));
            komut.Parameters.AddWithValue("$tip", tip);
            komut.Parameters.AddWithValue("$baslik", (k.Baslik ?? string.Empty).Trim());
            komut.Parameters.AddWithValue("$tutar", (double)tutar);
            komut.Parameters.AddWithValue("$durum", odendi ? Durumlar.Odendi : Durumlar.Bekliyor);
            komut.Parameters.AddWithValue("$odeme", odemeTarihi.HasValue ? (object)Bicimle(odemeTarihi.Value) : DBNull.Value);
            komut.Parameters.AddWithValue("$arsiv", odendi ? 1 : 0);
            komut.Parameters.AddWithValue("$arsivTarih", arsivTarihi.HasValue ? (object)Bicimle(arsivTarihi.Value, true) : DBNull.Value);
        }

        private static void Doldur(SqliteCommand komut, List<Kayit> hedef)
        {
            using (var okuyucu = komut.ExecuteReader())
            {
                while (okuyucu.Read())
                {
                    hedef.Add(new Kayit
                    {
                        Id = okuyucu.GetInt64(0),
                        Tarih = TarihCoz(okuyucu.IsDBNull(1) ? null : okuyucu.GetString(1)),
                        Tip = okuyucu.IsDBNull(2) ? KayitTipleri.Not : okuyucu.GetString(2),
                        Baslik = okuyucu.IsDBNull(3) ? string.Empty : okuyucu.GetString(3),
                        Tutar = okuyucu.IsDBNull(4) ? 0m : (decimal)okuyucu.GetDouble(4),
                        Durum = okuyucu.IsDBNull(5) ? Durumlar.Bekliyor : okuyucu.GetString(5),
                        OlusturmaTarihi = ZamanCoz(okuyucu.IsDBNull(6) ? null : okuyucu.GetString(6)),
                        OdemeTarihi = okuyucu.IsDBNull(7) ? (DateTime?)null : TarihCoz(okuyucu.GetString(7)),
                        Arsiv = !okuyucu.IsDBNull(8) && okuyucu.GetInt32(8) != 0,
                        ArsivTarihi = okuyucu.IsDBNull(9) ? (DateTime?)null : ZamanCoz(okuyucu.GetString(9))
                    });
                }
            }
        }

        private static DateTime TarihCoz(string s)
        {
            DateTime d;
            if (!string.IsNullOrEmpty(s) &&
                DateTime.TryParseExact(s, TarihBicimi, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d.Date;
            if (!string.IsNullOrEmpty(s) && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d.Date;
            return DateTime.Today;
        }

        private static DateTime ZamanCoz(string s)
        {
            DateTime d;
            if (!string.IsNullOrEmpty(s) &&
                DateTime.TryParseExact(s, ZamanBicimi, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d;
            if (!string.IsNullOrEmpty(s) && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d;
            return DateTime.Now;
        }

        /// <summary>Hatayi hem hafizaya hem de exe yanindaki gunluk dosyasina yazar.</summary>
        internal static void Hata(string nerede, Exception ex)
        {
            SonHata = nerede + ": " + (ex == null ? "bilinmeyen hata" : ex.Message);
            try
            {
                if (string.IsNullOrEmpty(GunlukYolu))
                    GunlukYolu = Path.Combine(AppContext.BaseDirectory, "hata_kaydi.log");

                File.AppendAllText(GunlukYolu,
                    DateTime.Now.ToString(ZamanBicimi, CultureInfo.InvariantCulture) +
                    "  [" + nerede + "]  " + (ex == null ? string.Empty : ex.ToString()) +
                    Environment.NewLine + Environment.NewLine);
            }
            catch { /* gunluk yazilamiyorsa sessizce gec */ }
        }
    }
}
