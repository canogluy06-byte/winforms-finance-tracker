using System;
using System.Globalization;

namespace FinansTakip.Core
{
    /// <summary>Veritabanindaki "Tip" sutununun alabilecegi degerler ve yardimcilari.</summary>
    public static class KayitTipleri
    {
        public const string Cek = "Cek";
        public const string Senet = "Senet";
        public const string Odeme = "Odeme";
        public const string Not = "Not";

        /// <summary>Arayuzdeki secim siralamasi ile birebir ayni sira.</summary>
        public static readonly string[] Hepsi = { Cek, Senet, Odeme, Not };

        /// <summary>Kullaniciya gosterilecek Turkce etiket.</summary>
        public static string Etiket(string tip)
        {
            switch (tip)
            {
                case Cek: return "Çek";
                case Senet: return "Senet";
                case Odeme: return "Ödeme";
                default: return "Not";
            }
        }

        /// <summary>Turkce etiketten veritabani degerine geri cevirir.</summary>
        public static string Coz(string etiket)
        {
            if (string.IsNullOrWhiteSpace(etiket)) return Not;
            switch (etiket.Trim())
            {
                case "Çek": case "Cek": return Cek;
                case "Senet": return Senet;
                case "Ödeme": case "Odeme": return Odeme;
                default: return Not;
            }
        }

        /// <summary>Tutar alani anlamli mi? (Not disindaki her sey finansaldir.)</summary>
        public static bool FinansalMi(string tip)
        {
            return tip == Cek || tip == Senet || tip == Odeme;
        }
    }

    /// <summary>Veritabanindaki "Durum" sutununun alabilecegi degerler.</summary>
    public static class Durumlar
    {
        public const string Bekliyor = "Bekliyor";
        public const string Odendi = "Odendi";

        public static string Etiket(string durum)
        {
            return durum == Odendi ? "Ödendi" : "Bekliyor";
        }

        /// <summary>Tipe gore dogru fiil: finansal ise "Odendi", not ise "Tamamlandi".</summary>
        public static string Etiket(string durum, string tip)
        {
            if (durum != Odendi) return KayitTipleri.FinansalMi(tip) ? "Bekliyor" : "Açık";
            return KayitTipleri.FinansalMi(tip) ? "Ödendi" : "Tamamlandı";
        }
    }

    /// <summary>Tek bir takvim kaydi. Kayitlar tablosunun birebir karsiligi.</summary>
    public sealed class Kayit
    {
        public long Id { get; set; }
        public DateTime Tarih { get; set; } = DateTime.Today;
        public string Tip { get; set; } = KayitTipleri.Not;
        public string Baslik { get; set; } = string.Empty;
        public decimal Tutar { get; set; }
        public string Durum { get; set; } = Durumlar.Bekliyor;
        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;

        /// <summary>Kaydin fiilen odendigi / tamamlandigi an. Bekleyen kayitlarda null.</summary>
        public DateTime? OdemeTarihi { get; set; }

        /// <summary>Arsive dustu mu? Odendi/Tamamlandi isaretlenen her kayit arsive duser.</summary>
        public bool Arsiv { get; set; }

        /// <summary>Arsive dusme ani.</summary>
        public DateTime? ArsivTarihi { get; set; }

        public bool FinansalMi => KayitTipleri.FinansalMi(Tip);
        public bool OdendiMi => Durum == Durumlar.Odendi;

        /// <summary>Odendi/Tamamlandi ile ayni anlama gelir; okunurluk icin.</summary>
        public bool Tamamlandi => OdendiMi;

        /// <summary>Bugunden itibaren kalan gun. Negatif ise vade gecmis demektir.</summary>
        public int KalanGun => (Tarih.Date - DateTime.Today).Days;

        /// <summary>Vadesi gecmis ve hala bekleyen kayit.</summary>
        public bool Gecikmis => !OdendiMi && KalanGun < 0;

        /// <summary>Vadesine 3 gun veya daha az kalmis, henuz kapanmamis kayit.</summary>
        public bool Kritik => !OdendiMi && KalanGun >= 0 && KalanGun <= 3;

        public string TipEtiketi => KayitTipleri.Etiket(Tip);
        public string DurumEtiketi => Durumlar.Etiket(Durum, Tip);

        /// <summary>Baslik bos ise tip etiketine duser. Listelerde hep bunu kullan.</summary>
        public string Ad => string.IsNullOrWhiteSpace(Baslik) ? TipEtiketi : Baslik.Trim();

        /// <summary>"12.500,00 ₺" seklinde. Finansal degilse bos dizge.</summary>
        public string TutarMetni => FinansalMi ? Tutar.ToString("#,##0.00", Tema.Tr) + " ₺" : string.Empty;

        public string TarihMetni => Tarih.ToString("dd.MM.yyyy", Tema.Tr);

        /// <summary>Odendigi tarih; yoksa "—".</summary>
        public string OdemeTarihiMetni =>
            OdemeTarihi.HasValue ? OdemeTarihi.Value.ToString("dd.MM.yyyy", Tema.Tr) : "—";

        /// <summary>Vadesinden kac gun once/sonra kapatildi? "3 gün erken", "2 gün geç", "Gününde".</summary>
        public string KapanisPerformansi
        {
            get
            {
                if (!OdemeTarihi.HasValue) return "—";
                int fark = (OdemeTarihi.Value.Date - Tarih.Date).Days;
                if (fark == 0) return "Gününde";
                if (fark < 0) return (-fark) + " gün erken";
                return fark + " gün geç";
            }
        }

        /// <summary>Takvim kutusunda tek satirda gorunecek ozet.</summary>
        public string OzetMetni => FinansalMi ? Ad + "  " + TutarMetni : Ad;

        /// <summary>"3 gün kaldı", "Bugün", "2 gün gecikti" gibi insan okur metin.</summary>
        public string VadeMetni
        {
            get
            {
                int g = KalanGun;
                if (g == 0) return "Bugün";
                if (g == 1) return "Yarın";
                if (g > 1) return g + " gün kaldı";
                if (g == -1) return "1 gün gecikti";
                return (-g) + " gün gecikti";
            }
        }

        public Kayit Kopyala()
        {
            return new Kayit
            {
                Id = Id,
                Tarih = Tarih,
                Tip = Tip,
                Baslik = Baslik,
                Tutar = Tutar,
                Durum = Durum,
                OlusturmaTarihi = OlusturmaTarihi,
                OdemeTarihi = OdemeTarihi,
                Arsiv = Arsiv,
                ArsivTarihi = ArsivTarihi
            };
        }
    }

    /// <summary>Arsiv ekranindaki filtreleme secenekleri.</summary>
    public sealed class ArsivFiltre
    {
        /// <summary>null = sinir yok. Hangi alana bakilacagi <see cref="TarihAlani"/> ile belirlenir.</summary>
        public DateTime? Baslangic { get; set; }
        public DateTime? Bitis { get; set; }

        /// <summary>"Vade" ya da "Odeme" - filtrenin hangi tarihe bakacagi.</summary>
        public string TarihAlani { get; set; } = "Odeme";

        /// <summary>null / bos = tum turler.</summary>
        public string Tip { get; set; }

        public string AramaMetni { get; set; }

        /// <summary>"Odeme", "Vade", "Tutar", "Tip", "Baslik"</summary>
        public string SiralamaSutunu { get; set; } = "Odeme";
        public bool Artan { get; set; }
    }
}
