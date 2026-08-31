using System;
using System.Drawing;
using System.IO;
using System.Reflection;

namespace FinansTakip.Core
{
    /// <summary>
    /// Exe icine gomulu marka varliklari (logo, ikon).
    /// Tek dosya yayinda bile disaridan dosya aramaz.
    /// </summary>
    public static class Varliklar
    {
        private static Image _logo;
        private static Icon _ikon;
        private static bool _logoDenendi;
        private static bool _ikonDenendi;

        /// <summary>ACME MUHENDISLIK yatay logosu (beyaz yazi + turuncu simsek, seffaf zemin).</summary>
        public static Image Logo
        {
            get
            {
                if (!_logoDenendi)
                {
                    _logoDenendi = true;
                    _logo = GorselYukle("FinansTakip.Assets.acme_logo.png");
                }
                return _logo;
            }
        }

        /// <summary>Uygulama ikonu (form ve gorev cubugu icin).</summary>
        public static Icon Ikon
        {
            get
            {
                if (!_ikonDenendi)
                {
                    _ikonDenendi = true;
                    try
                    {
                        using (var akis = Akis("FinansTakip.Assets.app.ico"))
                        {
                            if (akis != null) _ikon = new Icon(akis);
                        }
                    }
                    catch (Exception ex) { Veritabani.Hata("Varliklar.Ikon", ex); }
                }
                return _ikon;
            }
        }

        private static Image GorselYukle(string ad)
        {
            try
            {
                using (var akis = Akis(ad))
                {
                    if (akis == null) return null;
                    // Akis kapaninca gorsel bozulmasin diye bellege kopyalanir.
                    using (var bellek = new MemoryStream())
                    {
                        akis.CopyTo(bellek);
                        bellek.Position = 0;
                        return Image.FromStream(bellek);
                    }
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("Varliklar.GorselYukle:" + ad, ex);
                return null;
            }
        }

        private static Stream Akis(string ad)
        {
            var derleme = Assembly.GetExecutingAssembly();
            var akis = derleme.GetManifestResourceStream(ad);
            if (akis != null) return akis;

            // Ad esleseme durumunda son care: sonu benzeyen ilk kaynagi bul.
            foreach (var k in derleme.GetManifestResourceNames())
            {
                if (k.EndsWith(ad.Substring(ad.LastIndexOf('.', ad.LastIndexOf('.') - 1) + 1), StringComparison.OrdinalIgnoreCase))
                    return derleme.GetManifestResourceStream(k);
            }
            return null;
        }
    }
}
