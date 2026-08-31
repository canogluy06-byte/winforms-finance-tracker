using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;

namespace FinansTakip.Core
{
    /// <summary>
    /// Uygulamanin tek renk / tipografi / cizim kaynagi.
    /// Hicbir formda sabit renk yazilmaz, hepsi buradan alinir.
    /// </summary>
    public static class Tema
    {
        public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        // ---------- Zemin ve yuzeyler ----------
        public static readonly Color ArkaPlan = ColorTranslator.FromHtml("#F5F6F8");      // Soft gumus
        public static readonly Color Kutu = ColorTranslator.FromHtml("#FFFFFF");
        public static readonly Color KutuHover = ColorTranslator.FromHtml("#ECEFF3");
        public static readonly Color KutuDisAy = ColorTranslator.FromHtml("#FAFBFC");     // Onceki/sonraki ayin gunleri
        public static readonly Color KutuHaftaSonu = ColorTranslator.FromHtml("#FBFCFD");
        public static readonly Color Cizgi = ColorTranslator.FromHtml("#E4E7EC");
        public static readonly Color PanelZemin = ColorTranslator.FromHtml("#EFF1F4");

        // ---------- Tipografi renkleri ----------
        public static readonly Color Metin = ColorTranslator.FromHtml("#2D3436");         // Koyu antrasit
        public static readonly Color MetinSoluk = ColorTranslator.FromHtml("#8A9299");
        public static readonly Color MetinCokSoluk = ColorTranslator.FromHtml("#B6BDC4");
        public static readonly Color MetinTers = ColorTranslator.FromHtml("#FFFFFF");

        // ---------- Durum / uyari renkleri ----------
        public static readonly Color Kritik = ColorTranslator.FromHtml("#FF6B6B");        // Pastel mercan
        public static readonly Color KritikKoyu = ColorTranslator.FromHtml("#E55039");    // Vadesi gecmis
        public static readonly Color Tamam = ColorTranslator.FromHtml("#10AC84");         // Nane yesili
        public static readonly Color Bilgi = ColorTranslator.FromHtml("#54A0FF");         // Bebek mavisi
        public static readonly Color Bugun = ColorTranslator.FromHtml("#FDCB6E");         // Altin sarisi
        public static readonly Color Uyari = ColorTranslator.FromHtml("#FF9F43");         // Yaklasan
        public static readonly Color Notr = ColorTranslator.FromHtml("#A4B0BE");          // Uzak vade

        // ---------- Marka (ACME) ----------
        public static readonly Color MarkaSiyah = ColorTranslator.FromHtml("#0E0E10");
        public static readonly Color MarkaSiyah2 = ColorTranslator.FromHtml("#1E1E22");
        public static readonly Color MarkaTuruncu = ColorTranslator.FromHtml("#FFA51F");
        public static readonly Color MarkaSari = ColorTranslator.FromHtml("#FFC93C");

        // ---------- Fontlar ----------
        public static readonly Font FontDev = new Font("Segoe UI", 17F, FontStyle.Bold);
        public static readonly Font FontBaslik = new Font("Segoe UI", 13.5F, FontStyle.Bold);
        public static readonly Font FontAltBaslik = new Font("Segoe UI", 10.5F, FontStyle.Regular);
        public static readonly Font FontGovde = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        public static readonly Font FontGovdeKalin = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        public static readonly Font FontKucuk = new Font("Segoe UI", 8.25F, FontStyle.Regular);
        public static readonly Font FontKucukKalin = new Font("Segoe UI", 8.25F, FontStyle.Bold);
        public static readonly Font FontMini = new Font("Segoe UI", 7.5F, FontStyle.Regular);
        public static readonly Font FontGunNo = new Font("Segoe UI", 13F, FontStyle.Bold);
        public static readonly Font FontGunNoKucuk = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        public static readonly Font FontHaftaBasligi = new Font("Segoe UI", 9F, FontStyle.Bold);
        public static readonly Font FontTutar = new Font("Segoe UI", 11F, FontStyle.Bold);

        // ---------- Metin cizim formatlari ----------
        public static readonly StringFormat SolOrta = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };

        public static readonly StringFormat SagOrta = new StringFormat
        {
            Alignment = StringAlignment.Far,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };

        public static readonly StringFormat OrtaOrta = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };

        // ---------- Cizim yardimcilari ----------

        /// <summary>Kose yaricapli dikdortgen yolu uretir. Cagiran dispose etmelidir.</summary>
        public static GraphicsPath YuvarlatilmisYol(RectangleF r, float yaricap)
        {
            var yol = new GraphicsPath();
            if (r.Width <= 0 || r.Height <= 0) { yol.AddRectangle(r); return yol; }

            float y = Math.Max(0f, Math.Min(yaricap, Math.Min(r.Width, r.Height) / 2f));
            if (y <= 0.1f) { yol.AddRectangle(r); return yol; }

            float c = y * 2f;
            yol.AddArc(r.X, r.Y, c, c, 180, 90);
            yol.AddArc(r.Right - c, r.Y, c, c, 270, 90);
            yol.AddArc(r.Right - c, r.Bottom - c, c, c, 0, 90);
            yol.AddArc(r.X, r.Bottom - c, c, c, 90, 90);
            yol.CloseFigure();
            return yol;
        }

        public static void YuvarlatilmisDoldur(Graphics g, RectangleF r, float yaricap, Color renk)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var yol = YuvarlatilmisYol(r, yaricap))
            using (var f = new SolidBrush(renk))
                g.FillPath(f, yol);
        }

        public static void YuvarlatilmisCerceve(Graphics g, RectangleF r, float yaricap, Color renk, float kalinlik)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            var ic = new RectangleF(r.X + kalinlik / 2f, r.Y + kalinlik / 2f,
                                    Math.Max(0, r.Width - kalinlik), Math.Max(0, r.Height - kalinlik));
            using (var yol = YuvarlatilmisYol(ic, yaricap))
            using (var p = new Pen(renk, kalinlik))
            {
                p.Alignment = PenAlignment.Center;
                g.DrawPath(p, yol);
            }
        }

        /// <summary>
        /// Kutunun alt ve sag tarafina yumusak, seffaf gri golge cizer.
        /// Katman sayisi arttikca golge yumusar ama cizim maliyeti artar.
        /// </summary>
        public static void GolgeCiz(Graphics g, RectangleF govde, float yaricap, int derinlik = 4, int enUstAlfa = 34)
        {
            if (govde.Width <= 0 || govde.Height <= 0) return;
            var eskiMod = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            for (int i = derinlik; i >= 1; i--)
            {
                int alfa = (int)(enUstAlfa * (1.0 - (i - 1) / (double)derinlik) / derinlik * 1.9);
                if (alfa < 2) continue;

                var r = new RectangleF(govde.X - i * 0.35f, govde.Y + i * 0.55f,
                                       govde.Width + i * 0.7f, govde.Height + i * 0.35f);
                using (var yol = YuvarlatilmisYol(r, yaricap + i * 0.4f))
                using (var f = new SolidBrush(Color.FromArgb(alfa, 0, 0, 0)))
                    g.FillPath(f, yol);
            }

            g.SmoothingMode = eskiMod;
        }

        /// <summary>Iki rengi t orani ile karistirir (0 = a, 1 = b). Hover animasyonunun kalbi.</summary>
        public static Color Karistir(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static Color Koyulastir(Color c, float oran)
        {
            return Karistir(c, Color.FromArgb(c.A, 0, 0, 0), oran);
        }

        public static Color Aciklastir(Color c, float oran)
        {
            return Karistir(c, Color.FromArgb(c.A, 255, 255, 255), oran);
        }

        /// <summary>Rengi verilen alfa degeri ile dondurur.</summary>
        public static Color Saydam(Color c, int alfa)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alfa)), c.R, c.G, c.B);
        }

        /// <summary>Yumusak hizlanma egrisi (ease-out cubic).</summary>
        public static float Yumusat(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            float u = 1f - t;
            return 1f - u * u * u;
        }

        // ---------- Anlamsal renkler ----------

        /// <summary>Bir kaydin durum + aciliyetine gore ana rengi.</summary>
        public static Color KayitRengi(Kayit k)
        {
            if (k == null) return Notr;
            if (!k.FinansalMi) return Bilgi;            // Not / hatirlatici -> bebek mavisi
            if (k.OdendiMi) return Tamam;               // Tamamlanmis -> nane yesili
            if (k.Gecikmis) return KritikKoyu;          // Vadesi gecmis
            int g = k.KalanGun;
            if (g <= 3) return Kritik;                  // Son 3 gun -> pastel mercan
            if (g <= 10) return Uyari;                  // Yaklasiyor -> amber
            return Notr;                                // Uzak vade -> notr
        }

        /// <summary>Kaydin kisa durum rozeti metni.</summary>
        public static string RozetMetni(Kayit k)
        {
            if (k == null) return string.Empty;
            if (!k.FinansalMi) return "NOT";
            if (k.OdendiMi) return "ÖDENDİ";
            if (k.Gecikmis) return "GECİKTİ";
            if (k.KalanGun <= 3) return "ACİL";
            return "BEKLİYOR";
        }

        public static string ParaBicimle(decimal tutar)
        {
            return tutar.ToString("#,##0.00", Tr) + " ₺";
        }

        /// <summary>Kisa para gosterimi: 12500 -> 12,5 B ; 1250000 -> 1,25 M</summary>
        public static string ParaKisa(decimal tutar)
        {
            decimal m = Math.Abs(tutar);
            if (m >= 1000000m) return (tutar / 1000000m).ToString("#,##0.##", Tr) + " M ₺";
            if (m >= 1000m) return (tutar / 1000m).ToString("#,##0.#", Tr) + " B ₺";
            return tutar.ToString("#,##0.##", Tr) + " ₺";
        }

        // ---------- Bilesik cizim yardimcilari ----------

        /// <summary>Golge + zemin dolgusunu tek cagrida yapar (kart / kutu govdesi).</summary>
        public static void KartCiz(Graphics g, RectangleF govde, float yaricap, Color zemin,
                                   int golgeDerinligi = 4, int golgeAlfa = 34)
        {
            if (govde.Width <= 0 || govde.Height <= 0) return;
            if (golgeDerinligi > 0) GolgeCiz(g, govde, yaricap, golgeDerinligi, golgeAlfa);
            YuvarlatilmisDoldur(g, govde, yaricap, zemin);
        }

        /// <summary>
        /// Kartin sol kenarindaki durum seridi: sadece SOL koseleri yuvarlak.
        /// </summary>
        public static void SolSeritCiz(Graphics g, RectangleF govde, float genislik, float yaricap, Color renk)
        {
            if (govde.Width <= 0 || govde.Height <= 0 || genislik <= 0) return;

            var serit = new RectangleF(govde.X, govde.Y, Math.Min(genislik, govde.Width), govde.Height);

            // Graphics.Clip GET'i her cagrida yeni bir Region uretir ve sahipligi cagirana verir.
            // Save/Restore kullanildiginda getter hic cagrilmaz, dolayisiyla HRGN sizintisi olmaz.
            GraphicsState durum = g.Save();
            try
            {
                using (var tam = YuvarlatilmisYol(govde, yaricap))
                using (var kirpma = new Region(tam))
                using (var f = new SolidBrush(renk))
                {
                    g.IntersectClip(kirpma);
                    g.FillRectangle(f, serit);
                }
            }
            finally { g.Restore(durum); }
        }

        /// <summary>
        /// Dolgulu yuvarlak rozet cizer ("ÖDENDİ", "3", "ACİL" gibi).
        /// Cizilen rozetin genisligini dondurur.
        /// </summary>
        public static float RozetCiz(Graphics g, string metin, Font font, Color zemin, Color yaziRengi,
                                     float x, float ortaY, float icBosluk = 7f, float yukseklik = 17f)
        {
            if (string.IsNullOrEmpty(metin)) return 0f;

            SizeF olcu = g.MeasureString(metin, font);
            float genislik = olcu.Width + icBosluk * 2f;
            var alan = new RectangleF(x, ortaY - yukseklik / 2f, genislik, yukseklik);

            YuvarlatilmisDoldur(g, alan, yukseklik / 2f, zemin);
            using (var f = new SolidBrush(yaziRengi))
                g.DrawString(metin, font, f, alan, OrtaOrta);

            return genislik;
        }

        /// <summary>Renkli daire icinde tek karakterlik simge cizer.</summary>
        public static void SimgeDairesi(Graphics g, string simge, Font font, Color zemin, Color yaziRengi,
                                        RectangleF alan)
        {
            if (alan.Width <= 0 || alan.Height <= 0) return;
            using (var f = new SolidBrush(zemin))
                g.FillEllipse(f, alan);
            if (string.IsNullOrEmpty(simge)) return;
            using (var f = new SolidBrush(yaziRengi))
                g.DrawString(simge, font, f, alan, OrtaOrta);
        }

        /// <summary>Metni verilen genislige sigacak sekilde "..." ile kisaltir.</summary>
        public static string Kisalt(Graphics g, string metin, Font font, float genislik)
        {
            if (string.IsNullOrEmpty(metin) || genislik <= 0) return string.Empty;
            if (g.MeasureString(metin, font).Width <= genislik) return metin;

            for (int i = metin.Length - 1; i > 0; i--)
            {
                string deneme = metin.Substring(0, i).TrimEnd() + "…";
                if (g.MeasureString(deneme, font).Width <= genislik) return deneme;
            }
            return "…";
        }

        /// <summary>Cift arabellek + yumusak cizim ayarlarini tek satirda uygular.</summary>
        public static void CizimKalitesi(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
        }

        /// <summary>Bir kontrole cift arabellek acar (titremeyi onler).</summary>
        public static void CiftArabellek(Control c)
        {
            try
            {
                typeof(Control).GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.SetValue(c, true, null);
            }
            catch { /* kritik degil */ }
        }
    }
}
