using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using FinansTakip.Core;

namespace FinansTakip.Controls
{
    /// <summary>
    /// Bildirim panelindeki tek bir bildirim karti.
    /// Yukseklik sabit 86 px, genislik disaridan (FlowLayoutPanel) verilir.
    /// Alt kontrol barindirmaz; her sey el ile cizilir.
    /// </summary>
    public sealed class BildirimSatiri : UserControl
    {
        // ---------- Olcu sabitleri ----------
        public const int SabitYukseklik = 86;

        private const int GovdeBosluk = 2;        // govde ClientRectangle icinden bu kadar iceri
        private const float Yaricap = 10f;
        private const int SeritGenislik = 4;      // okunmamis kayitlarin sol seridi
        private const int SimgeSol = 16;
        private const int SimgeCap = 30;
        private const int MetinSol = 58;
        private const int SagBosluk = 12;
        private const int MetinSagBosluk = 16;    // metin blogunun sag kenardan uzakligi
        private const int BaslikUst = 9;
        private const int BaslikYukseklik = 18;
        private const int MesajUst = BaslikUst + BaslikYukseklik + 1;   // baslik satirinin hemen alti
        private const int BaslikZamanBosluk = 10; // baslik ile zaman metni arasi
        private const int OkunduCap = 22;

        // Mesaj iki satira sarar: NoWrap YOK, kelime bazli kisaltma var.
        // Paylasilan Tema formatlari NoWrap oldugu icin kendi formatimizi tutuyoruz.
        private static readonly StringFormat MesajBicimi = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Near,
            Trimming = StringTrimming.EllipsisWord,
            FormatFlags = 0
        };

        // ---------- Animasyon ----------
        private const int AnimasyonAraligi = 15;
        private const float AnimasyonAdimi = 0.16f;
        private const float HoverKarisim = 0.6f;  // hover'da KutuHover'a ne kadar yaklasilacagi

        private readonly Bildirim _bildirim;
        private readonly System.Windows.Forms.Timer _animasyon;

        private float _hoverT;
        private float _hoverHedef;
        private bool _fareIcerde;
        private bool _okunduUstunde;
        private Rectangle _okunduAlani = Rectangle.Empty;

        // ---------- Olaylar ----------

        /// <summary>Kartin govdesine tiklandi (okundu dugmesi disinda).</summary>
        public event EventHandler<Bildirim> Tiklandi;

        /// <summary>Sag alttaki onay dairesine tiklandi; bildirim okundu isaretlenmeli.</summary>
        public event EventHandler<Bildirim> OkunduIstendi;

        public BildirimSatiri(Bildirim bildirim)
        {
            _bildirim = bildirim ?? new Bildirim();

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.StandardClick, true);

            BackColor = Tema.Kutu;
            Cursor = Cursors.Hand;
            TabStop = false;
            Height = SabitYukseklik;
            MinimumSize = new Size(0, SabitYukseklik);
            MaximumSize = new Size(0, SabitYukseklik);
            Margin = new Padding(0, 0, 0, 8);

            _animasyon = new System.Windows.Forms.Timer();
            _animasyon.Interval = AnimasyonAraligi;
            _animasyon.Tick += AnimasyonTick;

            AlanlariHesapla();
        }

        /// <summary>Kartin temsil ettigi bildirim.</summary>
        public Bildirim Bildirim
        {
            get { return _bildirim; }
        }

        /// <summary>Arac ipucu metni: baslik, mesaj ve tur / zaman satiri.</summary>
        public string IpucuMetni()
        {
            return _bildirim.Baslik + "\n" + _bildirim.Mesaj + "\n" +
                   _bildirim.TurEtiketi + " · " + _bildirim.ZamanMetni;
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

        /// <summary>Okundu dugmesi yalnizca okunmamis kartta ve fare uzerindeyken gorunur.</summary>
        private bool OkunduGorunur
        {
            get { return _fareIcerde && !_bildirim.Okundu; }
        }

        private void AlanlariHesapla()
        {
            var govde = GovdeAlani();
            if (govde.Width < MetinSol + OkunduCap + SagBosluk || govde.Height < OkunduCap)
            {
                _okunduAlani = Rectangle.Empty;
                return;
            }

            // Sag kenardan 12 px iceride, dikey ortali.
            _okunduAlani = new Rectangle(govde.Right - SagBosluk - OkunduCap,
                                         govde.Y + (govde.Height - OkunduCap) / 2,
                                         OkunduCap, OkunduCap);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            AlanlariHesapla();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            // Yuvarlak koselerin disinda kalan bosluk ebeveynin zeminini kullanir.
            if (Parent != null) BackColor = Parent.BackColor;
        }

        // ------------------------------------------------------------------
        // Animasyon
        // ------------------------------------------------------------------

        private void AnimasyonTick(object gonderen, EventArgs e)
        {
            if (Math.Abs(_hoverHedef - _hoverT) <= AnimasyonAdimi)
            {
                _hoverT = _hoverHedef;
                _animasyon.Stop();
            }
            else
            {
                _hoverT += _hoverHedef > _hoverT ? AnimasyonAdimi : -AnimasyonAdimi;
            }

            if (_hoverT < 0f) _hoverT = 0f;
            if (_hoverT > 1f) _hoverT = 1f;
            Invalidate();
        }

        private void HedefeGit(float hedef)
        {
            _hoverHedef = hedef;
            if (Math.Abs(_hoverT - _hoverHedef) > 0.001f && !_animasyon.Enabled) _animasyon.Start();
            Invalidate();
        }

        // ------------------------------------------------------------------
        // Fare
        // ------------------------------------------------------------------

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _fareIcerde = true;
            AlanlariHesapla();
            HedefeGit(1f);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _fareIcerde = false;
            _okunduUstunde = false;
            HedefeGit(0f);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            bool ustunde = OkunduGorunur && _okunduAlani.Contains(e.Location);
            if (ustunde != _okunduUstunde)
            {
                _okunduUstunde = ustunde;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            try
            {
                if (OkunduGorunur && _okunduAlani.Contains(e.Location))
                {
                    var o = OkunduIstendi;
                    if (o != null) o(this, _bildirim);
                    return;
                }

                var h = Tiklandi;
                if (h != null) h(this, _bildirim);
            }
            catch (Exception ex) { Veritabani.Hata("BildirimSatiri.OnMouseClick", ex); }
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
                if (govde.Width < 60 || govde.Height < 20) return;

                Color renk = _bildirim.Renk;
                Color temel = _bildirim.Okundu ? Tema.Kutu : Tema.Aciklastir(renk, 0.90f);
                Color dolgu = Tema.Karistir(temel, Tema.KutuHover, _hoverT * HoverKarisim);

                var govdeF = new RectangleF(govde.X, govde.Y, govde.Width, govde.Height);
                Tema.GolgeCiz(g, govdeF, Yaricap, 3, 22);
                Tema.YuvarlatilmisDoldur(g, govdeF, Yaricap, dolgu);

                if (!_bildirim.Okundu)
                    Tema.SolSeritCiz(g, govdeF, SeritGenislik, Yaricap, renk);

                SimgeCiz(g, govde, renk);
                MetinleriCiz(g, govde);

                if (OkunduGorunur && !_okunduAlani.IsEmpty)
                    OkunduDugmesiCiz(g);
            }
            catch
            {
                // Cizim hatasi sessizce yutulur.
            }
        }

        private void SimgeCiz(Graphics g, Rectangle govde, Color renk)
        {
            if (govde.Width < SimgeSol + SimgeCap) return;

            var alan = new RectangleF(SimgeSol, govde.Y + (govde.Height - SimgeCap) / 2f, SimgeCap, SimgeCap);
            Tema.SimgeDairesi(g, _bildirim.Simge, Tema.FontGovdeKalin, Tema.Saydam(renk, 46), renk, alan);
        }

        private void MetinleriCiz(Graphics g, Rectangle govde)
        {
            // Metin blogu: sol 58, sag kenardan 16 px iceride. Baslik ve mesaj ayni sutunu paylasir.
            int mesajGenislik = ClientSize.Width - MetinSol - MetinSagBosluk;
            if (mesajGenislik < 12) return;

            float sagSinir = MetinSol + mesajGenislik;

            // --- Sag ustte zaman ---
            string zaman = _bildirim.ZamanMetni;
            float zamanGenislik = 0f;
            if (!string.IsNullOrEmpty(zaman))
            {
                zamanGenislik = g.MeasureString(zaman, Tema.FontMini).Width + 2f;
                var zamanAlani = new RectangleF(sagSinir - zamanGenislik, govde.Y + BaslikUst,
                                                zamanGenislik, BaslikYukseklik);
                using (var f = new SolidBrush(Tema.MetinCokSoluk))
                    g.DrawString(zaman, Tema.FontMini, f, zamanAlani, Tema.SagOrta);
            }

            // --- 1. satir: baslik (tek satir; zaman metnine yer birakir) ---
            float baslikGenislik = mesajGenislik - zamanGenislik - BaslikZamanBosluk;
            if (baslikGenislik > 8f)
            {
                var baslikAlani = new RectangleF(MetinSol, govde.Y + BaslikUst, baslikGenislik, BaslikYukseklik);
                string baslik = Tema.Kisalt(g, _bildirim.Baslik, Tema.FontGovdeKalin, baslikGenislik);
                using (var f = new SolidBrush(Tema.Metin))
                    g.DrawString(baslik, Tema.FontGovdeKalin, f, baslikAlani, Tema.SolOrta);
            }

            // --- 2. blok: mesaj, en fazla iki satir sarar ---
            if (string.IsNullOrEmpty(_bildirim.Mesaj)) return;

            int mesajYukseklik = (int)Math.Ceiling(Tema.FontKucuk.GetHeight(g) * 2f) + 2;
            var mesajAlani = new RectangleF(MetinSol, govde.Y + MesajUst, mesajGenislik, mesajYukseklik);

            using (var f = new SolidBrush(Tema.MetinSoluk))
                g.DrawString(_bildirim.Mesaj, Tema.FontKucuk, f, mesajAlani, MesajBicimi);
        }

        private void OkunduDugmesiCiz(Graphics g)
        {
            int alfa = _okunduUstunde ? 72 : 40;
            var alan = new RectangleF(_okunduAlani.X, _okunduAlani.Y, _okunduAlani.Width, _okunduAlani.Height);

            using (var f = new SolidBrush(Tema.Saydam(Tema.Tamam, alfa)))
                g.FillEllipse(f, alan);

            using (var f = new SolidBrush(Tema.Tamam))
                g.DrawString("✓", Tema.FontKucukKalin, f, alan, Tema.OrtaOrta);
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
                catch (Exception ex) { Veritabani.Hata("BildirimSatiri.Dispose", ex); }
            }

            base.Dispose(disposing);
        }
    }
}
