using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using FinansTakip.Core;

namespace FinansTakip.Controls
{
    /// <summary>
    /// Ekranin sag alt kosesinde belirip kendiliginden kapanan bildirim balonu.
    ///
    /// Yasam dongusu (tek 15 ms timer):
    ///   Giris  -> saydamlik 0 => 0,98 ve X sagdan 40 px kayarak yerine oturur (~220 ms)
    ///   Bekle  -> 6 sn sayar; fare balonun uzerindeyken sayac DURUR
    ///   Cikis  -> saydamlik 0'a soner ve form kendini kapatir
    ///
    /// Ayni anda en fazla 4 balon durur. Yeni gelen listenin en ustune eklenir,
    /// mevcut balonlar 100 px yukari kayar. Bir balon kapaninca kalanlar
    /// yumusak bir gecisle asagi toplanir.
    ///
    /// Odak calmaz: ShowWithoutActivation + WS_EX_NOACTIVATE + WS_EX_TOOLWINDOW.
    /// </summary>
    public sealed class AkanBildirim : Form
    {
        // ---------- Pencere stilleri ----------
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        // ---------- Olcu sabitleri ----------
        private const int Genislik = 360;
        private const int Yukseklik = 92;
        private const float Yaricap = 12f;          // pencere paneli kose yaricapi
        private const int SeritGenislik = 5;        // soldaki renk seridi
        private const int SimgeSol = 18;
        private const int SimgeCap = 34;
        private const int MetinSol = 64;
        private const int KapatCap = 18;
        private const int KapatSagBosluk = 12;
        private const int KapatUstBosluk = 12;

        // ---------- Yerlesim sabitleri ----------
        private const int KenarBosluk = 24;         // calisma alani kosesinden ic bosluk
        private const int YuvaYuksekligi = 100;     // 92 govde + 8 aralik
        private const int EnFazlaBalon = 4;

        // ---------- Animasyon sabitleri ----------
        private const int Aralik = 15;              // ms, tema kurali
        private const int GirisSuresi = 220;        // ms
        private const int YasamSuresi = 6000;       // ms
        private const int KaymaMesafesi = 40;       // px, sagdan iceri kayma
        private const double EnFazlaSaydamlik = 0.98;
        private const float YKaymaOrani = 0.24f;    // dikey toplanma yumusakligi
        private const float HoverAdimi = 0.18f;

        private enum Evre { Giris, Bekle, Cikis }

        // ---------- Acik balonlar ----------
        private static readonly List<AkanBildirim> _acik = new List<AkanBildirim>();

        // ---------- Durum ----------
        private readonly Bildirim _bildirim;
        private System.Windows.Forms.Timer _zamanlayici;

        private Evre _evre = Evre.Giris;
        private float _girisT;                      // 0 = gorunmez, 1 = tam yerinde
        private int _bekleyen;                      // ms
        private bool _basladi;

        private int _hedefX;
        private int _hedefY;
        private float _gorunenY;
        private double _sonSaydamlik = -1.0;

        private bool _fareIcerde;
        private float _kapatT;                      // kapatma dugmesi hover gecisi
        private float _kapatHedef;
        private Rectangle _kapatAlani = Rectangle.Empty;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private AkanBildirim(Bildirim bildirim)
        {
            _bildirim = bildirim ?? new Bildirim();

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            MinimizeBox = false;
            MaximizeBox = false;
            ControlBox = false;
            KeyPreview = false;
            Text = string.Empty;
            BackColor = Tema.Kutu;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            ClientSize = new Size(Genislik, Yukseklik);
            Size = new Size(Genislik, Yukseklik);
            Opacity = 0.0;

            AlanlariHesapla();
            BolgeyiTazele();

            _zamanlayici = new System.Windows.Forms.Timer();
            _zamanlayici.Interval = Aralik;
            _zamanlayici.Tick += ZamanlayiciTick;
        }

        /// <summary>Balonun tasidigi bildirim.</summary>
        public Bildirim Bildirim
        {
            get { return _bildirim; }
        }

        /// <summary>Su an ekranda duran balon sayisi.</summary>
        public static int AcikSayisi
        {
            get { return _acik.Count; }
        }

        /// <summary>Balon acilirken hicbir pencerenin odagini calmaz.</summary>
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        private void AlanlariHesapla()
        {
            int en = ClientSize.Width > 0 ? ClientSize.Width : Genislik;
            _kapatAlani = new Rectangle(en - KapatSagBosluk - KapatCap,
                                        KapatUstBosluk, KapatCap, KapatCap);
        }

        /// <summary>Yuvarlak koseleri pencere bolgesine uygular.</summary>
        private void BolgeyiTazele()
        {
            try
            {
                var eski = Region;
                var govde = new RectangleF(0, 0, ClientSize.Width, ClientSize.Height);
                using (var yol = Tema.YuvarlatilmisYol(govde, Yaricap))
                    Region = new Region(yol);
                if (eski != null) eski.Dispose();
            }
            catch { /* kose yuvarlama kritik degil */ }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            AlanlariHesapla();
            BolgeyiTazele();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            BolgeyiTazele();
        }

        // ------------------------------------------------------------------
        // Statik yonetim
        // ------------------------------------------------------------------

        /// <summary>
        /// Verilen bildirim icin sag alt kosede bir balon acar.
        /// Hata olursa sessizce vazgecer; kullaniciya kesinlikle pencere acmaz.
        /// </summary>
        public static void Goster(Bildirim bildirim)
        {
            if (bildirim == null) return;

            AkanBildirim balon = null;
            try
            {
                // Sinir asildiysa en eski balonu aninda kaldir.
                while (_acik.Count >= EnFazlaBalon)
                {
                    AkanBildirim enEski = _acik[_acik.Count - 1];
                    _acik.RemoveAt(_acik.Count - 1);
                    try
                    {
                        if (enEski != null && !enEski.IsDisposed) enEski.Close();
                    }
                    catch { /* zaten kapanmis olabilir */ }
                }

                balon = new AkanBildirim(bildirim);
                _acik.Insert(0, balon);          // en yeni = listenin en ustu

                KonumlariTazele();               // yeni balon alt yuvaya, digerleri yukari
                balon.Show();                    // ShowDialog KULLANILMAZ
                balon.Basla();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("AkanBildirim.Goster", ex);
                try
                {
                    if (balon != null)
                    {
                        _acik.Remove(balon);
                        if (!balon.IsDisposed) balon.Dispose();
                    }
                }
                catch { /* temizlik sirasinda olusan hata yutulur */ }
            }
        }

        /// <summary>Ekrandaki tum balonlari kapatir.</summary>
        public static void TumunuKapat()
        {
            try
            {
                AkanBildirim[] kopya = _acik.ToArray();
                _acik.Clear();

                for (int i = 0; i < kopya.Length; i++)
                {
                    AkanBildirim b = kopya[i];
                    if (b == null || b.IsDisposed) continue;
                    try { b.Close(); }
                    catch { /* tek balonun kapanmamasi digerlerini engellemez */ }
                }
            }
            catch (Exception ex) { Veritabani.Hata("AkanBildirim.TumunuKapat", ex); }
        }

        private static Rectangle CalismaAlani()
        {
            try
            {
                Screen ekran = Screen.PrimaryScreen;
                if (ekran != null) return Screen.GetWorkingArea(ekran.Bounds);
            }
            catch { /* asagidaki guvenli deger kullanilir */ }
            return new Rectangle(0, 0, 1280, 720);
        }

        /// <summary>Listedeki her balona hedef konumunu bildirir (0 = en alt yuva).</summary>
        private static void KonumlariTazele()
        {
            try
            {
                Rectangle alan = CalismaAlani();
                int x = alan.Right - KenarBosluk - Genislik;

                for (int i = 0; i < _acik.Count; i++)
                {
                    AkanBildirim b = _acik[i];
                    if (b == null || b.IsDisposed) continue;

                    int y = alan.Bottom - KenarBosluk - Yukseklik - i * YuvaYuksekligi;
                    if (y < alan.Top + 8) y = alan.Top + 8;
                    b.HedefeYerlestir(x, y);
                }
            }
            catch (Exception ex) { Veritabani.Hata("AkanBildirim.KonumlariTazele", ex); }
        }

        // ------------------------------------------------------------------
        // Ornek yasam dongusu
        // ------------------------------------------------------------------

        private void HedefeYerlestir(int x, int y)
        {
            _hedefX = x;
            _hedefY = y;

            if (_basladi) return;

            // Henuz baslamadiysa dikey konuma aninda otur, yatayda kayma payi birak.
            _gorunenY = y;
            try { Location = new Point(x + KaymaMesafesi, y); }
            catch { /* konum ayarlanamazsa animasyon yine de duzeltir */ }
        }

        private void Basla()
        {
            if (_basladi) return;
            _basladi = true;
            _evre = Evre.Giris;
            _girisT = 0f;
            _bekleyen = 0;

            if (_zamanlayici != null) _zamanlayici.Start();
        }

        /// <summary>Cikis animasyonunu baslatir; bitince form kendini kapatir.</summary>
        private void KapanmayaBasla()
        {
            if (_evre == Evre.Cikis) return;
            _evre = Evre.Cikis;

            // Balon hic gorunmeden kapatiliyorsa beklemeden kapan.
            if (!_basladi || _zamanlayici == null || !_zamanlayici.Enabled)
            {
                try { Close(); }
                catch { /* zaten kapaniyor olabilir */ }
            }
        }

        private void ZamanlayiciTick(object gonderen, EventArgs e)
        {
            if (IsDisposed || Disposing) return;

            try
            {
                bool konumDegisti = false;

                // 1) Dikey toplanma: hedef yuvaya yumusak kayis.
                float fark = _hedefY - _gorunenY;
                if (Math.Abs(fark) > 0.6f)
                {
                    _gorunenY += fark * YKaymaOrani;
                    konumDegisti = true;
                }
                else if (Math.Abs(fark) > 0.001f)
                {
                    _gorunenY = _hedefY;
                    konumDegisti = true;
                }

                // 2) Evre ilerlemesi.
                switch (_evre)
                {
                    case Evre.Giris:
                        _girisT += Aralik / (float)GirisSuresi;
                        if (_girisT >= 1f)
                        {
                            _girisT = 1f;
                            _evre = Evre.Bekle;
                        }
                        break;

                    case Evre.Bekle:
                        // Fare uzerindeyken sayac durur.
                        if (!_fareIcerde)
                        {
                            _bekleyen += Aralik;
                            if (_bekleyen >= YasamSuresi) _evre = Evre.Cikis;
                        }
                        break;

                    case Evre.Cikis:
                        _girisT -= Aralik / (float)GirisSuresi;
                        if (_girisT <= 0f)
                        {
                            _girisT = 0f;
                            if (_zamanlayici != null) _zamanlayici.Stop();
                            try { Close(); }
                            catch { /* kapanis sirasinda olusan hata yutulur */ }
                            return;
                        }
                        break;
                }

                // 3) Saydamlik + yatay kayma.
                float y = Tema.Yumusat(_girisT);

                double saydamlik = EnFazlaSaydamlik * y;
                if (Math.Abs(saydamlik - _sonSaydamlik) > 0.004)
                {
                    _sonSaydamlik = saydamlik;
                    Opacity = saydamlik;
                }

                int x = _hedefX + (int)Math.Round(KaymaMesafesi * (1f - y));
                int cizilenY = (int)Math.Round(_gorunenY);
                if (konumDegisti || Location.X != x || Location.Y != cizilenY)
                    Location = new Point(x, cizilenY);

                // 4) Kapatma dugmesi hover gecisi.
                if (Math.Abs(_kapatHedef - _kapatT) > 0.004f)
                {
                    _kapatT += (_kapatHedef - _kapatT) * HoverAdimi;
                    if (Math.Abs(_kapatHedef - _kapatT) <= 0.01f) _kapatT = _kapatHedef;
                    Invalidate(_kapatAlani);
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("AkanBildirim.ZamanlayiciTick", ex);
                try
                {
                    if (_zamanlayici != null) _zamanlayici.Stop();
                    Close();
                }
                catch { /* temizlik hatasi yutulur */ }
            }
        }

        // ------------------------------------------------------------------
        // Fare
        // ------------------------------------------------------------------

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _fareIcerde = true;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _fareIcerde = false;
            if (Math.Abs(_kapatHedef - 0f) > 0.001f)
            {
                _kapatHedef = 0f;
                Invalidate(_kapatAlani);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _fareIcerde = true;

            float hedef = _kapatAlani.Contains(e.Location) ? 1f : 0f;
            if (Math.Abs(hedef - _kapatHedef) > 0.001f) _kapatHedef = hedef;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            // Govdeye de kapatma alanina da tiklansa balon kapanir.
            KapanmayaBasla();
        }

        // ------------------------------------------------------------------
        // Cizim
        // ------------------------------------------------------------------

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Zemin OnPaint icinde ciziliyor; burada bir sey yapilmaz (titreme olmaz).
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;

            try
            {
                Tema.CizimKalitesi(g);

                var govde = new RectangleF(0, 0, ClientSize.Width, ClientSize.Height);
                if (govde.Width <= 8 || govde.Height <= 8) return;

                Color anaRenk = _bildirim.Renk;

                // 1) Zemin
                using (var zemin = new SolidBrush(Tema.Kutu))
                    g.FillRectangle(zemin, govde);

                // 2) Sol renk seridi (koseler pencere bolgesi tarafindan kirpilir)
                using (var serit = new SolidBrush(anaRenk))
                    g.FillRectangle(serit, new RectangleF(0, 0, SeritGenislik, govde.Height));

                // 3) Simge dairesi
                var daire = new RectangleF(SimgeSol, (govde.Height - SimgeCap) / 2f, SimgeCap, SimgeCap);
                Tema.SimgeDairesi(g, _bildirim.Simge, Tema.FontGovdeKalin,
                                  Tema.Saydam(anaRenk, 38), anaRenk, daire);

                // 4) Metin sutunu
                float metinSag = _kapatAlani.Left - 8f;
                float metinGenislik = metinSag - MetinSol;

                if (metinGenislik > 24f)
                {
                    string baslik = (_bildirim.Baslik ?? string.Empty).Trim();
                    string mesaj = (_bildirim.Mesaj ?? string.Empty).Trim();

                    if (baslik.Length == 0 && mesaj.Length == 0)
                    {
                        // Bos durum: ciplak birakilmaz.
                        var bosAlan = new RectangleF(MetinSol, 0, metinGenislik, govde.Height);
                        using (var f = new SolidBrush(Tema.MetinCokSoluk))
                            g.DrawString("Yeni bildirim", Tema.FontGovde, f, bosAlan, Tema.SolOrta);
                    }
                    else if (mesaj.Length == 0)
                    {
                        // Tek satirlik bildirim: baslik dikeyde ortalanir.
                        var baslikAlani = new RectangleF(MetinSol, 0, metinGenislik, govde.Height);
                        using (var f = new SolidBrush(Tema.Metin))
                            g.DrawString(Tema.Kisalt(g, baslik, Tema.FontGovdeKalin, metinGenislik),
                                         Tema.FontGovdeKalin, f, baslikAlani, Tema.SolOrta);
                    }
                    else
                    {
                        if (baslik.Length == 0) baslik = _bildirim.TurEtiketi;

                        var baslikAlani = new RectangleF(MetinSol, 26f, metinGenislik, 20f);
                        using (var f = new SolidBrush(Tema.Metin))
                            g.DrawString(Tema.Kisalt(g, baslik, Tema.FontGovdeKalin, metinGenislik),
                                         Tema.FontGovdeKalin, f, baslikAlani, Tema.SolOrta);

                        var mesajAlani = new RectangleF(MetinSol, 46f, metinGenislik, 18f);
                        using (var f = new SolidBrush(Tema.MetinSoluk))
                            g.DrawString(Tema.Kisalt(g, TekSatir(mesaj), Tema.FontKucuk, metinGenislik),
                                         Tema.FontKucuk, f, mesajAlani, Tema.SolOrta);
                    }
                }

                // 5) Kapatma dugmesi
                float kt = Tema.Yumusat(_kapatT);
                if (kt > 0.01f)
                {
                    var kapatF = new RectangleF(_kapatAlani.X, _kapatAlani.Y,
                                                _kapatAlani.Width, _kapatAlani.Height);
                    Tema.YuvarlatilmisDoldur(g, kapatF, 6f, Tema.Saydam(Tema.Kritik, (int)(34 * kt)));
                }

                using (var f = new SolidBrush(Tema.Karistir(Tema.MetinCokSoluk, Tema.KritikKoyu, kt)))
                    g.DrawString("✕", Tema.FontKucukKalin, f,
                                 new RectangleF(_kapatAlani.X, _kapatAlani.Y,
                                                _kapatAlani.Width, _kapatAlani.Height),
                                 Tema.OrtaOrta);

                // 6) Kenarlik
                var cerceve = new RectangleF(0.5f, 0.5f, govde.Width - 1f, govde.Height - 1f);
                Tema.YuvarlatilmisCerceve(g, cerceve, Yaricap, Tema.Cizgi, 1f);
            }
            catch
            {
                // Cizim hatasi sessizce yutulur; kullaniciya pencere acilmaz.
            }
        }

        /// <summary>Cok satirli mesaji tek satira indirger (toast tek satir gosterir).</summary>
        private static string TekSatir(string metin)
        {
            if (string.IsNullOrEmpty(metin)) return string.Empty;
            return metin.Replace("\r\n", " · ").Replace('\r', ' ').Replace('\n', ' ');
        }

        // ------------------------------------------------------------------
        // Kapanis
        // ------------------------------------------------------------------

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                if (_zamanlayici != null) _zamanlayici.Stop();
            }
            catch { /* durdurma hatasi onemli degil */ }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try
            {
                _acik.Remove(this);
                KonumlariTazele();     // kalanlar yumusakca asagi toplanir
            }
            catch (Exception ex) { Veritabani.Hata("AkanBildirim.OnFormClosed", ex); }

            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try
                {
                    _acik.Remove(this);
                    if (_zamanlayici != null)
                    {
                        _zamanlayici.Stop();
                        _zamanlayici.Tick -= ZamanlayiciTick;
                        _zamanlayici.Dispose();
                        _zamanlayici = null;
                    }
                }
                catch { /* temizlik hatasi yutulur */ }
            }
            base.Dispose(disposing);
        }
    }
}
