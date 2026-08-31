using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using FinansTakip.Core;

namespace FinansTakip.Controls
{
    /// <summary>
    /// Ana formun uzerine binen, sagdan kayarak acilan bildirim merkezi.
    /// Dock kullanmaz; konumlandirma MainForm'a aittir, panel yalnizca X eksenini animasyonlar.
    /// </summary>
    public sealed class BildirimPaneli : Panel
    {
        // ---------- Olcu sabitleri ----------
        public const int SabitGenislik = 380;

        private const int BaslikYukseklik = 60;

        // Filtre seridi iki satirlidir: ustte sekmeler, altta eylem baglantilari.
        private const int SekmeSatirY = 8;
        private const int SekmeYukseklik = 30;
        private const int EylemSatirY = 42;
        private const int EylemYukseklik = 26;
        private const int FiltreYukseklik = EylemSatirY + EylemYukseklik + 6;   // 74

        private const int GolgeGenislik = 10;      // sol kenardaki yumusak golgenin genisligi
        private const int SolBosluk = GolgeGenislik + 1;
        private const int KenarBosluk = 14;
        private const int KucukBosluk = 6;
        private const int KapatCap = 28;
        private const int SekmeIcBosluk = 13;      // sekme metninin tek taraftaki ic boslugu (toplam 26)
        private const float SekmeYaricap = 8f;
        private const int EylemIcBosluk = 8;       // eylem baglantisinin metin disina eklenen toplam payi
        private const int DarPanelEsigi = 320;     // bunun altinda sagdaki eylemin metni kisalir
        private const int GolgeAlfa = 38;

        // Sagdaki eylem baglantisinin genis ve dar hali.
        private const string TemizleUzunMetin = "Okunmuşları temizle";
        private const string TemizleKisaMetin = "Temizle";

        // ---------- Animasyon ----------
        private const int AnimasyonAraligi = 15;
        private const float AnimasyonAdimi = 0.14f;

        private static readonly string[] SekmeEtiketleri = { "Tümü", "Okunmamış" };

        private readonly Panel _baslikSerit;
        private readonly Panel _filtreSerit;
        private readonly FlowLayoutPanel _liste;
        private readonly Button _kapatDugme;
        private readonly Button _tumunuOkuDugme;
        private readonly Button _temizleDugme;
        private readonly ToolTip _ipucu;
        private readonly System.Windows.Forms.Timer _kaydirmaZaman;

        private readonly Rectangle[] _sekmeAlanlari = new Rectangle[SekmeEtiketleri.Length];
        private int _sekmeUstunde = -1;
        private bool _sadeceOkunmamis;

        private bool _acik;
        private int _baslangicX;
        private int _hedefX;
        private float _animT = 1f;
        private bool _abone;
        private bool _yenileniyor;

        /// <summary>Baslik rozetinde gosterilen okunmamis sayisi. Paint icinde ASLA sorgu calistirilmaz.</summary>
        private int _okunmamisSayisi;

        // ---------- Olaylar ----------

        /// <summary>Bir bildirim satirina tiklandi (ilgili kayda gitmek icin).</summary>
        public event EventHandler<Bildirim> BildirimTiklandi;

        /// <summary>Kapat dugmesine basildi.</summary>
        public event EventHandler KapatIstendi;

        public BildirimPaneli()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            BackColor = Tema.Kutu;
            Width = SabitGenislik;
            Padding = new Padding(SolBosluk, 0, 0, 0);
            Visible = false;
            TabStop = false;

            _ipucu = new ToolTip();
            _ipucu.InitialDelay = 420;
            _ipucu.ReshowDelay = 160;
            _ipucu.AutoPopDelay = 12000;

            // --- Orta: bildirim listesi (Dock = Fill oldugu icin ILK eklenir) ---
            _liste = new FlowLayoutPanel();
            _liste.Dock = DockStyle.Fill;
            _liste.FlowDirection = FlowDirection.TopDown;
            _liste.WrapContents = false;
            _liste.AutoScroll = true;
            // Ust bosluk 10 -> 14: ilk kartin golgesi filtre seridinin altina girmesin.
            _liste.Padding = new Padding(14, 14, 10, 14);
            _liste.BackColor = Tema.Kutu;
            _liste.ClientSizeChanged += ListeBoyutDegisti;
            Tema.CiftArabellek(_liste);

            // --- Filtre seridi ---
            _filtreSerit = new Panel();
            _filtreSerit.Dock = DockStyle.Top;
            _filtreSerit.Height = FiltreYukseklik;
            _filtreSerit.BackColor = Tema.Kutu;
            _filtreSerit.Paint += FiltreSeritCiz;
            _filtreSerit.MouseMove += FiltreSeritFareHareket;
            _filtreSerit.MouseLeave += FiltreSeritFareCikti;
            _filtreSerit.MouseClick += FiltreSeritTiklandi;
            _filtreSerit.Resize += FiltreSeritBoyutDegisti;
            Tema.CiftArabellek(_filtreSerit);

            _tumunuOkuDugme = BagDugmesiKur("Tümünü okundu işaretle", Tema.Bilgi);
            _tumunuOkuDugme.Click += TumunuOkuTiklandi;
            _ipucu.SetToolTip(_tumunuOkuDugme, "Listedeki bütün bildirimleri okundu yapar.");

            _temizleDugme = BagDugmesiKur(TemizleUzunMetin, Tema.MetinSoluk);
            _temizleDugme.Click += TemizleTiklandi;
            _ipucu.SetToolTip(_temizleDugme, "Okunmuş bildirimleri listeden siler.");

            _filtreSerit.Controls.Add(_tumunuOkuDugme);
            _filtreSerit.Controls.Add(_temizleDugme);

            // --- Baslik seridi ---
            _baslikSerit = new Panel();
            _baslikSerit.Dock = DockStyle.Top;
            _baslikSerit.Height = BaslikYukseklik;
            _baslikSerit.BackColor = Tema.Kutu;
            _baslikSerit.Paint += BaslikSeritCiz;
            _baslikSerit.Resize += BaslikSeritBoyutDegisti;
            Tema.CiftArabellek(_baslikSerit);

            _kapatDugme = new Button();
            _kapatDugme.Text = "✕";
            _kapatDugme.Size = new Size(KapatCap, KapatCap);
            _kapatDugme.FlatStyle = FlatStyle.Flat;
            _kapatDugme.FlatAppearance.BorderSize = 0;
            _kapatDugme.FlatAppearance.MouseOverBackColor = Tema.KutuHover;
            _kapatDugme.FlatAppearance.MouseDownBackColor = Tema.KutuHover;
            _kapatDugme.BackColor = Tema.Kutu;
            _kapatDugme.ForeColor = Tema.MetinSoluk;
            _kapatDugme.Font = Tema.FontGovde;
            _kapatDugme.Cursor = Cursors.Hand;
            _kapatDugme.TabStop = false;
            _kapatDugme.Click += KapatTiklandi;
            _ipucu.SetToolTip(_kapatDugme, "Bildirim panelini kapat");
            _baslikSerit.Controls.Add(_kapatDugme);

            // Dock sirasi: koleksiyonun sonundaki once yerlesir.
            Controls.Add(_liste);
            Controls.Add(_filtreSerit);
            Controls.Add(_baslikSerit);

            _kaydirmaZaman = new System.Windows.Forms.Timer();
            _kaydirmaZaman.Interval = AnimasyonAraligi;
            _kaydirmaZaman.Tick += KaydirmaTick;

            try
            {
                BildirimMotoru.Degisti += MotorDegisti;
                _abone = true;
            }
            catch (Exception ex) { Veritabani.Hata("BildirimPaneli.Kurulum", ex); }
        }

        private static Button BagDugmesiKur(string metin, Color renk)
        {
            var d = new Button();
            d.Text = metin;
            d.FlatStyle = FlatStyle.Flat;
            d.FlatAppearance.BorderSize = 0;
            d.FlatAppearance.MouseOverBackColor = Tema.KutuHover;
            d.FlatAppearance.MouseDownBackColor = Tema.KutuHover;
            d.BackColor = Tema.Kutu;
            d.ForeColor = renk;
            d.Font = Tema.FontKucuk;
            d.Cursor = Cursors.Hand;
            d.TabStop = false;
            d.AutoSize = false;
            d.AutoEllipsis = false;     // genislik metne gore olculdugu icin kirpma yasak
            d.Height = EylemYukseklik;
            d.TextAlign = ContentAlignment.MiddleCenter;
            return d;
        }

        // ------------------------------------------------------------------
        // Durum
        // ------------------------------------------------------------------

        /// <summary>Panel su an acik mi?</summary>
        public bool Acik
        {
            get { return _acik; }
        }

        /// <summary>Yalnizca okunmamislar sekmesi secili mi?</summary>
        public bool SadeceOkunmamis
        {
            get { return _sadeceOkunmamis; }
        }

        // ------------------------------------------------------------------
        // Ac / Kapat / Kaydirma
        // ------------------------------------------------------------------

        private int AcikX()
        {
            return Parent != null ? Math.Max(0, Parent.ClientSize.Width - Width) : 0;
        }

        private int KapaliX()
        {
            return Parent != null ? Parent.ClientSize.Width : Left + Width;
        }

        public void Ac()
        {
            try
            {
                if (_acik && Visible)
                {
                    KaydirmayaBasla(AcikX());
                    return;
                }

                _acik = true;
                if (!Visible)
                {
                    Left = KapaliX();
                    Visible = true;
                }
                BringToFront();
                Tazele();
                KaydirmayaBasla(AcikX());
            }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimPaneli.Ac", ex);
            }
        }

        public void Kapat()
        {
            try
            {
                if (!_acik && !Visible) return;
                _acik = false;
                KaydirmayaBasla(KapaliX());
            }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimPaneli.Kapat", ex);
            }
        }

        public void Degistir()
        {
            if (_acik) Kapat(); else Ac();
        }

        /// <summary>Ana form yeniden boyutlandiginda paneli animasyonsuz olarak dogru yere oturtur.</summary>
        public void KonumuTazele()
        {
            try
            {
                _kaydirmaZaman.Stop();
                _animT = 1f;
                Left = _acik ? AcikX() : KapaliX();
                Visible = _acik;
                if (_acik) BringToFront();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimPaneli.KonumuTazele", ex);
            }
        }

        private void KaydirmayaBasla(int hedef)
        {
            _baslangicX = Left;
            _hedefX = hedef;

            if (_baslangicX == _hedefX)
            {
                _animT = 1f;
                _kaydirmaZaman.Stop();
                if (!_acik) Visible = false;
                return;
            }

            _animT = 0f;
            if (!_kaydirmaZaman.Enabled) _kaydirmaZaman.Start();
        }

        private void KaydirmaTick(object gonderen, EventArgs e)
        {
            _animT += AnimasyonAdimi;
            if (_animT > 1f) _animT = 1f;

            float t = Tema.Yumusat(_animT);
            Left = (int)Math.Round(_baslangicX + (_hedefX - _baslangicX) * t);

            if (_animT >= 1f)
            {
                _kaydirmaZaman.Stop();
                Left = _hedefX;
                if (!_acik) Visible = false;
            }
        }

        // ------------------------------------------------------------------
        // Liste
        // ------------------------------------------------------------------

        private int KartGenisligi()
        {
            int g = _liste.ClientSize.Width - _liste.Padding.Horizontal;
            return g < 120 ? 120 : g;
        }

        private void ListeBoyutDegisti(object gonderen, EventArgs e)
        {
            try
            {
                int g = KartGenisligi();
                foreach (Control c in _liste.Controls)
                    if (c.Width != g) c.Width = g;
            }
            catch (Exception ex) { Veritabani.Hata("BildirimPaneli.ListeBoyutDegisti", ex); }
        }

        /// <summary>Listeyi secili sekmeye gore bastan doldurur.</summary>
        public void Tazele()
        {
            if (_yenileniyor) return;
            _yenileniyor = true;

            var eskiler = new List<Control>();

            try
            {
                foreach (Control c in _liste.Controls) eskiler.Add(c);

                List<Bildirim> kayitlar;
                try
                {
                    kayitlar = BildirimMotoru.Getir(200, _sadeceOkunmamis);
                }
                catch (Exception ex)
                {
                    Veritabani.Hata("BildirimPaneli.Tazele.Getir", ex);
                    kayitlar = new List<Bildirim>();
                }

                _liste.SuspendLayout();
                _liste.Controls.Clear();

                int genislik = KartGenisligi();

                if (kayitlar == null || kayitlar.Count == 0)
                {
                    var bos = new Label();
                    bos.Text = "Şimdilik bildirim yok.";
                    bos.AutoSize = false;
                    bos.TextAlign = ContentAlignment.MiddleCenter;
                    bos.Font = Tema.FontGovde;
                    bos.ForeColor = Tema.MetinSoluk;
                    bos.BackColor = Tema.Kutu;
                    bos.Width = genislik;
                    bos.Height = 64;
                    bos.Margin = new Padding(0, 40, 0, 0);
                    _liste.Controls.Add(bos);
                }
                else
                {
                    for (int i = 0; i < kayitlar.Count; i++)
                    {
                        var satir = new BildirimSatiri(kayitlar[i]);
                        satir.Width = genislik;
                        satir.Tiklandi += SatirTiklandi;
                        satir.OkunduIstendi += SatirOkunduIstendi;
                        _liste.Controls.Add(satir);
                        _ipucu.SetToolTip(satir, satir.IpucuMetni());
                    }
                }

                _liste.ResumeLayout(true);
                OkunmamisSayisiniTazele();
                _baslikSerit.Invalidate();
                _filtreSerit.Invalidate();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimPaneli.Tazele", ex);
            }
            finally
            {
                // Eski kontroller once listeden cikarildi, simdi guvenle serbest birakilir.
                for (int i = 0; i < eskiler.Count; i++)
                {
                    try
                    {
                        var s = eskiler[i] as BildirimSatiri;
                        if (s != null)
                        {
                            s.Tiklandi -= SatirTiklandi;
                            s.OkunduIstendi -= SatirOkunduIstendi;
                            if (_ipucu != null) _ipucu.SetToolTip(s, null);
                        }
                        eskiler[i].Dispose();
                    }
                    catch { /* tek bir kartin serbest birakilamamasi kritik degil */ }
                }

                _yenileniyor = false;
            }
        }

        private void SatirTiklandi(object gonderen, Bildirim b)
        {
            if (b == null) return;

            try
            {
                if (!b.Okundu)
                {
                    b.Okundu = true;
                    BildirimMotoru.OkunduYap(b.Id);
                }

                var h = BildirimTiklandi;
                if (h != null) h(this, b);
            }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimPaneli.SatirTiklandi", ex);
                MessageBox.Show("Bildirim açılamadı.", "Bildirimler",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SatirOkunduIstendi(object gonderen, Bildirim b)
        {
            if (b == null) return;

            try
            {
                b.Okundu = true;
                // OkunduYap -> BildirimMotoru.Degisti -> MotorDegisti zaten tazeliyor.
                // Buradan ikinci bir tazeleme istenmez (listenin uc kez kurulmasina yol aciyordu).
                BildirimMotoru.OkunduYap(b.Id);
            }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimPaneli.SatirOkunduIstendi", ex);
                MessageBox.Show("Bildirim okundu olarak işaretlenemedi.", "Bildirimler",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ------------------------------------------------------------------
        // Baslik seridi
        // ------------------------------------------------------------------

        private void BaslikSeritBoyutDegisti(object gonderen, EventArgs e)
        {
            if (_kapatDugme == null) return;
            _kapatDugme.Location = new Point(Math.Max(0, _baslikSerit.Width - KenarBosluk - KapatCap),
                                             (BaslikYukseklik - KapatCap) / 2);
        }

        private void BaslikSeritCiz(object gonderen, PaintEventArgs e)
        {
            var g = e.Graphics;

            try
            {
                Tema.CizimKalitesi(g);

                using (var zemin = new SolidBrush(Tema.Kutu))
                    g.FillRectangle(zemin, _baslikSerit.ClientRectangle);

                float ortaY = _baslikSerit.Height / 2f;

                const string baslik = "Bildirimler";
                float baslikGenislik = g.MeasureString(baslik, Tema.FontBaslik).Width;
                var baslikAlani = new RectangleF(KenarBosluk, 0f, baslikGenislik + 2f, _baslikSerit.Height);
                using (var f = new SolidBrush(Tema.Metin))
                    g.DrawString(baslik, Tema.FontBaslik, f, baslikAlani, Tema.SolOrta);

                int okunmamis = _okunmamisSayisi;      // onbellekten okunur; Paint icinde sorgu yok
                if (okunmamis > 0)
                {
                    string sayi = okunmamis > 99 ? "99+" : okunmamis.ToString(Tema.Tr);
                    Tema.RozetCiz(g, sayi, Tema.FontKucukKalin, Tema.Kritik, Tema.MetinTers,
                                  KenarBosluk + baslikGenislik + 8f, ortaY);
                }

                using (var kalem = new Pen(Tema.Cizgi, 1f))
                    g.DrawLine(kalem, 0, _baslikSerit.Height - 1, _baslikSerit.Width, _baslikSerit.Height - 1);
            }
            catch
            {
                // Cizim hatasi sessizce yutulur.
            }
        }

        /// <summary>
        /// Okunmamis sayisini veritabanindan bir kez okur ve alanda saklar.
        /// Yalnizca motor olayindan ve Tazele()'den cagrilir; cizim yolundan ASLA cagrilmaz.
        /// </summary>
        private void OkunmamisSayisiniTazele()
        {
            try { _okunmamisSayisi = BildirimMotoru.OkunmamisSayisi(); }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimPaneli.OkunmamisSayisiniTazele", ex);
                _okunmamisSayisi = 0;
            }
        }

        private void KapatTiklandi(object gonderen, EventArgs e)
        {
            var h = KapatIstendi;
            if (h != null) h(this, EventArgs.Empty);
        }

        // ------------------------------------------------------------------
        // Filtre seridi
        // ------------------------------------------------------------------

        private void FiltreSeritBoyutDegisti(object gonderen, EventArgs e)
        {
            FiltreYerlesimiHesapla();
            _filtreSerit.Invalidate();
        }

        private void FiltreYerlesimiHesapla()
        {
            if (_temizleDugme == null || _tumunuOkuDugme == null) return;

            // --- 1. satir: sekmeler ---
            int x = KenarBosluk;

            for (int i = 0; i < SekmeEtiketleri.Length; i++)
            {
                Size olcu = TextRenderer.MeasureText(SekmeEtiketleri[i], Tema.FontKucukKalin);
                int g = olcu.Width + SekmeIcBosluk * 2;
                _sekmeAlanlari[i] = new Rectangle(x, SekmeSatirY, g, SekmeYukseklik);
                x += g + KucukBosluk;
            }

            // --- 2. satir: eylem baglantilari ---
            int solGenislik = TextRenderer.MeasureText(_tumunuOkuDugme.Text, _tumunuOkuDugme.Font).Width + EylemIcBosluk;

            // Panel dar kaldiginda sagdaki eylemin metni bir kez kisaltilir; kirpilmaz.
            string temizleMetni = _filtreSerit.Width < DarPanelEsigi ? TemizleKisaMetin : TemizleUzunMetin;
            int sagGenislik = TextRenderer.MeasureText(temizleMetni, _temizleDugme.Font).Width + EylemIcBosluk;

            int solX = KenarBosluk;
            int sagKenar = _filtreSerit.Width - KenarBosluk;

            // Olculen genislikler yine cakisiyorsa (yuksek DPI) kisa metne dusulur.
            if (temizleMetni != TemizleKisaMetin &&
                solX + solGenislik + KucukBosluk + sagGenislik > sagKenar)
            {
                temizleMetni = TemizleKisaMetin;
                sagGenislik = TextRenderer.MeasureText(temizleMetni, _temizleDugme.Font).Width + EylemIcBosluk;
            }

            if (_temizleDugme.Text != temizleMetni) _temizleDugme.Text = temizleMetni;

            _tumunuOkuDugme.Bounds = new Rectangle(solX, EylemSatirY, solGenislik, EylemYukseklik);
            _tumunuOkuDugme.Visible = solX + solGenislik <= sagKenar;

            int sagX = sagKenar - sagGenislik;
            _temizleDugme.Bounds = new Rectangle(sagX, EylemSatirY, sagGenislik, EylemYukseklik);

            // Cakisacak kadar dar kalirsa ikincil eylem gizlenir; metin asla kirpilmaz.
            _temizleDugme.Visible = sagX >= _tumunuOkuDugme.Right + KucukBosluk;
        }

        private void FiltreSeritCiz(object gonderen, PaintEventArgs e)
        {
            var g = e.Graphics;

            try
            {
                Tema.CizimKalitesi(g);

                using (var zemin = new SolidBrush(Tema.Kutu))
                    g.FillRectangle(zemin, _filtreSerit.ClientRectangle);

                if (_sekmeAlanlari[0].Width <= 0) FiltreYerlesimiHesapla();

                for (int i = 0; i < SekmeEtiketleri.Length; i++)
                {
                    var alan = _sekmeAlanlari[i];
                    if (alan.Width <= 0) continue;

                    bool secili = (i == 1) == _sadeceOkunmamis;
                    var alanF = new RectangleF(alan.X, alan.Y, alan.Width, alan.Height);

                    if (secili)
                        Tema.YuvarlatilmisDoldur(g, alanF, SekmeYaricap, Tema.MarkaSiyah);
                    else if (_sekmeUstunde == i)
                        Tema.YuvarlatilmisDoldur(g, alanF, SekmeYaricap, Tema.KutuHover);

                    using (var f = new SolidBrush(secili ? Tema.MetinTers : Tema.MetinSoluk))
                        g.DrawString(SekmeEtiketleri[i], Tema.FontKucukKalin, f, alanF, Tema.OrtaOrta);
                }

                using (var kalem = new Pen(Tema.Cizgi, 1f))
                    g.DrawLine(kalem, 0, _filtreSerit.Height - 1, _filtreSerit.Width, _filtreSerit.Height - 1);
            }
            catch
            {
                // Cizim hatasi sessizce yutulur.
            }
        }

        private void FiltreSeritFareHareket(object gonderen, MouseEventArgs e)
        {
            int ustunde = -1;
            for (int i = 0; i < _sekmeAlanlari.Length; i++)
                if (_sekmeAlanlari[i].Contains(e.Location)) { ustunde = i; break; }

            if (ustunde == _sekmeUstunde) return;

            _sekmeUstunde = ustunde;
            _filtreSerit.Cursor = ustunde >= 0 ? Cursors.Hand : Cursors.Default;
            _filtreSerit.Invalidate();
        }

        private void FiltreSeritFareCikti(object gonderen, EventArgs e)
        {
            if (_sekmeUstunde == -1) return;
            _sekmeUstunde = -1;
            _filtreSerit.Cursor = Cursors.Default;
            _filtreSerit.Invalidate();
        }

        private void FiltreSeritTiklandi(object gonderen, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            for (int i = 0; i < _sekmeAlanlari.Length; i++)
            {
                if (!_sekmeAlanlari[i].Contains(e.Location)) continue;

                bool yeni = i == 1;
                if (yeni == _sadeceOkunmamis) return;

                _sadeceOkunmamis = yeni;
                _filtreSerit.Invalidate();
                Tazele();
                return;
            }
        }

        private void TumunuOkuTiklandi(object gonderen, EventArgs e)
        {
            try
            {
                BildirimMotoru.TumunuOkunduYap();
                Tazele();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimPaneli.TumunuOkuTiklandi", ex);
                MessageBox.Show("Bildirimler okundu olarak işaretlenemedi.", "Bildirimler",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void TemizleTiklandi(object gonderen, EventArgs e)
        {
            try
            {
                BildirimMotoru.Temizle(true);
                Tazele();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimPaneli.TemizleTiklandi", ex);
                MessageBox.Show("Bildirimler temizlenemedi.", "Bildirimler",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ------------------------------------------------------------------
        // Motor olayi
        // ------------------------------------------------------------------

        private void MotorDegisti(object gonderen, EventArgs e)
        {
            try
            {
                if (IsDisposed || Disposing || !IsHandleCreated) return;

                if (InvokeRequired)
                {
                    BeginInvoke(new Action(delegate { MotorDegisti(gonderen, e); }));
                    return;
                }

                OkunmamisSayisiniTazele();
                _baslikSerit.Invalidate();
                if (_acik) Tazele();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("BildirimPaneli.MotorDegisti", ex);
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

                using (var zemin = new SolidBrush(Tema.Kutu))
                    g.FillRectangle(zemin, ClientRectangle);

                if (Height <= 0) return;

                // Sola dogru yumusak golge: soldan GolgeGenislik kadar siyah -> seffaf.
                var golge = new Rectangle(1, 0, GolgeGenislik, Height);
                using (var f = new LinearGradientBrush(new Rectangle(golge.X, 0, golge.Width + 1, Height),
                                                       Color.FromArgb(GolgeAlfa, 0, 0, 0),
                                                       Color.FromArgb(0, 0, 0, 0),
                                                       LinearGradientMode.Horizontal))
                    g.FillRectangle(f, golge);

                // Sol kenar cizgisi
                using (var kalem = new Pen(Tema.Cizgi, 1f))
                    g.DrawLine(kalem, 0, 0, 0, Height);
            }
            catch
            {
                // Cizim hatasi sessizce yutulur.
            }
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
                    if (_abone)
                    {
                        BildirimMotoru.Degisti -= MotorDegisti;
                        _abone = false;
                    }

                    if (_kaydirmaZaman != null)
                    {
                        _kaydirmaZaman.Stop();
                        _kaydirmaZaman.Tick -= KaydirmaTick;
                        _kaydirmaZaman.Dispose();
                    }

                    if (_liste != null) _liste.ClientSizeChanged -= ListeBoyutDegisti;
                    if (_ipucu != null) _ipucu.Dispose();
                }
                catch (Exception ex) { Veritabani.Hata("BildirimPaneli.Dispose", ex); }
            }

            base.Dispose(disposing);
        }
    }
}
