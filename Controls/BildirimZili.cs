using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using FinansTakip.Core;

namespace FinansTakip.Controls
{
    /// <summary>
    /// Ust siyah seride konan bildirim cani.
    /// Can sekli GraphicsPath ile el ile cizilir (font glyph kullanilmaz).
    /// Okunmamis bildirim sayisi sag ust kosede rozet olarak gorunur;
    /// sayi arttiginda kisa bir sallanma animasyonu oynatilir.
    /// </summary>
    public sealed class BildirimZili : Control
    {
        // ---------- Olcu sabitleri ----------
        public const int SabitGenislik = 44;
        public const int SabitYukseklik = 38;

        private const int ZeminBosluk = 3;        // hover zemini kenardan bu kadar iceri
        private const float ZeminYaricap = 8f;
        private const int ZeminAlfa = 26;         // tam hover'daki zemin alfasi

        // Can govdesi: ust yarim daire (kubbe) + duz yanlar + taban cizgisi + tokmak
        private const float CanTabanYari = 8.5f;  // taban cizgisinin yarim genisligi
        private const float CanKubbeYari = 6f;    // kubbe yaricapi
        private const float CanYanBoy = 4.5f;     // kubbe ile taban arasindaki duz yan
        private const float CanKalinlik = 1.8f;
        private const float TokmakCap = 4f;
        private const float TokmakBosluk = 1.4f;  // taban cizgisi ile tokmak arasi

        private const int RozetCap = 17;          // tek haneli sayida dairenin capi
        private const int RozetHalka = 2;         // rozet cevresindeki MarkaSiyah halka
        private const int RozetSagBosluk = 5;
        private const int RozetUstBosluk = 3;
        private const float RozetYanNefes = 8f;   // iki haneli sayida hapa donusurken yanlardaki bosluk

        /// <summary>Rozet sayisi ASLA kirpilmamali; bu yuzden Trimming = None.</summary>
        private static readonly StringFormat RozetBicimi = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.None,
            FormatFlags = StringFormatFlags.NoWrap
        };

        // ---------- Animasyon ----------
        private const int AnimasyonAraligi = 15;   // ms
        private const float HoverAdimi = 0.16f;
        private const int SarsintiSuresi = 900;    // ms
        private const float SarsintiGenlik = 2.5f; // px
        private const double SarsintiDongu = 3.0;  // 900 ms icinde kac tam salinim

        private readonly System.Windows.Forms.Timer _animasyon;

        private float _hoverT;        // 0 = normal, 1 = tam hover
        private float _hoverHedef;
        private float _kayma;         // canin yatay ofseti (sarsinti)
        private int _sarsintiMs = -1; // -1 = sarsinti kapali
        private int _okunmamis;

        /// <summary>Zile sol tiklandi.</summary>
        public event EventHandler Tiklandi;

        public BildirimZili()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, false);

            BackColor = Tema.MarkaSiyah;
            Cursor = Cursors.Hand;
            TabStop = false;
            Size = new Size(SabitGenislik, SabitYukseklik);
            MinimumSize = new Size(SabitGenislik, SabitYukseklik);

            _animasyon = new System.Windows.Forms.Timer();
            _animasyon.Interval = AnimasyonAraligi;
            _animasyon.Tick += AnimasyonTick;
        }

        // ------------------------------------------------------------------
        // Ozellikler
        // ------------------------------------------------------------------

        /// <summary>Rozette gosterilen okunmamis bildirim sayisi. Deger artarsa can kendiliginden sarsilir.</summary>
        public int OkunmamisSayisi
        {
            get { return _okunmamis; }
            set
            {
                int yeni = value < 0 ? 0 : value;
                if (yeni == _okunmamis) return;

                bool artti = yeni > _okunmamis;
                _okunmamis = yeni;
                if (artti) Sarsil();
                Invalidate();
            }
        }

        // ------------------------------------------------------------------
        // Animasyon
        // ------------------------------------------------------------------

        /// <summary>Cani 900 ms boyunca yatayda sonumlenen bir sinus ile sallar.</summary>
        public void Sarsil()
        {
            _sarsintiMs = 0;
            if (!_animasyon.Enabled) _animasyon.Start();
        }

        private void HedefeGit(float hedef)
        {
            _hoverHedef = hedef;
            if (Math.Abs(_hoverT - _hoverHedef) > 0.001f && !_animasyon.Enabled) _animasyon.Start();
            Invalidate();
        }

        private void AnimasyonTick(object gonderen, EventArgs e)
        {
            bool devam = false;

            // --- Hover gecisi ---
            if (Math.Abs(_hoverHedef - _hoverT) <= HoverAdimi)
            {
                _hoverT = _hoverHedef;
            }
            else
            {
                _hoverT += _hoverHedef > _hoverT ? HoverAdimi : -HoverAdimi;
                devam = true;
            }
            if (_hoverT < 0f) _hoverT = 0f;
            if (_hoverT > 1f) _hoverT = 1f;

            // --- Sarsinti ---
            if (_sarsintiMs >= 0)
            {
                _sarsintiMs += AnimasyonAraligi;
                if (_sarsintiMs >= SarsintiSuresi)
                {
                    _sarsintiMs = -1;
                    _kayma = 0f;              // tam ortada dur
                }
                else
                {
                    float oran = _sarsintiMs / (float)SarsintiSuresi;
                    float sonum = 1f - oran;  // genlik zamanla soner
                    _kayma = (float)Math.Sin(oran * Math.PI * 2.0 * SarsintiDongu) * SarsintiGenlik * sonum;
                    devam = true;
                }
            }

            if (!devam) _animasyon.Stop();
            Invalidate();
        }

        // ------------------------------------------------------------------
        // Fare
        // ------------------------------------------------------------------

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            HedefeGit(1f);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            HedefeGit(0f);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            try
            {
                var h = Tiklandi;
                if (h != null) h(this, EventArgs.Empty);
            }
            catch (Exception ex) { Veritabani.Hata("BildirimZili.OnMouseClick", ex); }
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

                // BackColor seffaf ise zemini base.OnPaintBackground zaten ebeveynden kopyaladi.
                if (BackColor.A > 0)
                {
                    using (var zemin = new SolidBrush(BackColor))
                        g.FillRectangle(zemin, ClientRectangle);
                }

                if (Width < 16 || Height < 16) return;

                HoverZeminiCiz(g);
                CanCiz(g);
                RozetCiz(g);
            }
            catch
            {
                // Cizim hatasi sessizce yutulur (OnPaint icinde MessageBox acilmaz).
            }
        }

        private void HoverZeminiCiz(Graphics g)
        {
            if (_hoverT <= 0.01f) return;

            int alfa = (int)Math.Round(ZeminAlfa * _hoverT);
            if (alfa < 2) return;

            var alan = new RectangleF(ZeminBosluk, ZeminBosluk,
                                      Width - ZeminBosluk * 2, Height - ZeminBosluk * 2);
            Tema.YuvarlatilmisDoldur(g, alan, ZeminYaricap, Tema.Saydam(Tema.MetinTers, alfa));
        }

        /// <summary>Can govdesi: kubbe yayi + duz yanlar + taban cizgisi, altta tokmak dairesi.</summary>
        private void CanCiz(Graphics g)
        {
            float toplamBoy = CanKubbeYari + CanYanBoy + TokmakBosluk + TokmakCap;
            float ust = (Height - toplamBoy) / 2f;

            float cx = Width / 2f + _kayma;
            float kubbeMerkezY = ust + CanKubbeYari;
            float tabanY = kubbeMerkezY + CanYanBoy;

            using (var yol = new GraphicsPath())
            using (var kalem = new Pen(Tema.MetinTers, CanKalinlik))
            {
                kalem.LineJoin = LineJoin.Round;
                kalem.StartCap = LineCap.Round;
                kalem.EndCap = LineCap.Round;

                // Sol tabandan yukari, hafif daralan yan
                yol.AddLine(cx - CanTabanYari, tabanY, cx - CanKubbeYari, kubbeMerkezY);

                // Ust kubbe: sol noktadan sag noktaya yarim elips
                var kubbe = new RectangleF(cx - CanKubbeYari, kubbeMerkezY - CanKubbeYari,
                                           CanKubbeYari * 2f, CanKubbeYari * 2f);
                yol.AddArc(kubbe, 180f, 180f);

                // Sag yan asagi
                yol.AddLine(cx + CanKubbeYari, kubbeMerkezY, cx + CanTabanYari, tabanY);

                // Govdeyi kapatan taban cizgisi
                yol.AddLine(cx + CanTabanYari, tabanY, cx - CanTabanYari, tabanY);

                g.DrawPath(kalem, yol);

                // Tokmak (kucuk daire)
                var tokmak = new RectangleF(cx - TokmakCap / 2f, tabanY + TokmakBosluk, TokmakCap, TokmakCap);
                g.DrawEllipse(kalem, tokmak);
            }
        }

        /// <summary>
        /// Rozet metni tek haneden genisse daire yerine "hap" (stadyum) sekline buyur.
        /// Tema.OrtaOrta EllipsisCharacter kirptigi icin BURADA KULLANILMAZ -
        /// aksi halde "11" tek hane genisliginde kirpilip "1" gorunur.
        /// </summary>
        private void RozetCiz(Graphics g)
        {
            if (_okunmamis <= 0) return;

            string sayi = _okunmamis > 99 ? "99+" : _okunmamis.ToString(Tema.Tr);

            SizeF olcu = g.MeasureString(sayi, Tema.FontMini);
            float genislik = Math.Max(RozetCap, olcu.Width + RozetYanNefes);

            var rozet = new RectangleF(Width - genislik - RozetSagBosluk, RozetUstBosluk, genislik, RozetCap);
            if (rozet.X < 0 || rozet.Y < 0) return;

            // Can ile karismamasi icin once MarkaSiyah halka
            var halka = RectangleF.Inflate(rozet, RozetHalka, RozetHalka);
            Tema.YuvarlatilmisDoldur(g, halka, halka.Height / 2f, Tema.MarkaSiyah);
            Tema.YuvarlatilmisDoldur(g, rozet, rozet.Height / 2f, Tema.Kritik);

            using (var f = new SolidBrush(Tema.MetinTers))
                g.DrawString(sayi, Tema.FontMini, f, rozet, RozetBicimi);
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
                    if (_animasyon != null)
                    {
                        _animasyon.Stop();
                        _animasyon.Tick -= AnimasyonTick;
                        _animasyon.Dispose();
                    }
                }
                catch (Exception ex) { Veritabani.Hata("BildirimZili.Dispose", ex); }
            }

            base.Dispose(disposing);
        }
    }
}
