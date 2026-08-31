using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using FinansTakip.Core;

namespace FinansTakip.Controls
{
    /// <summary>
    /// Takvim izgarasindaki tek bir gun kutusu.
    /// Tum cizim elle yapilir; hicbir alt kontrol barindirmaz.
    /// </summary>
    public sealed class DayBox : UserControl
    {
        // ---------- Cizim sabitleri ----------
        private const float KoseYaricapi = 8f;      // govde kose yaricapi
        private const float GolgeBosluk = 3f;       // golgeye ayrilan dis bosluk
        private const float YanBosluk = 8f;         // sol / sag ic bosluk
        private const float SatirYuksekligi = 19f;  // tek kayit satiri
        private const float SatirBosluk = 2f;       // satirlar arasi dikey nefes
        private const float SatirYaricapi = 5f;     // kayit satiri zemin yaricapi
        private const float SeritGenisligi = 3.5f;  // soldaki renkli dikey serit
        private const float SeritYaricapi = 2f;     // seridin kose yaricapi
        private const float NotYuksekligi = 12f;    // "+N kayit daha" satiri
        private const float NoktaCapi = 6f;         // dar kutuda kullanilan nokta
        private const float NoktaAraligi = 9f;      // nokta baslangiclari arasi mesafe
        private const int EnFazlaNokta = 5;         // dar kutuda cizilecek nokta siniri
        private const float UstSeritYuksekligi = 3f;// bugun kutusunun ust seridi
        private const float IpucuKutusu = 12f;      // hover'daki "+" ipucu alani
        private const int DarYukseklik = 46;        // bu degerin altinda ozet mod
        private const int DarGenislik = 78;         // bu degerin altinda kucuk gun no fontu

        // ---------- Animasyon ----------
        private const int TikAraligi = 15;          // ms
        private const float Adim = 0.16f;           // her tikte hedefe yaklasma miktari
        private const float Esik = 0.004f;          // bu farkin altinda timer durur
        private const float BasiliHedef = 0.35f;    // fare basiliyken geri cekilme

        private readonly System.Windows.Forms.Timer _zamanlayici;
        private float _hedef;
        private float _ilerleme;
        private Color _suAnkiZemin;

        // ---------- Veri ----------
        private readonly List<Kayit> _kayitlar = new List<Kayit>();
        private List<(RectangleF alan, Kayit kayit)> _satirlar = new List<(RectangleF alan, Kayit kayit)>();
        private bool _secili;

        public DayBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            Tarih = DateTime.Today;
            AyDisi = false;
            BugunMu = true;

            BackColor = Tema.ArkaPlan;   // saydam degil: golge dogru zeminde erisin
            Cursor = Cursors.Hand;
            TabStop = false;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            Dock = DockStyle.Fill;
            AccessibleRole = AccessibleRole.PushButton;

            _suAnkiZemin = Tema.Kutu;

            _zamanlayici = new System.Windows.Forms.Timer();
            _zamanlayici.Interval = TikAraligi;
            _zamanlayici.Tick += Zamanlayici_Tik;
        }

        // ------------------------------------------------------------------
        // Genel arayuz
        // ------------------------------------------------------------------

        /// <summary>Bu kutunun temsil ettigi gun.</summary>
        public DateTime Tarih { get; private set; }

        /// <summary>Gosterilen ayin disindaki (onceki/sonraki ay) bir gun mu?</summary>
        public bool AyDisi { get; private set; }

        /// <summary>Sistem tarihiyle ayni gun mu?</summary>
        public bool BugunMu { get; private set; }

        /// <summary>Kullanicinin sectigi gun kutusu mu?</summary>
        public bool Secili
        {
            get { return _secili; }
            set
            {
                if (_secili == value) return;
                _secili = value;
                Invalidate();
            }
        }

        /// <summary>Bu gune ait kayitlar. Liste dogrudan degistirilmemeli, Ayarla kullanilmali.</summary>
        public List<Kayit> Kayitlar
        {
            get { return _kayitlar; }
        }

        /// <summary>Bos alana cift tiklandi (yeni kayit).</summary>
        public event EventHandler<DateTime> GunCiftTiklandi;

        /// <summary>Kutuya tek tiklandi (secim).</summary>
        public event EventHandler<DateTime> GunTiklandi;

        /// <summary>Bir kayit satirina cift tiklandi (duzenleme).</summary>
        public event EventHandler<Kayit> KayitCiftTiklandi;

        /// <summary>Bir kayit satirina sag tiklandi (baglam menusu MainForm tarafinda acilir).</summary>
        public event EventHandler<Kayit> KayitSagTiklandi;

        /// <summary>
        /// Kutuyu yeni gun ve kayit listesiyle doldurur.
        /// Izgara her ay degisiminde bu metodu 42 kez cagirir; bu yuzden hata halinde
        /// kullaniciya pencere acilmaz, sadece gunluge yazilir.
        /// </summary>
        public void Ayarla(DateTime tarih, bool ayDisi, List<Kayit> kayitlar)
        {
            try
            {
                Tarih = tarih.Date;
                AyDisi = ayDisi;
                BugunMu = Tarih == DateTime.Today;

                _kayitlar.Clear();
                if (kayitlar != null) _kayitlar.AddRange(kayitlar);

                // Eski vurus alanlari gecersiz kaldi; yeni cizime kadar bos kalsin.
                _satirlar = new List<(RectangleF alan, Kayit kayit)>();

                AccessibleName = Tarih.ToString("d MMMM yyyy", Tema.Tr);
                AccessibleDescription = _kayitlar.Count == 0
                    ? "Kayıt yok"
                    : _kayitlar.Count + " kayıt";

                ZeminHesapla();
                Invalidate();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("DayBox.Ayarla", ex);
            }
        }

        /// <summary>
        /// MainForm'un ToolTip'ine verilecek metin.
        /// Kayit yoksa bos dizge doner (ToolTip gosterilmez).
        /// Kapanmis kayitlarda odeme tarihi de yazilir: "(Ödendi · 21.08.2026)".
        /// </summary>
        public string IpucuMetni()
        {
            try
            {
                if (_kayitlar.Count == 0) return string.Empty;

                var yazi = new StringBuilder();
                for (int i = 0; i < _kayitlar.Count; i++)
                {
                    var k = _kayitlar[i];
                    if (k == null) continue;
                    if (yazi.Length > 0) yazi.Append(Environment.NewLine);

                    yazi.Append("• ").Append(Ad(k));
                    if (k.FinansalMi) yazi.Append(" — ").Append(Tema.ParaBicimle(k.Tutar));

                    yazi.Append(" (").Append(k.DurumEtiketi);
                    if (k.OdendiMi && k.OdemeTarihi.HasValue)
                        yazi.Append(" · ").Append(k.OdemeTarihiMetni);
                    yazi.Append(')');
                }
                return yazi.ToString();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("DayBox.IpucuMetni", ex);
                return string.Empty;
            }
        }

        // ------------------------------------------------------------------
        // Hover animasyonu
        // ------------------------------------------------------------------

        /// <summary>Hafta sonu sutunlari kendi taban zeminini kullanir.</summary>
        private bool HaftaSonu
        {
            get { return Tarih.DayOfWeek == DayOfWeek.Saturday || Tarih.DayOfWeek == DayOfWeek.Sunday; }
        }

        private Color TabanZemin
        {
            get
            {
                if (AyDisi) return Tema.KutuDisAy;
                return HaftaSonu ? Tema.KutuHaftaSonu : Tema.Kutu;
            }
        }

        private void ZeminHesapla()
        {
            _suAnkiZemin = Tema.Karistir(TabanZemin, Tema.KutuHover, Tema.Yumusat(_ilerleme));
        }

        private void HedefAyarla(float hedef)
        {
            if (hedef < 0f) hedef = 0f;
            if (hedef > 1f) hedef = 1f;
            _hedef = hedef;

            if (Math.Abs(_hedef - _ilerleme) < Esik)
            {
                _ilerleme = _hedef;
                ZeminHesapla();
                Invalidate();
                return;
            }

            if (!_zamanlayici.Enabled) _zamanlayici.Start();
        }

        private void Zamanlayici_Tik(object gonderen, EventArgs e)
        {
            try
            {
                float fark = _hedef - _ilerleme;
                if (Math.Abs(fark) < Esik)
                {
                    _ilerleme = _hedef;
                    _zamanlayici.Stop();          // bosta CPU yakma
                }
                else
                {
                    float adim = Math.Min(Adim, Math.Abs(fark));
                    _ilerleme += fark < 0f ? -adim : adim;
                    if (_ilerleme < 0f) _ilerleme = 0f;
                    if (_ilerleme > 1f) _ilerleme = 1f;
                }

                ZeminHesapla();
                Invalidate();
            }
            catch (Exception ex)
            {
                _zamanlayici.Stop();
                Veritabani.Hata("DayBox.Zamanlayici_Tik", ex);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            HedefAyarla(1f);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            HedefAyarla(0f);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            HedefAyarla(BasiliHedef);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool icerde = e != null && ClientRectangle.Contains(e.Location);
            HedefAyarla(icerde ? 1f : 0f);
        }

        // ------------------------------------------------------------------
        // Etkilesim
        // ------------------------------------------------------------------

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e == null) return;

            try
            {
                if (e.Button == MouseButtons.Right)
                {
                    var k = SatirBul(e.Location);
                    if (k != null)
                    {
                        var olay = KayitSagTiklandi;
                        if (olay != null) olay(this, k);
                    }
                    else
                    {
                        var olay = GunTiklandi;
                        if (olay != null) olay(this, Tarih);
                    }
                    return;
                }

                if (e.Button == MouseButtons.Left)
                {
                    var olay = GunTiklandi;
                    if (olay != null) olay(this, Tarih);
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("DayBox.OnMouseClick", ex);
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e == null || e.Button != MouseButtons.Left) return;

            try
            {
                var k = SatirBul(e.Location);
                if (k != null)
                {
                    var olay = KayitCiftTiklandi;
                    if (olay != null) olay(this, k);
                }
                else
                {
                    var olay = GunCiftTiklandi;
                    if (olay != null) olay(this, Tarih);
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("DayBox.OnMouseDoubleClick", ex);
            }
        }

        /// <summary>Verilen noktanin altindaki kayit satiri; yoksa null.</summary>
        private Kayit SatirBul(Point p)
        {
            var liste = _satirlar;
            if (liste == null || liste.Count == 0) return null;

            for (int i = 0; i < liste.Count; i++)
            {
                if (liste[i].alan.Contains(p.X, p.Y)) return liste[i].kayit;
            }
            return null;
        }

        // ------------------------------------------------------------------
        // Cizim
        // ------------------------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var yeniSatirlar = new List<(RectangleF alan, Kayit kayit)>();

            try
            {
                var g = e.Graphics;
                Tema.CizimKalitesi(g);

                float yumusak = Tema.Yumusat(_ilerleme);
                ZeminHesapla();

                // 1) Govde: golgeye yer birak, hover'da 1,5 px yukari kalk
                var govde = new RectangleF(
                    ClientRectangle.X + GolgeBosluk,
                    ClientRectangle.Y + GolgeBosluk - yumusak * 1.5f,
                    ClientRectangle.Width - GolgeBosluk * 2f,
                    ClientRectangle.Height - GolgeBosluk * 2f);

                if (govde.Width < 8f || govde.Height < 8f) return;

                // 2) Yumusak alt/sag golge (hover'da 4 -> 7 derinlesir)
                int derinlik = (int)Math.Round(4f + yumusak * 3f);
                Tema.GolgeCiz(g, govde, KoseYaricapi, derinlik, 34);

                // 3) Zemin (hafta sonu / ay disi tonlari TabanZemin icinde)
                Tema.YuvarlatilmisDoldur(g, govde, KoseYaricapi, _suAnkiZemin);

                // 4) Secili kutunun cok hafif turuncu tonu (cerceveden once)
                if (Secili)
                    Tema.YuvarlatilmisDoldur(g, govde, KoseYaricapi, Tema.Saydam(Tema.MarkaTuruncu, 14));

                // 5) Bugun: ust kenarda yalnizca ust koseleri yuvarlak altin serit
                if (BugunMu)
                    UstSeritCiz(g, govde, UstSeritYuksekligi, KoseYaricapi, Tema.Bugun);

                // 6) Cerceve — oncelik: secili > bugun > normal
                if (Secili)
                    Tema.YuvarlatilmisCerceve(g, govde, KoseYaricapi, Tema.MarkaTuruncu, 2f);
                else if (BugunMu)
                    Tema.YuvarlatilmisCerceve(g, govde, KoseYaricapi, Tema.Bugun, 2.2f);
                else
                    Tema.YuvarlatilmisCerceve(g, govde, KoseYaricapi, Tema.Cizgi, 1f);

                // 7) Gun numarasi (sag ust)
                RectangleF gunAlani = GunNumarasiCiz(g, govde);

                if (_kayitlar.Count == 0)
                {
                    // Bos kutu temiz kalir; yalnizca hover'da "buraya ekleyebilirsin" ipucu belirir.
                    IpucuIsaretiCiz(g, govde, yumusak);
                    return;
                }

                // 8) Cok dar kutu: sadece renkli noktalar
                if (Height < DarYukseklik)
                {
                    NoktalariCiz(g, govde, gunAlani);
                    return;
                }

                // 9) Kayit satirlari
                SatirlariCiz(g, govde, gunAlani, yeniSatirlar);
            }
            catch
            {
                // Cizim hatasi kullaniciya pencere acmaz; kutu bos gorunur.
            }
            finally
            {
                _satirlar = yeniSatirlar;
            }
        }

        /// <summary>
        /// Govdenin ust kenarina, yalnizca ust koseleri yuvarlak kalacak sekilde serit cizer.
        /// Govde yolu kirpma bolgesi olarak kullanilir.
        /// </summary>
        private static void UstSeritCiz(Graphics g, RectangleF govde, float yukseklik,
                                        float yaricap, Color renk)
        {
            if (govde.Width <= 0f || govde.Height <= 0f || yukseklik <= 0f) return;

            var serit = new RectangleF(govde.X, govde.Y, govde.Width,
                                       Math.Min(yukseklik, govde.Height));

            GraphicsState durum = g.Save();
            try
            {
                using (var yol = Tema.YuvarlatilmisYol(govde, yaricap))
                using (var bolge = new Region(yol))
                using (var f = new SolidBrush(renk))
                {
                    g.IntersectClip(bolge);
                    g.FillRectangle(f, serit);
                }
            }
            finally
            {
                g.Restore(durum);
            }
        }

        /// <summary>
        /// Kayit tasimayan kutuda, hover sirasinda sag alt kosede beliren soluk "+".
        /// "Buraya cift tiklayabilirsin" ipucudur.
        /// </summary>
        private static void IpucuIsaretiCiz(Graphics g, RectangleF govde, float yumusak)
        {
            if (yumusak <= 0.03f) return;
            if (govde.Width < IpucuKutusu + 16f || govde.Height < IpucuKutusu + 16f) return;

            var alan = new RectangleF(govde.Right - 4f - IpucuKutusu,
                                      govde.Bottom - 4f - IpucuKutusu,
                                      IpucuKutusu, IpucuKutusu);

            int alfa = (int)Math.Round(Tema.MetinCokSoluk.A * yumusak);
            if (alfa < 8) return;

            using (var f = new SolidBrush(Tema.Saydam(Tema.MetinCokSoluk, alfa)))
                g.DrawString("+", Tema.FontKucuk, f, alan, Tema.OrtaOrta);
        }

        /// <summary>Sag ust kosedeki gun numarasi. Kapladigi alani dondurur.</summary>
        private RectangleF GunNumarasiCiz(Graphics g, RectangleF govde)
        {
            string gunNo = Tarih.Day.ToString(CultureInfo.InvariantCulture);
            Font yazitipi = Width < DarGenislik ? Tema.FontGunNoKucuk : Tema.FontGunNo;

            SizeF olcu = g.MeasureString(gunNo, yazitipi);
            float cap = Math.Max(olcu.Width, olcu.Height) + 6f;
            if (cap > govde.Width - 8f) cap = Math.Max(8f, govde.Width - 8f);
            if (cap > govde.Height - 6f) cap = Math.Max(8f, govde.Height - 6f);

            var alan = new RectangleF(govde.Right - 5f - cap, govde.Y + 4f, cap, cap);
            Color renk;

            if (BugunMu)
            {
                // Dolu altin daire + koyu marka rengi: en yuksek kontrast.
                using (var f = new SolidBrush(Tema.Bugun))
                    g.FillEllipse(f, alan);
                renk = Tema.MarkaSiyah;
            }
            else if (AyDisi)
            {
                renk = Tema.MetinCokSoluk;
            }
            else
            {
                renk = HaftaSonu ? Tema.MetinSoluk : Tema.Metin;
            }

            using (var f = new SolidBrush(renk))
                g.DrawString(gunNo, yazitipi, f, alan, Tema.OrtaOrta);

            return alan;
        }

        /// <summary>
        /// Cok dar kutularda kayit basina bir renkli nokta.
        /// En fazla 5 nokta cizilir; tasma varsa son noktanin yerine "…" yazilir.
        /// </summary>
        private void NoktalariCiz(Graphics g, RectangleF govde, RectangleF gunAlani)
        {
            int toplam = 0;
            for (int i = 0; i < _kayitlar.Count; i++)
                if (_kayitlar[i] != null) toplam++;
            if (toplam == 0) return;

            float x = govde.X + 7f;
            float y = govde.Bottom - NoktaCapi - 6f;

            float sinir = govde.Right - 6f;
            // Nokta siras gun numarasiyla ayni yukseklikteyse rakama girmesin.
            if (y < gunAlani.Bottom) sinir = Math.Min(sinir, gunAlani.X - 4f);
            if (sinir - x < NoktaCapi) return;

            bool tasma = toplam > EnFazlaNokta;
            int cizilecek = tasma ? EnFazlaNokta - 1 : toplam;

            int sayac = 0;
            for (int i = 0; i < _kayitlar.Count && sayac < cizilecek; i++)
            {
                var k = _kayitlar[i];
                if (k == null) continue;
                if (x + NoktaCapi > sinir) return;

                using (var f = new SolidBrush(Tema.KayitRengi(k)))
                    g.FillEllipse(f, x, y, NoktaCapi, NoktaCapi);

                x += NoktaAraligi;
                sayac++;
            }

            if (!tasma) return;
            if (x + NoktaCapi > sinir) return;

            var ucNokta = new RectangleF(x - 1f, y - 5f, NoktaAraligi + 4f, NoktaCapi + 10f);
            using (var f = new SolidBrush(Tema.MetinSoluk))
                g.DrawString("…", Tema.FontKucuk, f, ucNokta, Tema.SolOrta);
        }

        /// <summary>Gun numarasinin altindaki kayit satirlari ve tasma notu.</summary>
        private void SatirlariCiz(Graphics g, RectangleF govde, RectangleF gunAlani,
                                  List<(RectangleF alan, Kayit kayit)> hedef)
        {
            float sol = govde.X + YanBosluk;
            float sag = govde.Right - YanBosluk;
            float genislik = sag - sol;
            if (genislik < 12f) return;

            float ust = gunAlani.Bottom + 1f;
            float alt = govde.Bottom - 4f;
            float bosluk = alt - ust;
            if (bosluk < SatirYuksekligi * 0.6f) return;

            int sigan = (int)Math.Floor(bosluk / SatirYuksekligi);
            if (sigan < 1) sigan = 1;                      // en az bir satir cizilir

            int toplam = _kayitlar.Count;
            int gosterilecek = Math.Min(toplam, sigan);

            // Tasma notu icin yer gerekiyorsa son satiri feda et
            if (toplam > gosterilecek)
            {
                float artan = bosluk - gosterilecek * SatirYuksekligi;
                if (artan < NotYuksekligi && gosterilecek > 1) gosterilecek--;
            }

            int kalan = toplam - gosterilecek;

            for (int i = 0; i < gosterilecek; i++)
            {
                var k = _kayitlar[i];
                if (k == null) continue;

                var satir = new RectangleF(sol, ust + i * SatirYuksekligi,
                                           genislik, SatirYuksekligi - SatirBosluk);
                if (satir.Bottom > govde.Bottom - 2f) break;

                SatirCiz(g, satir, k);
                hedef.Add((new RectangleF(sol, ust + i * SatirYuksekligi, genislik, SatirYuksekligi), k));
            }

            if (kalan <= 0) return;

            float notY = ust + gosterilecek * SatirYuksekligi;
            if (notY + NotYuksekligi > govde.Bottom - 2f)
                notY = govde.Bottom - 2f - NotYuksekligi;
            if (notY < ust) return;

            var notAlani = new RectangleF(sol, notY, genislik, NotYuksekligi);
            using (var f = new SolidBrush(Tema.MetinSoluk))
                g.DrawString("+" + kalan.ToString(CultureInfo.InvariantCulture) + " kayıt daha",
                             Tema.FontMini, f, notAlani, Tema.SolOrta);
        }

        /// <summary>Tek bir kayit satiri: renkli serit + soluk zemin + metin.</summary>
        private void SatirCiz(Graphics g, RectangleF satir, Kayit k)
        {
            Color renk = Tema.KayitRengi(k);
            bool gecikmis = k.Gecikmis;

            // Soldaki dikey serit — satir yuksekliginin %70'i
            float seritY = satir.Height * 0.70f;
            var serit = new RectangleF(satir.X, satir.Y + (satir.Height - seritY) / 2f,
                                       SeritGenisligi, seritY);

            // Seridin sagindaki hafif renkli zemin
            float zeminX = satir.X + SeritGenisligi + 2f;
            float zeminG = satir.Right - zeminX;
            if (zeminG < 6f) return;

            // Gecikmis kayit gozden kacmasin: daha koyu zemin, daha guclu metin.
            Color zeminRengi = gecikmis
                ? Tema.Saydam(Tema.KritikKoyu, 34)
                : Tema.Saydam(renk, 22);

            var zemin = new RectangleF(zeminX, satir.Y, zeminG, satir.Height);
            Tema.YuvarlatilmisDoldur(g, zemin, SatirYaricapi, zeminRengi);
            Tema.YuvarlatilmisDoldur(g, serit, SeritYaricapi, renk);

            var metinAlani = new RectangleF(zemin.X + 5f, zemin.Y,
                                            Math.Max(0f, zemin.Width - 9f), zemin.Height);
            if (metinAlani.Width < 6f) return;

            Color metinRenk;
            if (gecikmis) metinRenk = Tema.KritikKoyu;
            else if (k.OdendiMi) metinRenk = Tema.MetinSoluk;
            else metinRenk = Tema.Metin;

            string ad = Ad(k);

            if (k.FinansalMi)
            {
                // Tutar sagda, kalin ve kaydin kendi renginde durur.
                string tutar = Tema.ParaKisa(k.Tutar);
                float tutarG = g.MeasureString(tutar, Tema.FontKucukKalin).Width + 2f;
                float enFazla = metinAlani.Width * 0.58f;
                if (tutarG > enFazla) tutarG = enFazla;

                var tutarAlani = new RectangleF(metinAlani.Right - tutarG, metinAlani.Y,
                                                tutarG, metinAlani.Height);
                var adAlani = new RectangleF(metinAlani.X, metinAlani.Y,
                                             Math.Max(0f, metinAlani.Width - tutarG - 4f),
                                             metinAlani.Height);

                if (adAlani.Width > 4f)
                {
                    using (var f = new SolidBrush(metinRenk))
                        g.DrawString(ad, Tema.FontKucuk, f, adAlani, Tema.SolOrta);
                }

                using (var f = new SolidBrush(renk))
                    g.DrawString(tutar, Tema.FontKucukKalin, f, tutarAlani, Tema.SagOrta);

                if (k.OdendiMi)
                {
                    UstuCiziliCiz(g, adAlani, g.MeasureString(ad, Tema.FontKucuk).Width);
                    UstuCiziliCiz(g, tutarAlani, tutarG);
                }
            }
            else
            {
                using (var f = new SolidBrush(metinRenk))
                    g.DrawString(ad, Tema.FontKucuk, f, metinAlani, Tema.SolOrta);

                if (k.OdendiMi)
                    UstuCiziliCiz(g, metinAlani, g.MeasureString(ad, Tema.FontKucuk).Width);
            }
        }

        /// <summary>Odenmis kaydin metnini ince bir cizgiyle uzerini cizer.</summary>
        private static void UstuCiziliCiz(Graphics g, RectangleF alan, float metinGenisligi)
        {
            if (alan.Width < 4f || metinGenisligi < 3f) return;

            float en = Math.Min(metinGenisligi, alan.Width);
            float y = alan.Y + alan.Height / 2f;

            using (var kalem = new Pen(Tema.MetinSoluk, 1f))
                g.DrawLine(kalem, alan.X, y, alan.X + en, y);
        }

        /// <summary>Kaydin gorunur adi; baslik bossa tip etiketi.</summary>
        private static string Ad(Kayit k)
        {
            if (k == null) return string.Empty;
            return string.IsNullOrWhiteSpace(k.Baslik) ? k.TipEtiketi : k.Baslik.Trim();
        }

        // ------------------------------------------------------------------
        // Temizlik
        // ------------------------------------------------------------------

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try
                {
                    if (_zamanlayici != null)
                    {
                        _zamanlayici.Stop();
                        _zamanlayici.Tick -= Zamanlayici_Tik;
                        _zamanlayici.Dispose();
                    }
                }
                catch (Exception ex)
                {
                    Veritabani.Hata("DayBox.Dispose", ex);
                }
            }
            base.Dispose(disposing);
        }
    }
}
