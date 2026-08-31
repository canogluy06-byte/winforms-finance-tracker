using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using FinansTakip.Core;

namespace FinansTakip.Controls
{
    /// <summary>
    /// Sag paneldeki tek bir "yaklasan kayit" karti.
    /// Yukseklik sabit 66 px, genislik disaridan (FlowLayoutPanel) verilir.
    /// Tum cizim el ile yapilir; hicbir alt kontrol barindirmaz.
    /// </summary>
    public sealed class YaklasanKart : UserControl
    {
        // ---------- Olcu sabitleri ----------
        private const int KartYukseklik = 66;   // sabit kart yuksekligi
        private const int GovdeBosluk = 2;      // govde ClientRectangle icinden bu kadar iceri
        private const float Yaricap = 10f;      // govde kose yaricapi (kart olcegi)
        private const int SeritGenislik = 5;    // soldaki durum seridi
        private const int MetinSol = 16;        // seridin sagindaki metin baslangici
        private const int SagBosluk = 12;       // govde sag kenarindan ic bosluk
        private const int OnayCap = 28;         // onay dairesinin capi
        private const int OnaySagBosluk = 10;   // onay dairesi govde sag kenarina uzaklik
        private const int RozetIcBosluk = 7;    // rozet yatay ic boslugu (tek taraf)
        private const int RozetYukseklik = 17;  // sag alt durum rozeti
        private const int KucukRozetIcBosluk = 6;
        private const int KucukRozetYukseklik = 15;  // 2. satirdaki "GECİKTİ" rozeti
        private const float UstBosluk = 10f;    // ilk satirin govde ustune uzakligi
        private const float Satir1Yukseklik = 20f;
        private const float Satir2Ust = 32f;    // ikinci satirin govde ustune uzakligi
        private const float Satir2Yukseklik = 18f;
        private const float AltBosluk = 10f;    // rozetin govde altina uzakligi

        // ---------- Animasyon ----------
        private const int AnimasyonAraligi = 15;   // ms, DayBox ile ayni
        private const float AnimasyonAdimi = 0.16f;
        private const float Kalkma = 1f;           // hover'da govdenin yukselme miktari (px)

        private readonly Kayit _kayit;
        private readonly System.Windows.Forms.Timer _animasyon;

        private float _hoverT;        // 0 = normal, 1 = tam hover
        private float _hoverHedef;
        private bool _onayUstunde;
        private Rectangle _onayAlani = Rectangle.Empty;

        // ---------- Olaylar ----------

        /// <summary>Kartin govdesine tiklandi (onay butonu disinda).</summary>
        public event EventHandler<Kayit> Tiklandi;

        /// <summary>Karta cift tiklandi (kaydin gununun dokumunu acmak icin).</summary>
        public event EventHandler<Kayit> CiftTiklandi;

        /// <summary>Sagdaki onay dairesine tiklandi; kaydin durumu degistirilmeli.</summary>
        public event EventHandler<Kayit> DurumDegistirildi;

        public YaklasanKart(Kayit kayit)
        {
            _kayit = kayit ?? new Kayit();

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);

            BackColor = Tema.PanelZemin;
            Cursor = Cursors.Hand;
            TabStop = false;
            Height = KartYukseklik;
            MinimumSize = new Size(0, KartYukseklik);
            MaximumSize = new Size(0, KartYukseklik);
            Margin = new Padding(0, 0, 0, 8);

            _animasyon = new System.Windows.Forms.Timer();
            _animasyon.Interval = AnimasyonAraligi;
            _animasyon.Tick += AnimasyonTick;

            AlanlariHesapla();
        }

        /// <summary>Kartin temsil ettigi kayit (referans; disaridan guncellenip Invalidate edilebilir).</summary>
        public Kayit Kayit
        {
            get { return _kayit; }
        }

        // ------------------------------------------------------------------
        // Yerlesim
        // ------------------------------------------------------------------

        private Rectangle GovdeAlani()
        {
            var c = ClientRectangle;
            int g = Math.Max(0, c.Width - GovdeBosluk * 2);
            int y = Math.Max(0, c.Height - GovdeBosluk * 2);
            return new Rectangle(c.X + GovdeBosluk, c.Y + GovdeBosluk, g, y);
        }

        /// <summary>
        /// Onay dugmesi artik her zaman gorunur; yalnizca kart cok darsa gizlenir.
        /// Odenmis kayitta "geri al" islevi gorur.
        /// </summary>
        private bool OnayGorunur
        {
            get { return !_onayAlani.IsEmpty; }
        }

        /// <summary>Dugme "geri al" modunda mi? (Kayit zaten kapanmissa.)</summary>
        private bool GeriAlModu
        {
            get { return _kayit != null && _kayit.OdendiMi; }
        }

        private void AlanlariHesapla()
        {
            var govde = GovdeAlani();
            if (govde.Width < OnayCap + OnaySagBoslukToplam() || govde.Height < OnayCap)
            {
                _onayAlani = Rectangle.Empty;
                return;
            }

            int ust = govde.Y + (govde.Height - OnayCap) / 2;
            _onayAlani = new Rectangle(govde.Right - OnaySagBosluk - OnayCap, ust, OnayCap, OnayCap);
        }

        private static int OnaySagBoslukToplam()
        {
            return OnaySagBosluk + MetinSol;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            AlanlariHesapla();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            // Kart, koseleri disinda kalan bosluk icin ebeveynin zeminini kullanir.
            if (Parent != null) BackColor = Parent.BackColor;
        }

        // ------------------------------------------------------------------
        // Animasyon
        // ------------------------------------------------------------------

        private void AnimasyonTick(object gonderen, EventArgs e)
        {
            try
            {
                if (Math.Abs(_hoverHedef - _hoverT) <= AnimasyonAdimi)
                {
                    _hoverT = _hoverHedef;
                    _animasyon.Stop();        // hedefe varildi, bosta CPU yakma
                }
                else
                {
                    _hoverT += _hoverHedef > _hoverT ? AnimasyonAdimi : -AnimasyonAdimi;
                }

                if (_hoverT < 0f) _hoverT = 0f;
                if (_hoverT > 1f) _hoverT = 1f;
                Invalidate();
            }
            catch (Exception ex)
            {
                _animasyon.Stop();
                Veritabani.Hata("YaklasanKart.AnimasyonTick", ex);
            }
        }

        private void HedefeGit(float hedef)
        {
            _hoverHedef = hedef;
            if (Math.Abs(_hoverT - _hoverHedef) > 0.001f)
            {
                if (!_animasyon.Enabled) _animasyon.Start();
            }
            Invalidate();
        }

        // ------------------------------------------------------------------
        // Fare
        // ------------------------------------------------------------------

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            AlanlariHesapla();
            HedefeGit(1f);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _onayUstunde = false;
            HedefeGit(0f);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e == null) return;

            bool ustunde = OnayGorunur && _onayAlani.Contains(e.Location);
            if (ustunde != _onayUstunde)
            {
                _onayUstunde = ustunde;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e == null || e.Button != MouseButtons.Left) return;

            if (OnayGorunur && _onayAlani.Contains(e.Location))
            {
                var el = DurumDegistirildi;
                if (el != null) el(this, _kayit);
                return;
            }

            var tik = Tiklandi;
            if (tik != null) tik(this, _kayit);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e == null || e.Button != MouseButtons.Left) return;
            if (OnayGorunur && _onayAlani.Contains(e.Location)) return;

            var el = CiftTiklandi;
            if (el != null) el(this, _kayit);
        }

        // ------------------------------------------------------------------
        // Ipucu metni
        // ------------------------------------------------------------------

        /// <summary>Fare uzerinde beklerken gosterilecek cok satirli ozet.</summary>
        public string IpucuMetni()
        {
            try
            {
                string ad = string.IsNullOrWhiteSpace(_kayit.Baslik) ? _kayit.TipEtiketi : _kayit.Baslik.Trim();

                var yazi = new StringBuilder();
                yazi.AppendLine(ad);
                yazi.AppendLine("Tür: " + _kayit.TipEtiketi);
                if (_kayit.FinansalMi) yazi.AppendLine("Tutar: " + Tema.ParaBicimle(_kayit.Tutar));
                yazi.AppendLine("Vade: " + _kayit.Tarih.ToString("dd.MM.yyyy", Tema.Tr) + " (" + _kayit.VadeMetni + ")");
                yazi.Append("Durum: " + _kayit.DurumEtiketi);
                if (_kayit.OdendiMi && _kayit.OdemeTarihi.HasValue)
                    yazi.Append(" · ").Append(_kayit.OdemeTarihiMetni);
                return yazi.ToString();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("YaklasanKart.IpucuMetni", ex);
                return string.Empty;
            }
        }

        // ------------------------------------------------------------------
        // Cizim
        // ------------------------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            try
            {
                Tema.CizimKalitesi(g);

                using (var zemin = new SolidBrush(BackColor))
                    g.FillRectangle(zemin, ClientRectangle);

                var govde = GovdeAlani();
                if (govde.Width <= 8 || govde.Height <= 8) return;

                Color anaRenk = Tema.KayitRengi(_kayit);
                bool gecikmis = _kayit.Gecikmis;
                float t = Tema.Yumusat(_hoverT);
                float kalkma = t * Kalkma;

                // Hover'da govde 1 px yukari kalkar (DayBox ile ayni his).
                var govdeF = new RectangleF(govde.X, govde.Y - kalkma, govde.Width, govde.Height);

                // 1) Golge: hover'da 3 -> 5 derinlesir
                int derinlik = (int)Math.Round(3f + t * 2f);
                Tema.GolgeCiz(g, govdeF, Yaricap, derinlik, 26);

                // 2) Zemin
                Color kutuRengi = Tema.Karistir(Tema.Kutu, Tema.KutuHover, t);
                Tema.YuvarlatilmisDoldur(g, govdeF, Yaricap, kutuRengi);

                // 3) Gecikmis kayitta cok hafif kirmizi ton
                if (gecikmis)
                    Tema.YuvarlatilmisDoldur(g, govdeF, Yaricap, Tema.Saydam(Tema.KritikKoyu, 12));

                // 4) Sol durum seridi (yalnizca sol koseler yuvarlak)
                Tema.SolSeritCiz(g, govdeF, SeritGenislik, Yaricap, anaRenk);

                bool onayVar = OnayGorunur;
                bool finansal = _kayit.FinansalMi;

                // Sag taraftaki ic sinir; onay dugmesi varken icerik sola cekilir.
                float icSag = govdeF.Right - SagBosluk;
                if (onayVar) icSag = _onayAlani.X - 8f;
                if (icSag < MetinSol + 24f) icSag = MetinSol + 24f;

                // 5) Sag ustte tutar
                float tutarGenislik = 0f;
                if (finansal)
                {
                    string tutarMetni = Tema.ParaBicimle(_kayit.Tutar);
                    tutarGenislik = g.MeasureString(tutarMetni, Tema.FontGovdeKalin).Width + 2f;
                    float enFazla = Math.Max(40f, govdeF.Width * 0.45f);
                    if (tutarGenislik > enFazla) tutarGenislik = enFazla;

                    var tutarAlani = new RectangleF(icSag - tutarGenislik, govdeF.Y + UstBosluk,
                                                    tutarGenislik, Satir1Yukseklik);
                    using (var f = new SolidBrush(anaRenk))
                        g.DrawString(tutarMetni, Tema.FontGovdeKalin, f, tutarAlani, Tema.SagOrta);
                }

                // 6) Sag altta durum rozeti.
                //    Gecikmis kayitta ayni metin 2. satirda vurgulu gosterildigi icin burada
                //    tekrarlanmaz (iki ayni rozet gorsel kirlilik yaratir).
                float rozetSolSinir = icSag;
                if (!gecikmis)
                {
                    string rozetMetni = Tema.RozetMetni(_kayit);
                    if (!string.IsNullOrEmpty(rozetMetni))
                    {
                        float rozetGenislik = g.MeasureString(rozetMetni, Tema.FontMini).Width
                                              + RozetIcBosluk * 2f;
                        float enFazla = Math.Max(30f, govdeF.Width * 0.5f);

                        if (rozetGenislik <= enFazla && icSag - rozetGenislik > MetinSol + 8f)
                        {
                            float rozetX = icSag - rozetGenislik;
                            float rozetOrtaY = govdeF.Bottom - AltBosluk - RozetYukseklik / 2f;

                            Tema.RozetCiz(g, rozetMetni, Tema.FontMini, anaRenk, Tema.MetinTers,
                                          rozetX, rozetOrtaY, RozetIcBosluk, RozetYukseklik);
                            rozetSolSinir = rozetX;
                        }
                    }
                }

                // 7) Sol metin bloku
                float satir1Sag = finansal ? icSag - tutarGenislik - 8f : icSag - 4f;
                float satir2Sag = rozetSolSinir - 8f;

                float satir1Genislik = satir1Sag - MetinSol;
                float satir2Genislik = satir2Sag - MetinSol;
                if (satir1Genislik < 12f) satir1Genislik = 12f;
                if (satir2Genislik < 12f) satir2Genislik = 12f;

                string baslik = string.IsNullOrWhiteSpace(_kayit.Baslik) ? _kayit.TipEtiketi : _kayit.Baslik.Trim();
                var satir1 = new RectangleF(MetinSol, govdeF.Y + UstBosluk, satir1Genislik, Satir1Yukseklik);
                using (var f = new SolidBrush(Tema.Metin))
                    g.DrawString(baslik, Tema.FontGovdeKalin, f, satir1, Tema.SolOrta);

                // 8) Ikinci satir: tur + vade, gecikmisse yaninda kucuk "GECİKTİ" rozeti
                string altSatir = _kayit.TipEtiketi + " • " + _kayit.VadeMetni;
                float satir2Y = govdeF.Y + Satir2Ust;

                float gecikmeRozetGenislik = 0f;
                if (gecikmis)
                {
                    gecikmeRozetGenislik = g.MeasureString("GECİKTİ", Tema.FontMini).Width
                                           + KucukRozetIcBosluk * 2f + 8f;
                    if (gecikmeRozetGenislik > satir2Genislik - 24f) gecikmeRozetGenislik = 0f;
                }

                float metinGenislik = satir2Genislik - gecikmeRozetGenislik;
                if (metinGenislik < 12f) metinGenislik = 12f;

                string altCizilecek = Tema.Kisalt(g, altSatir, Tema.FontKucuk, metinGenislik);
                var satir2 = new RectangleF(MetinSol, satir2Y, metinGenislik, Satir2Yukseklik);
                using (var f = new SolidBrush(gecikmis ? Tema.KritikKoyu : Tema.MetinSoluk))
                    g.DrawString(altCizilecek, Tema.FontKucuk, f, satir2, Tema.SolOrta);

                if (gecikmis && gecikmeRozetGenislik > 0f)
                {
                    float metinBitis = MetinSol
                                       + Math.Min(g.MeasureString(altCizilecek, Tema.FontKucuk).Width,
                                                  metinGenislik) + 6f;
                    float ortaY = satir2Y + Satir2Yukseklik / 2f;

                    Tema.RozetCiz(g, "GECİKTİ", Tema.FontMini, Tema.KritikKoyu, Tema.MetinTers,
                                  metinBitis, ortaY, KucukRozetIcBosluk, KucukRozetYukseklik);
                }

                // 9) Onay / geri al dugmesi
                if (onayVar) OnayCiz(g, kalkma);
            }
            catch
            {
                // Cizim hatasi kullaniciya gosterilmez; kart bos kalir.
            }
        }

        /// <summary>
        /// Sag kenarda dikey ortada duran dugme.
        /// Bekleyen kayitta "✓" (Tamam), kapanmis kayitta "↺" (Uyari - geri al).
        /// Normalde soluk dolgu + renkli yazi, hover'da dolu renk + beyaz yazi.
        /// </summary>
        private void OnayCiz(Graphics g, float kalkma)
        {
            var alan = new RectangleF(_onayAlani.X, _onayAlani.Y - kalkma,
                                      _onayAlani.Width, _onayAlani.Height);

            bool geriAl = GeriAlModu;
            Color anaRenk = geriAl ? Tema.Uyari : Tema.Tamam;
            string simge = geriAl ? "↺" : "✓";

            if (_onayUstunde)
            {
                using (var golge = new SolidBrush(Tema.Saydam(Tema.MarkaSiyah, 26)))
                    g.FillEllipse(golge, alan.X, alan.Y + 1f, alan.Width, alan.Height);

                using (var f = new SolidBrush(Tema.Koyulastir(anaRenk, 0.10f)))
                    g.FillEllipse(f, alan);
                using (var f = new SolidBrush(Tema.MetinTers))
                    g.DrawString(simge, Tema.FontGovdeKalin, f, alan, Tema.OrtaOrta);
                return;
            }

            using (var f = new SolidBrush(Tema.Saydam(anaRenk, 40)))
                g.FillEllipse(f, alan);
            using (var p = new Pen(Tema.Saydam(anaRenk, 90), 1f))
                g.DrawEllipse(p, alan.X + 0.5f, alan.Y + 0.5f, alan.Width - 1f, alan.Height - 1f);
            using (var f = new SolidBrush(anaRenk))
                g.DrawString(simge, Tema.FontGovdeKalin, f, alan, Tema.OrtaOrta);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _animasyon != null)
            {
                _animasyon.Stop();
                _animasyon.Tick -= AnimasyonTick;
                _animasyon.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Sag paneldeki bolum basligi ("BUGÜN", "3 GÜN İÇİNDE", "GECİKMİŞ" ...).
    /// Solda renk cubugu, ortada baslik, sagda adet rozeti.
    /// </summary>
    public sealed class GrupBasligi : Control
    {
        private const int BaslikYukseklik = 30;
        private const int CubukGenislik = 4;
        private const int CubukYukseklik = 14;
        private const int MetinSol = 12;
        private const int RozetYukseklik = 18;
        private const int RozetIcBosluk = 8;

        private readonly string _metin;
        private readonly Color _renk;
        private readonly int _adet;

        public GrupBasligi(string metin, Color renk, int adet)
        {
            _metin = (metin ?? string.Empty).Trim().ToUpper(Tema.Tr);
            _renk = renk;
            _adet = adet < 0 ? 0 : adet;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);

            BackColor = Tema.PanelZemin;
            TabStop = false;
            Height = BaslikYukseklik;
            MinimumSize = new Size(0, BaslikYukseklik);
            MaximumSize = new Size(0, BaslikYukseklik);
            Margin = new Padding(0, 6, 0, 6);
        }

        /// <summary>Buyuk harfe cevrilmis baslik metni.</summary>
        public string Metin
        {
            get { return _metin; }
        }

        /// <summary>Bolumun vurgu rengi.</summary>
        public Color Renk
        {
            get { return _renk; }
        }

        /// <summary>Bolumdeki kayit adedi (0 ise rozet cizilmez).</summary>
        public int Adet
        {
            get { return _adet; }
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (Parent != null) BackColor = Parent.BackColor;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            try
            {
                Tema.CizimKalitesi(g);

                using (var zemin = new SolidBrush(BackColor))
                    g.FillRectangle(zemin, ClientRectangle);

                if (Width <= 8 || Height <= 4) return;

                // Sol renk cubugu
                var cubuk = new RectangleF(0f, (Height - CubukYukseklik) / 2f, CubukGenislik, CubukYukseklik);
                Tema.YuvarlatilmisDoldur(g, cubuk, 2f, _renk);

                // Sag adet rozeti
                float sagSinir = Width;
                if (_adet > 0)
                {
                    string sayi = _adet.ToString(Tema.Tr);
                    float yazi = g.MeasureString(sayi, Tema.FontMini).Width;
                    float rozetGenislik = Math.Max(RozetYukseklik, yazi + RozetIcBosluk * 2f);
                    float enFazla = Math.Max(RozetYukseklik, Width * 0.4f);
                    if (rozetGenislik > enFazla) rozetGenislik = enFazla;

                    var rozet = new RectangleF(Width - rozetGenislik, (Height - RozetYukseklik) / 2f,
                                               rozetGenislik, RozetYukseklik);
                    Tema.YuvarlatilmisDoldur(g, rozet, RozetYukseklik / 2f, Tema.Saydam(_renk, 38));
                    using (var f = new SolidBrush(Tema.Metin))
                        g.DrawString(sayi, Tema.FontMini, f, rozet, Tema.OrtaOrta);

                    sagSinir = rozet.X - 8f;
                }

                float metinGenislik = sagSinir - MetinSol;
                if (metinGenislik < 12f) metinGenislik = 12f;

                var metinAlani = new RectangleF(MetinSol, 0f, metinGenislik, Height);
                using (var f = new SolidBrush(Tema.Metin))
                    g.DrawString(_metin, Tema.FontKucukKalin, f, metinAlani, Tema.SolOrta);
            }
            catch
            {
                // Cizim hatasi sessizce yutulur.
            }
        }
    }
}
