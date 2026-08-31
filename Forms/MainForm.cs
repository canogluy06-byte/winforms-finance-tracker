using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;
using FinansTakip.Controls;
using FinansTakip.Core;

namespace FinansTakip.Forms
{
    /// <summary>
    /// Uygulamanin ana ekrani: ust serit, aylik takvim izgarasi,
    /// sag taraftaki ozet kartlari + yakin zamandakiler paneli,
    /// bildirim merkezi ve alt durum seridi.
    /// </summary>
    public sealed class MainForm : Form
    {
        // ---------------- Sabitler ----------------
        private const int UstSeritYuksekligi = 84;
        private const int AltSeritYuksekligi = 46;
        private const int SagPanelGenisligi = 348;
        private const int SagBaslikYuksekligi = 52;
        private const int OzetKartlariYuksekligi = 84;
        private const int GunAdlariYuksekligi = 30;
        private const int DugmeYuksekligi = 38;
        private const int KutuSayisi = 42;

        /// <summary>Ay gezinme "pill" zemininin ic bosluklari.</summary>
        private const int PillIcBosluk = 6;

        /// <summary>Ay basligi genisligi (dar pencerede de sigacak sekilde).</summary>
        private const int AyBaslikGenisligi = 180;

        /// <summary>Bildirim taramasi kac tick'te bir yapilir (30 sn * 10 = 5 dakika).</summary>
        private const int TaramaTickAraligi = 10;

        // ---------------- Durum ----------------
        private DateTime _aktifAy;                       // Gosterilen ayin ilk gunu
        private DateTime _seciliGun = DateTime.MinValue; // MinValue = secim yok
        private DateTime _sonBilinenGun = DateTime.Today;
        private DateTime _izgaraBaslangici = DateTime.Today;
        private Ozet _ozet = new Ozet();
        private Kayit _menuKaydi;

        private int _arsivAdedi;
        private int _gecikmisAdet;
        private int _buHaftaAdet;
        private decimal _buAyOdenen;

        private bool _akisOlcekleniyor;                  // AkisYenidenBoyutlandi yeniden girisini engeller

        private int _taramaSayaci;
        private string _yedekMetni = "Otomatik yedek: hazır";
        private bool _yedekHatasi;
        private DateTime _sonYedekBildirimGunu = DateTime.MinValue;

        // ---------------- Kontroller ----------------
        private CizimPaneli _ustSerit;
        private CizimPaneli _altSerit;
        private CizimPaneli _gunAdlari;
        private CizimPaneli _sagBaslik;
        private CizimPaneli _ozetKartlari;
        private Panel _sagPanel;
        private Panel _takvimKapsayici;
        private FlowLayoutPanel _akis;
        private TableLayoutPanel _izgara;
        private readonly DayBox[] _kutular = new DayBox[KutuSayisi];

        private Button _btnGeri;
        private Button _btnIleri;
        private Button _btnBugun;
        private Button _btnYeni;
        private Button _btnArsiv;
        private Button _btnYenile;
        private SayacRozeti _arsivRozeti;

        private BildirimZili _zil;
        private BildirimPaneli _bildirimPaneli;
        private GrupBasligi _gecikmisBasligi;

        private ToolTip _ipucu;
        private ContextMenuStrip _kayitMenu;
        private System.Windows.Forms.Timer _gunDegisimZamanlayici;
        private System.Windows.Forms.Timer _ozetZamanlayici;

        // ---------------- Cizim yardimci alanlari ----------------
        private readonly Image _logo;
        private int _logoGenisligi;
        private int _solSinir = 300;
        private Rectangle _ayBaslikAlani = Rectangle.Empty;
        private Rectangle _pillAlani = Rectangle.Empty;
        private Rectangle _yedekAlani = Rectangle.Empty;

        private readonly Rectangle[] _ozetAlanlari = new Rectangle[3];
        private readonly float[] _ozetHover = new float[3];
        private int _ozetUzerinde = -1;

        // ---------------- Olay tutamaklari (Dispose'ta cozulur) ----------------
        private EventHandler<Bildirim> _yeniBildirimTutamak;
        private EventHandler _bildirimDegistiTutamak;
        private EventHandler<string> _yedekAlindiTutamak;
        private EventHandler<string> _yedekBasarisizTutamak;

        // ==================================================================
        // Kurulum
        // ==================================================================

        public MainForm()
        {
            _aktifAy = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            _logo = Varliklar.Logo;
            LogoOlculeriniHesapla();

            Text = "Acme Finans Takip";
            Icon = Varliklar.Ikon;
            BackColor = Tema.ArkaPlan;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1180, 720);
            WindowState = FormWindowState.Maximized;
            Font = Tema.FontGovde;
            KeyPreview = true;
            DoubleBuffered = true;

            SuspendLayout();

            _ipucu = new ToolTip
            {
                InitialDelay = 380,
                ReshowDelay = 120,
                AutoPopDelay = 12000,
                ShowAlways = true
            };

            _kayitMenu = new ContextMenuStrip { Font = Tema.FontGovde };

            TakvimiKur();     // Dock = Fill  -> once eklenir
            SagPaneliKur();   // Dock = Right
            AltSeridiKur();   // Dock = Bottom
            UstSeridiKur();   // Dock = Top   -> en son eklenir, tam genislik alir

            Controls.Add(_takvimKapsayici);
            Controls.Add(_sagPanel);
            Controls.Add(_altSerit);
            Controls.Add(_ustSerit);

            BildirimPaneliniKur();

            _gunDegisimZamanlayici = new System.Windows.Forms.Timer { Interval = 30000 };
            _gunDegisimZamanlayici.Tick += GunDegisimiKontrol;
            _gunDegisimZamanlayici.Start();

            _ozetZamanlayici = new System.Windows.Forms.Timer { Interval = 15 };
            _ozetZamanlayici.Tick += OzetHoverTick;

            OlaylaraBaglan();

            ResumeLayout(true);
        }

        private void LogoOlculeriniHesapla()
        {
            try
            {
                if (_logo != null && _logo.Height > 0)
                    _logoGenisligi = (int)Math.Round(_logo.Width * (40f / _logo.Height));
                else
                    _logoGenisligi = 118;
            }
            catch (Exception ex)
            {
                Veritabani.Hata("LogoOlculeriniHesapla", ex);
                _logoGenisligi = 118;
            }

            // Logo + ayrac + "FINANS TAKIP" yazisinin bittigi yer
            _solSinir = 24 + _logoGenisligi + 18 + 16 + 130 + 16;
        }

        /// <summary>Motor olaylarina tek noktadan abone olur.</summary>
        private void OlaylaraBaglan()
        {
            try
            {
                _yeniBildirimTutamak = Motor_YeniBildirim;
                _bildirimDegistiTutamak = Motor_Degisti;
                _yedekAlindiTutamak = Yedek_Alindi;
                _yedekBasarisizTutamak = Yedek_Basarisiz;

                BildirimMotoru.YeniBildirim += _yeniBildirimTutamak;
                BildirimMotoru.Degisti += _bildirimDegistiTutamak;
                Yedekleyici.YedekAlindi += _yedekAlindiTutamak;
                Yedekleyici.YedekBasarisiz += _yedekBasarisizTutamak;
            }
            catch (Exception ex) { Veritabani.Hata("OlaylaraBaglan", ex); }
        }

        // ------------------------------------------------------------------
        // 1) UST SERIT
        // ------------------------------------------------------------------
        private void UstSeridiKur()
        {
            _ustSerit = new CizimPaneli
            {
                Dock = DockStyle.Top,
                Height = UstSeritYuksekligi,
                BackColor = Tema.MarkaSiyah
            };
            _ustSerit.Paint += UstSeritCiz;
            _ustSerit.Resize += (g, e) => UstSeridiKonumlandir();

            _btnGeri = SeffafDugmeYap("‹", 36);
            _btnGeri.Font = Tema.FontDev;
            _btnGeri.Click += (g, e) => AyaGit(_aktifAy.AddMonths(-1));

            _btnIleri = SeffafDugmeYap("›", 36);
            _btnIleri.Font = Tema.FontDev;
            _btnIleri.Click += (g, e) => AyaGit(_aktifAy.AddMonths(1));

            _btnBugun = SeffafDugmeYap("Bugün", 76);
            _btnBugun.Click += (g, e) => BugunuGoster();

            _btnArsiv = SeffafDugmeYap("Arşiv", 104);
            _btnArsiv.Click += (g, e) => ArsiviAc();

            // Arsiv sayaci: dugmenin sag ust kosesine binen ayri bir kontrol.
            // Dugme gercek bir Button oldugu icin uzerine Paint ile cizilemez.
            _arsivRozeti = new SayacRozeti { Visible = false };
            _arsivRozeti.Click += (g, e) => ArsiviAc();

            _zil = new BildirimZili
            {
                Size = new Size(44, DugmeYuksekligi),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            try { _zil.BackColor = Color.Transparent; }
            catch { _zil.BackColor = Tema.MarkaSiyah2; }
            _zil.Tiklandi += (g, e) => BildirimPaneliniDegistir();

            _btnYeni = new Button
            {
                Text = "Yeni Kayıt",
                FlatStyle = FlatStyle.Flat,
                Font = Tema.FontGovdeKalin,
                Size = new Size(128, DugmeYuksekligi),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                TabStop = false
            };
            _btnYeni.BackColor = Tema.MarkaTuruncu;
            _btnYeni.ForeColor = Tema.MarkaSiyah;
            _btnYeni.FlatAppearance.BorderSize = 0;
            _btnYeni.FlatAppearance.MouseOverBackColor = Tema.MarkaSari;
            _btnYeni.FlatAppearance.MouseDownBackColor = Tema.Koyulastir(Tema.MarkaTuruncu, 0.15f);
            _btnYeni.Click += (g, e) => YeniKayit(SeciliVeyaBugun());

            _ustSerit.Controls.Add(_btnGeri);
            _ustSerit.Controls.Add(_btnIleri);
            _ustSerit.Controls.Add(_btnBugun);
            _ustSerit.Controls.Add(_btnArsiv);
            _ustSerit.Controls.Add(_arsivRozeti);
            _ustSerit.Controls.Add(_zil);
            _ustSerit.Controls.Add(_btnYeni);

            _ipucu.SetToolTip(_btnGeri, "Önceki ay");
            _ipucu.SetToolTip(_btnIleri, "Sonraki ay");
            _ipucu.SetToolTip(_btnBugun, "Bugüne dön (Ctrl+T)");
            _ipucu.SetToolTip(_btnArsiv, "Arşiv (Ctrl+A)");
            _ipucu.SetToolTip(_arsivRozeti, "Arşiv (Ctrl+A)");
            _ipucu.SetToolTip(_zil, "Bildirimler (Ctrl+J)");
            _ipucu.SetToolTip(_btnYeni, "Yeni kayıt ekle (Ctrl+N)");
        }

        /// <summary>Ust seritteki seffaf zeminli beyaz yazili duz dugme.</summary>
        private Button SeffafDugmeYap(string metin, int genislik)
        {
            var d = new Button
            {
                Text = metin,
                FlatStyle = FlatStyle.Flat,
                Font = Tema.FontGovdeKalin,
                Size = new Size(genislik, DugmeYuksekligi),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                TabStop = false
            };
            d.ForeColor = Tema.MetinTers;
            d.BackColor = Tema.Saydam(Tema.MetinTers, 20);
            d.FlatAppearance.BorderSize = 0;
            d.FlatAppearance.MouseOverBackColor = Tema.Saydam(Tema.MetinTers, 38);
            d.FlatAppearance.MouseDownBackColor = Tema.Saydam(Tema.MetinTers, 54);
            return d;
        }

        private void UstSeridiKonumlandir()
        {
            if (_ustSerit == null || _btnYeni == null || _btnArsiv == null || _zil == null) return;

            try
            {
                int genislik = _ustSerit.ClientSize.Width;
                int yukseklik = _ustSerit.ClientSize.Height;
                int y = Math.Max(0, (yukseklik - DugmeYuksekligi - 2) / 2);

                // --- Sag taraf: [Arsiv] [Zil] [Yeni Kayit] ---
                int sag = genislik - 24;
                _btnYeni.SetBounds(sag - _btnYeni.Width, y, _btnYeni.Width, DugmeYuksekligi);
                sag -= _btnYeni.Width + 8;

                _zil.SetBounds(sag - _zil.Width, y, _zil.Width, DugmeYuksekligi);
                sag -= _zil.Width + 8;

                _btnArsiv.SetBounds(sag - _btnArsiv.Width, y, _btnArsiv.Width, DugmeYuksekligi);

                // Rozet artik dugmenin sag ust kosesine biner; solunda yer ayirmaya gerek yok.
                ArsivRozetiniKonumlandir();
                int sagSinir = _btnArsiv.Left - 16;

                // --- Orta: ay gezinme "pill" grubu ---
                int icGenislik = 36 + 4 + AyBaslikGenisligi + 4 + 36 + 8 + _btnBugun.Width;
                int pillGenisligi = icGenislik + PillIcBosluk * 2;

                int x = (genislik - pillGenisligi) / 2;
                if (x < _solSinir) x = _solSinir;
                if (x + pillGenisligi > sagSinir) x = Math.Max(_solSinir, sagSinir - pillGenisligi);

                int pillYuksekligi = DugmeYuksekligi + 8;
                _pillAlani = new Rectangle(x, y - 4, pillGenisligi, pillYuksekligi);

                int ix = x + PillIcBosluk;
                _btnGeri.SetBounds(ix, y, 36, DugmeYuksekligi);
                ix += 36 + 4;
                _ayBaslikAlani = new Rectangle(ix, y, AyBaslikGenisligi, DugmeYuksekligi);
                ix += AyBaslikGenisligi + 4;
                _btnIleri.SetBounds(ix, y, 36, DugmeYuksekligi);
                ix += 36 + 8;
                _btnBugun.SetBounds(ix, y, _btnBugun.Width, DugmeYuksekligi);

                _ustSerit.Invalidate();
            }
            catch (Exception ex) { Veritabani.Hata("UstSeridiKonumlandir", ex); }
        }

        /// <summary>
        /// Arsiv sayaci rozetini "Arsiv" dugmesinin sag ust kosesine bindirir.
        /// Merkez, dugmenin sag kenarindan 6 px sola, ust kenarindan 4 px asagi kayar.
        /// Sayi 0 ise rozet gizlenir.
        /// </summary>
        private void ArsivRozetiniKonumlandir()
        {
            if (_arsivRozeti == null || _btnArsiv == null) return;

            try
            {
                if (_arsivAdedi <= 0)
                {
                    if (_arsivRozeti.Visible) _arsivRozeti.Visible = false;
                    return;
                }

                // Sayi once atanir: rozet genisligini metne gore kendisi hesaplar.
                _arsivRozeti.Sayi = _arsivAdedi;

                int genislik = _arsivRozeti.Width;
                int cap = SayacRozeti.Cap;
                int merkezX = _btnArsiv.Right - 6;
                int merkezY = _btnArsiv.Top + 4;
                _arsivRozeti.SetBounds(merkezX - genislik / 2, merkezY - cap / 2, genislik, cap);

                if (!_arsivRozeti.Visible) _arsivRozeti.Visible = true;
                _arsivRozeti.BringToFront();
            }
            catch (Exception ex) { Veritabani.Hata("ArsivRozetiniKonumlandir", ex); }
        }

        private void UstSeritCiz(object gonderen, PaintEventArgs e)
        {
            try
            {
                var g = e.Graphics;
                Tema.CizimKalitesi(g);

                int w = _ustSerit.ClientSize.Width;
                int h = _ustSerit.ClientSize.Height;
                if (w <= 0 || h <= 0) return;

                // Zemin: dikey gecis
                using (var firca = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                                                           Tema.MarkaSiyah, Tema.MarkaSiyah2, 90f))
                    g.FillRectangle(firca, 0, 0, w, h);

                // Alt turuncu vurgu
                using (var vurgu = new SolidBrush(Tema.MarkaTuruncu))
                    g.FillRectangle(vurgu, 0, h - 2, w, 2);

                // Logo
                int logoSonX;
                if (_logo != null)
                {
                    var hedef = new Rectangle(24, (h - 40) / 2, Math.Max(1, _logoGenisligi), 40);
                    g.DrawImage(_logo, hedef);
                    logoSonX = hedef.Right;
                }
                else
                {
                    var alan = new RectangleF(24, 0, 160, h);
                    using (var f = new SolidBrush(Tema.MetinTers))
                        g.DrawString("ACME", Tema.FontBaslik, f, alan, Tema.SolOrta);
                    SizeF olcu = g.MeasureString("ACME", Tema.FontBaslik);
                    logoSonX = 24 + (int)Math.Ceiling(olcu.Width);
                }

                // Ince dikey ayrac
                int ayracX = logoSonX + 18;
                int ayracY = (h - 34) / 2;
                using (var kalem = new Pen(Tema.Saydam(Tema.MetinTers, 46), 1f))
                    g.DrawLine(kalem, ayracX, ayracY, ayracX, ayracY + 34);

                // Alt marka yazisi
                using (var f = new SolidBrush(Tema.Saydam(Tema.MetinTers, 210)))
                    g.DrawString("FİNANS TAKİP", Tema.FontAltBaslik, f,
                                 new RectangleF(ayracX + 16, 0, 190, h - 2), Tema.SolOrta);

                // Ay gezinme grubunun zemini
                if (_pillAlani.Width > 0)
                    Tema.YuvarlatilmisDoldur(g, _pillAlani, 10f, Tema.Saydam(Tema.MetinTers, 16));

                // Ay basligi
                if (_ayBaslikAlani.Width > 0)
                {
                    using (var f = new SolidBrush(Tema.MetinTers))
                        g.DrawString(AyBasligi(), Tema.FontBaslik, f, (RectangleF)_ayBaslikAlani, Tema.OrtaOrta);
                }

                // Arsiv sayaci rozeti artik ayri bir kontrol (SayacRozeti) olarak
                // dugmenin uzerine bindirildigi icin burada cizilmez.
            }
            catch { /* cizim hatasi kullaniciyi rahatsiz etmemeli */ }
        }

        /// <summary>"Ağustos 2026" - ilk harf buyuk.</summary>
        private string AyBasligi()
        {
            string s = _aktifAy.ToString("MMMM yyyy", Tema.Tr);
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return Tema.Tr.TextInfo.ToUpper(s.Substring(0, 1)) + s.Substring(1);
        }

        // ------------------------------------------------------------------
        // 2) SAG PANEL
        // ------------------------------------------------------------------
        private void SagPaneliKur()
        {
            _sagPanel = new Panel
            {
                Dock = DockStyle.Right,
                Width = SagPanelGenisligi,
                BackColor = Tema.PanelZemin
            };
            Tema.CiftArabellek(_sagPanel);

            _akis = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(14, 10, 10, 14),
                BackColor = Tema.PanelZemin
            };
            Tema.CiftArabellek(_akis);
            // Dikey kaydirma cubugu belirdiginde kontrolun Size'i degismez, yalnizca ClientSize kucululur.
            // BildirimPaneli ve GunDetayFormu da ayni olayi dinler.
            _akis.ClientSizeChanged += AkisYenidenBoyutlandi;

            _ozetKartlari = new CizimPaneli
            {
                Dock = DockStyle.Top,
                Height = OzetKartlariYuksekligi,
                BackColor = Tema.PanelZemin,
                Cursor = Cursors.Hand
            };
            _ozetKartlari.Paint += OzetKartlariCiz;
            _ozetKartlari.MouseMove += OzetKartlari_MouseMove;
            _ozetKartlari.MouseLeave += OzetKartlari_MouseLeave;
            _ozetKartlari.MouseClick += OzetKartlari_MouseClick;

            _sagBaslik = new CizimPaneli
            {
                Dock = DockStyle.Top,
                Height = SagBaslikYuksekligi,
                BackColor = Tema.PanelZemin
            };
            _sagBaslik.Paint += SagBaslikCiz;

            _btnYenile = new Button
            {
                Text = "⟳",
                FlatStyle = FlatStyle.Flat,
                Font = Tema.FontGovdeKalin,
                Size = new Size(28, 28),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                TabStop = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnYenile.BackColor = Tema.Kutu;
            _btnYenile.ForeColor = Tema.MetinSoluk;
            _btnYenile.FlatAppearance.BorderSize = 0;
            _btnYenile.FlatAppearance.MouseOverBackColor = Tema.KutuHover;
            _btnYenile.Location = new Point(SagPanelGenisligi - 28 - 14, 12);
            _btnYenile.Click += (g, e) => TumunuTazele();
            _sagBaslik.Controls.Add(_btnYenile);
            _ipucu.SetToolTip(_btnYenile, "Yenile (F5)");

            // Dock sirasi: en son eklenen ust kenara yaslanir.
            _sagPanel.Controls.Add(_akis);
            _sagPanel.Controls.Add(_ozetKartlari);
            _sagPanel.Controls.Add(_sagBaslik);
        }

        private void SagBaslikCiz(object gonderen, PaintEventArgs e)
        {
            try
            {
                var g = e.Graphics;
                Tema.CizimKalitesi(g);

                int w = _sagBaslik.ClientSize.Width;
                int h = _sagBaslik.ClientSize.Height;

                using (var f = new SolidBrush(Tema.Metin))
                    g.DrawString("Yakın Zamandakiler", Tema.FontBaslik, f,
                                 new RectangleF(14, 0, w - 60, h - 1), Tema.SolOrta);

                using (var kalem = new Pen(Tema.Cizgi, 1f))
                    g.DrawLine(kalem, 14, h - 1, w - 14, h - 1);
            }
            catch { /* sessiz */ }
        }

        // ------------------------------------------------------------------
        // 2b) OZET KARTLARI
        // ------------------------------------------------------------------
        private void OzetKartlariCiz(object gonderen, PaintEventArgs e)
        {
            try
            {
                var g = e.Graphics;
                Tema.CizimKalitesi(g);

                int w = _ozetKartlari.ClientSize.Width;
                int h = _ozetKartlari.ClientSize.Height;
                if (w <= 0 || h <= 0) return;

                const int kenar = 14;
                const int aralik = 8;
                int kullanilabilir = w - kenar * 2 - aralik * 2;
                if (kullanilabilir < 60) return;

                int kartGenisligi = kullanilabilir / 3;
                int kartYuksekligi = h - 16;

                // Ucuncu kartin etiketi kisa tutulur ("BU AY"); anlami ikinci satirdaki
                // "ödenen" alt yazisi tasir. Boylece dar kartta etiket kirpilmaz.
                string[] etiketler = { "GECİKMİŞ", "BU HAFTA", "BU AY" };
                string[] altYazilar = { null, null, "ödenen" };
                string[] degerler =
                {
                    _gecikmisAdet.ToString(Tema.Tr),
                    _buHaftaAdet.ToString(Tema.Tr),
                    Tema.ParaKisa(_buAyOdenen)
                };
                Color[] renkler = { Tema.KritikKoyu, Tema.Uyari, Tema.Tamam };

                for (int i = 0; i < 3; i++)
                {
                    int x = kenar + i * (kartGenisligi + aralik);
                    var alan = new Rectangle(x, 8, kartGenisligi, kartYuksekligi);
                    _ozetAlanlari[i] = alan;

                    Color zemin = Tema.Karistir(Tema.Kutu, Tema.KutuHover, Tema.Yumusat(_ozetHover[i]));
                    Tema.GolgeCiz(g, alan, 10f, 3, 20);
                    Tema.YuvarlatilmisDoldur(g, alan, 10f, zemin);

                    var etiketAlani = new RectangleF(alan.X + 6, alan.Y + 7, alan.Width - 12, 14);
                    using (var f = new SolidBrush(Tema.MetinSoluk))
                        g.DrawString(etiketler[i], Tema.FontMini, f, etiketAlani, Tema.OrtaOrta);

                    string altYazi = altYazilar[i];
                    bool altVar = !string.IsNullOrEmpty(altYazi);

                    float degerYuksekligi = alan.Height - 22 - (altVar ? 16 : 6);
                    if (degerYuksekligi < 12f) degerYuksekligi = 12f;
                    var degerAlani = new RectangleF(alan.X + 6, alan.Y + 21, alan.Width - 12, degerYuksekligi);

                    // Once olc: kart genisligine sigan ilk fontu sec, ancak o zaman kis.
                    Font degerFontu = SigacakFont(g, degerler[i], degerAlani.Width,
                                                  Tema.FontBaslik, Tema.FontTutar,
                                                  Tema.FontGovdeKalin, Tema.FontKucukKalin);
                    string deger = Tema.Kisalt(g, degerler[i], degerFontu, degerAlani.Width);
                    using (var f = new SolidBrush(renkler[i]))
                        g.DrawString(deger, degerFontu, f, degerAlani, Tema.OrtaOrta);

                    if (altVar)
                    {
                        var altAlani = new RectangleF(alan.X + 6, alan.Bottom - 17, alan.Width - 12, 14);
                        using (var f = new SolidBrush(Tema.MetinCokSoluk))
                            g.DrawString(altYazi, Tema.FontMini, f, altAlani, Tema.OrtaOrta);
                    }
                }
            }
            catch { /* sessiz */ }
        }

        /// <summary>
        /// Verilen metni istenen genislige sigdiran ILK adayi dondurur.
        /// Hicbiri sigmazsa en kucuk aday (son eleman) dondurulur; cagiran
        /// gerekirse Tema.Kisalt ile metni kirpar.
        /// Adaylar Tema'dan gelen paylasilan fontlardir; ASLA dispose edilmez.
        /// </summary>
        private static Font SigacakFont(Graphics g, string metin, float genislik, params Font[] adaylar)
        {
            if (adaylar == null || adaylar.Length == 0) return Tema.FontGovdeKalin;

            Font sonAday = null;
            for (int i = 0; i < adaylar.Length; i++)
            {
                if (adaylar[i] == null) continue;
                sonAday = adaylar[i];
                if (string.IsNullOrEmpty(metin) || genislik <= 0f) return sonAday;
                if (g.MeasureString(metin, adaylar[i]).Width <= genislik) return adaylar[i];
            }

            return sonAday ?? Tema.FontGovdeKalin;
        }

        private void OzetKartlari_MouseMove(object gonderen, MouseEventArgs e)
        {
            try
            {
                int yeni = -1;
                for (int i = 0; i < 3; i++)
                    if (_ozetAlanlari[i].Contains(e.Location)) { yeni = i; break; }

                if (yeni == _ozetUzerinde) return;
                _ozetUzerinde = yeni;
                if (_ozetZamanlayici != null && !_ozetZamanlayici.Enabled) _ozetZamanlayici.Start();
            }
            catch (Exception ex) { Veritabani.Hata("OzetKartlari_MouseMove", ex); }
        }

        private void OzetKartlari_MouseLeave(object gonderen, EventArgs e)
        {
            if (_ozetUzerinde == -1) return;
            _ozetUzerinde = -1;
            if (_ozetZamanlayici != null && !_ozetZamanlayici.Enabled) _ozetZamanlayici.Start();
        }

        /// <summary>Yumusak hover gecisi; hedefe varinca zamanlayici DURDURULUR.</summary>
        private void OzetHoverTick(object gonderen, EventArgs e)
        {
            try
            {
                bool devam = false;
                for (int i = 0; i < 3; i++)
                {
                    float hedef = i == _ozetUzerinde ? 1f : 0f;
                    float fark = hedef - _ozetHover[i];
                    if (Math.Abs(fark) < 0.02f) { _ozetHover[i] = hedef; continue; }
                    _ozetHover[i] += Math.Sign(fark) * 0.18f;
                    if (_ozetHover[i] < 0f) _ozetHover[i] = 0f;
                    if (_ozetHover[i] > 1f) _ozetHover[i] = 1f;
                    devam = true;
                }

                if (_ozetKartlari != null) _ozetKartlari.Invalidate();
                if (!devam && _ozetZamanlayici != null) _ozetZamanlayici.Stop();
            }
            catch (Exception ex) { Veritabani.Hata("OzetHoverTick", ex); }
        }

        private void OzetKartlari_MouseClick(object gonderen, MouseEventArgs e)
        {
            try
            {
                if (e.Button != MouseButtons.Left) return;

                if (_ozetAlanlari[0].Contains(e.Location))
                {
                    GecikmislereKaydir();
                    return;
                }
                if (_ozetAlanlari[2].Contains(e.Location))
                {
                    ArsiviAc();
                }
            }
            catch (Exception ex) { Veritabani.Hata("OzetKartlari_MouseClick", ex); }
        }

        private void GecikmislereKaydir()
        {
            try
            {
                if (_akis == null) return;
                if (_gecikmisBasligi == null || _gecikmisBasligi.IsDisposed) return;
                _akis.ScrollControlIntoView(_gecikmisBasligi);
            }
            catch (Exception ex) { Veritabani.Hata("GecikmislereKaydir", ex); }
        }

        private int KartGenisligi()
        {
            int g = _akis.ClientSize.Width - _akis.Padding.Horizontal;
            if (g < 150) g = 150;
            return g;
        }

        private void AkisYenidenBoyutlandi(object gonderen, EventArgs e)
        {
            if (_akisOlcekleniyor) return;      // ResumeLayout yeniden ClientSizeChanged tetikleyebilir
            _akisOlcekleniyor = true;
            try
            {
                if (_akis == null || _akis.IsDisposed) return;

                int genislik = KartGenisligi();
                _akis.SuspendLayout();
                foreach (Control c in _akis.Controls)
                    if (c.Width != genislik) c.Width = genislik;
                _akis.ResumeLayout(true);
            }
            catch (Exception ex) { Veritabani.Hata("AkisYenidenBoyutlandi", ex); }
            finally { _akisOlcekleniyor = false; }
        }

        // ------------------------------------------------------------------
        // 3) ALT DURUM SERIDI
        // ------------------------------------------------------------------
        private void AltSeridiKur()
        {
            _altSerit = new CizimPaneli
            {
                Dock = DockStyle.Bottom,
                Height = AltSeritYuksekligi,
                BackColor = Tema.Kutu
            };
            _altSerit.Paint += AltSeritCiz;
            _altSerit.MouseClick += AltSerit_MouseClick;
            _altSerit.MouseMove += AltSerit_MouseMove;
        }

        private void AltSeritCiz(object gonderen, PaintEventArgs e)
        {
            try
            {
                var g = e.Graphics;
                Tema.CizimKalitesi(g);

                int w = _altSerit.ClientSize.Width;
                int h = _altSerit.ClientSize.Height;
                if (w <= 0 || h <= 0) return;

                using (var kalem = new Pen(Tema.Cizgi, 1f))
                    g.DrawLine(kalem, 0, 0, w, 0);

                float x = 16f;
                x = CipCiz(g, x, h, Tema.Kritik, "Bekleyen",
                           _ozet.BekleyenAdet + " · " + Tema.ParaBicimle(_ozet.BekleyenTutar),
                           Tema.PanelZemin);

                x = CipCiz(g, x, h, Tema.Tamam, "Ödenen",
                           _ozet.OdenenAdet + " · " + Tema.ParaBicimle(_ozet.OdenenTutar),
                           Tema.PanelZemin);

                if (_ozet.GecikmisAdet > 0)
                {
                    x = CipCiz(g, x, h, Tema.KritikKoyu, "Gecikmiş",
                               _ozet.GecikmisAdet.ToString(Tema.Tr),
                               Tema.Saydam(Tema.KritikKoyu, 22));
                }

                // Sagda otomatik yedek gostergesi (tiklanabilir alan)
                float metinGenisligi = g.MeasureString(_yedekMetni, Tema.FontMini).Width + 8f;
                if (metinGenisligi > 300f) metinGenisligi = 300f;
                float sol = w - 16f - metinGenisligi;
                if (sol > x + 12f)
                {
                    var alan = new RectangleF(sol, 1, metinGenisligi, h - 2);
                    _yedekAlani = Rectangle.Round(alan);
                    using (var f = new SolidBrush(_yedekHatasi ? Tema.Kritik : Tema.MetinCokSoluk))
                        g.DrawString(_yedekMetni, Tema.FontMini, f, alan, Tema.SagOrta);
                }
                else
                {
                    _yedekAlani = Rectangle.Empty;
                }
            }
            catch { /* sessiz */ }
        }

        /// <summary>Alt seritteki "cip": renkli nokta + etiket + deger. Yeni x konumunu dondurur.</summary>
        private float CipCiz(Graphics g, float x, int yukseklik, Color nokta,
                             string etiket, string deger, Color zemin)
        {
            SizeF eOlcu = g.MeasureString(etiket, Tema.FontKucuk);
            SizeF dOlcu = g.MeasureString(deger, Tema.FontKucukKalin);

            const float cipYuksekligi = 26f;
            float genislik = 12f + 8f + 8f + eOlcu.Width + 4f + dOlcu.Width + 12f;
            var r = new RectangleF(x, (yukseklik - cipYuksekligi) / 2f + 1f, genislik, cipYuksekligi);

            Tema.YuvarlatilmisDoldur(g, r, 10f, zemin);

            using (var f = new SolidBrush(nokta))
                g.FillEllipse(f, r.X + 12f, r.Y + (cipYuksekligi - 8f) / 2f, 8f, 8f);

            float tx = r.X + 28f;
            using (var f = new SolidBrush(Tema.MetinSoluk))
                g.DrawString(etiket, Tema.FontKucuk, f,
                             new RectangleF(tx, r.Y, eOlcu.Width + 4f, cipYuksekligi), Tema.SolOrta);

            tx += eOlcu.Width + 4f;
            using (var f = new SolidBrush(Tema.Metin))
                g.DrawString(deger, Tema.FontKucukKalin, f,
                             new RectangleF(tx, r.Y, dOlcu.Width + 4f, cipYuksekligi), Tema.SolOrta);

            return r.Right + 8f;
        }

        private void AltSerit_MouseMove(object gonderen, MouseEventArgs e)
        {
            try
            {
                bool uzerinde = _yedekAlani.Width > 0 && _yedekAlani.Contains(e.Location);
                var hedef = uzerinde ? Cursors.Hand : Cursors.Default;
                if (_altSerit.Cursor != hedef) _altSerit.Cursor = hedef;
            }
            catch { /* sessiz */ }
        }

        private void AltSerit_MouseClick(object gonderen, MouseEventArgs e)
        {
            try
            {
                if (e.Button != MouseButtons.Left) return;
                if (_yedekAlani.Width <= 0 || !_yedekAlani.Contains(e.Location)) return;

                string klasor = Yedekleyici.Klasor;
                if (string.IsNullOrEmpty(klasor) || !Directory.Exists(klasor))
                {
                    MessageBox.Show(this, "Yedek klasörü henüz oluşturulmadı.",
                                    "Acme Finans Takip", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Process.Start(new ProcessStartInfo { FileName = klasor, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                HataGoster("AltSerit_MouseClick", ex, "Yedek klasörü açılamadı.");
            }
        }

        // ------------------------------------------------------------------
        // 4) TAKVIM IZGARASI
        // ------------------------------------------------------------------
        private void TakvimiKur()
        {
            _takvimKapsayici = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 12, 8, 12),
                BackColor = Tema.ArkaPlan
            };
            Tema.CiftArabellek(_takvimKapsayici);
            _takvimKapsayici.MouseDown += (g, e) => BildirimPaneliniKapat();

            _izgara = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 7,
                RowCount = 6,
                CellBorderStyle = TableLayoutPanelCellBorderStyle.None,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = Tema.ArkaPlan,
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize
            };
            Tema.CiftArabellek(_izgara);

            _izgara.ColumnStyles.Clear();
            for (int i = 0; i < 7; i++)
                _izgara.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 7f));
            _izgara.RowStyles.Clear();
            for (int i = 0; i < 6; i++)
                _izgara.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6f));

            // 42 kutu bir kez olusturulur, ay degisiminde sadece Ayarla cagrilir.
            for (int i = 0; i < KutuSayisi; i++)
            {
                var kutu = new DayBox
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(3)
                };
                kutu.GunTiklandi += Kutu_GunTiklandi;
                kutu.GunCiftTiklandi += Kutu_GunCiftTiklandi;
                kutu.KayitCiftTiklandi += Kayit_CiftTiklandi;
                kutu.KayitSagTiklandi += Kayit_SagTiklandi;

                _kutular[i] = kutu;
                _izgara.Controls.Add(kutu, i % 7, i / 7);
            }

            _gunAdlari = new CizimPaneli
            {
                Dock = DockStyle.Top,
                Height = GunAdlariYuksekligi,
                BackColor = Tema.ArkaPlan
            };
            _gunAdlari.Paint += GunAdlariCiz;

            _takvimKapsayici.Controls.Add(_izgara);
            _takvimKapsayici.Controls.Add(_gunAdlari);
        }

        private static readonly string[] GunKisaltmalari = { "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz" };

        private void GunAdlariCiz(object gonderen, PaintEventArgs e)
        {
            try
            {
                var g = e.Graphics;
                Tema.CizimKalitesi(g);

                int w = _gunAdlari.ClientSize.Width;
                int h = _gunAdlari.ClientSize.Height;
                if (w <= 0 || h <= 0) return;

                // Gun adlari bandi
                var bant = new RectangleF(3f, 1f, Math.Max(0, w - 6f), Math.Max(0, h - 4f));
                Tema.YuvarlatilmisDoldur(g, bant, 8f, Tema.PanelZemin);

                float sutun = w / 7f;
                for (int i = 0; i < 7; i++)
                {
                    Color renk = i >= 5 ? Tema.MetinCokSoluk : Tema.MetinSoluk;
                    var alan = new RectangleF(i * sutun + 3f, bant.Y, sutun - 6f, bant.Height);
                    using (var f = new SolidBrush(renk))
                        g.DrawString(GunKisaltmalari[i], Tema.FontHaftaBasligi, f, alan, Tema.OrtaOrta);
                }
            }
            catch { /* sessiz */ }
        }

        // ------------------------------------------------------------------
        // 5) BILDIRIM MERKEZI
        // ------------------------------------------------------------------
        private void BildirimPaneliniKur()
        {
            try
            {
                _bildirimPaneli = new BildirimPaneli { Visible = false };
                if (_bildirimPaneli.Width <= 0) _bildirimPaneli.Width = 360;
                _bildirimPaneli.BildirimTiklandi += Panel_BildirimTiklandi;
                _bildirimPaneli.KapatIstendi += (g, e) => BildirimPaneliniKapat();

                Controls.Add(_bildirimPaneli);
                _bildirimPaneli.BringToFront();
                BildirimPaneliniKonumlandir();
            }
            catch (Exception ex) { Veritabani.Hata("BildirimPaneliniKur", ex); }
        }

        private void BildirimPaneliniKonumlandir()
        {
            try
            {
                if (_bildirimPaneli == null) return;

                int genislik = _bildirimPaneli.Width > 0 ? _bildirimPaneli.Width : 360;
                int yukseklik = ClientSize.Height - UstSeritYuksekligi - AltSeritYuksekligi;
                if (yukseklik < 120) yukseklik = 120;

                _bildirimPaneli.SetBounds(Math.Max(0, ClientSize.Width - genislik),
                                          UstSeritYuksekligi, genislik, yukseklik);
            }
            catch (Exception ex) { Veritabani.Hata("BildirimPaneliniKonumlandir", ex); }
        }

        private void BildirimPaneliniDegistir()
        {
            try
            {
                if (_bildirimPaneli == null) return;
                BildirimPaneliniKonumlandir();
                _bildirimPaneli.BringToFront();
                _bildirimPaneli.Degistir();
                ZiliTazele();
            }
            catch (Exception ex) { Veritabani.Hata("BildirimPaneliniDegistir", ex); }
        }

        private void BildirimPaneliniKapat()
        {
            try
            {
                if (_bildirimPaneli == null || !_bildirimPaneli.Acik) return;
                _bildirimPaneli.Kapat();
                ZiliTazele();
            }
            catch (Exception ex) { Veritabani.Hata("BildirimPaneliniKapat", ex); }
        }

        private void Panel_BildirimTiklandi(object gonderen, Bildirim bildirim)
        {
            try
            {
                BildirimPaneliniKapat();
                if (bildirim == null || bildirim.KayitId <= 0) return;

                var kayit = Veritabani.Getir(bildirim.KayitId);
                if (kayit == null) return;

                _seciliGun = kayit.Tarih.Date;
                var hedefAy = new DateTime(kayit.Tarih.Year, kayit.Tarih.Month, 1);
                if (hedefAy != _aktifAy)
                {
                    _aktifAy = hedefAy;
                    IzgarayiTazele();
                    DurumSeridiniTazele();
                }
                else
                {
                    SecimiUygula();
                }

                GunDetayiniAc(kayit.Tarih);
            }
            catch (Exception ex)
            {
                HataGoster("Panel_BildirimTiklandi", ex, "Bildirime ait kayıt açılamadı.");
            }
        }

        private void Motor_YeniBildirim(object gonderen, Bildirim bildirim)
        {
            try
            {
                if (IsDisposed || Disposing || bildirim == null) return;

                if (bildirim.Onem >= BildirimOnemi.Uyari)
                {
                    AkanBildirim.Goster(bildirim);
                    if (_zil != null) _zil.Sarsil();
                }

                ZiliTazele();
            }
            catch (Exception ex) { Veritabani.Hata("Motor_YeniBildirim", ex); }
        }

        private void Motor_Degisti(object gonderen, EventArgs e)
        {
            try
            {
                if (IsDisposed || Disposing) return;
                // Panel BildirimMotoru.Degisti olayina kendisi abone; buradan tekrar tazelenmez.
                ZiliTazele();
            }
            catch (Exception ex) { Veritabani.Hata("Motor_Degisti", ex); }
        }

        private void ZiliTazele()
        {
            try
            {
                if (_zil == null) return;
                _zil.OkunmamisSayisi = BildirimMotoru.OkunmamisSayisi();
            }
            catch (Exception ex) { Veritabani.Hata("ZiliTazele", ex); }
        }

        // ------------------------------------------------------------------
        // 6) OTOMATIK YEDEK GOSTERGESI
        // ------------------------------------------------------------------
        private void Yedek_Alindi(object gonderen, string yol)
        {
            try
            {
                if (IsDisposed || Disposing) return;

                _yedekHatasi = false;
                YedekMetniniTazele();
                if (_altSerit != null) _altSerit.Invalidate();

                // Gunde tek bildirim: her yedekte uretmek gurultu yapar.
                if (_sonYedekBildirimGunu.Date != DateTime.Today)
                {
                    _sonYedekBildirimGunu = DateTime.Today;
                    string ad = string.Empty;
                    try { if (!string.IsNullOrEmpty(yol)) ad = Path.GetFileName(yol); }
                    catch { ad = string.Empty; }

                    BildirimMotoru.Olay("Yedek alındı", ad, BildirimOnemi.Bilgi, 0, BildirimTuru.Yedek);
                }
            }
            catch (Exception ex) { Veritabani.Hata("Yedek_Alindi", ex); }
        }

        private void Yedek_Basarisiz(object gonderen, string mesaj)
        {
            try
            {
                if (IsDisposed || Disposing) return;

                _yedekHatasi = true;
                _yedekMetni = "Yedek alınamadı";
                if (_altSerit != null) _altSerit.Invalidate();

                BildirimMotoru.Olay("Yedek alınamadı",
                                    string.IsNullOrWhiteSpace(mesaj)
                                        ? "Yedek klasörüne yazılamıyor."
                                        : mesaj,
                                    BildirimOnemi.Uyari, 0, BildirimTuru.Yedek);
            }
            catch (Exception ex) { Veritabani.Hata("Yedek_Basarisiz", ex); }
        }

        private void YedekMetniniTazele()
        {
            try
            {
                int adet = Yedekleyici.YedekSayisi();
                if (Yedekleyici.SonYedekZamani == DateTime.MinValue)
                {
                    _yedekMetni = adet > 0
                        ? "Otomatik yedek: " + adet + " yedek"
                        : "Otomatik yedek: hazır";
                    return;
                }

                _yedekMetni = "Otomatik yedek: " +
                              Yedekleyici.SonYedekZamani.ToString("HH:mm", Tema.Tr) +
                              " · " + adet + " yedek";
            }
            catch (Exception ex)
            {
                Veritabani.Hata("YedekMetniniTazele", ex);
                _yedekMetni = "Otomatik yedek";
            }
        }

        // ==================================================================
        // TAZELEME
        // ==================================================================

        private void TumunuTazele()
        {
            IzgarayiTazele();
            SagPaneliTazele();
            DurumSeridiniTazele();
            SayaclariTazele();
            YeniDugmesiniTazele();
            ZiliTazele();
        }

        private void IzgarayiTazele()
        {
            try
            {
                DateTime ilkGun = new DateTime(_aktifAy.Year, _aktifAy.Month, 1);
                int ofset = ((int)ilkGun.DayOfWeek + 6) % 7;
                DateTime baslangic = ilkGun.AddDays(-ofset);
                _izgaraBaslangici = baslangic;

                // Tek sorgu -> gunlere dagitim (N+1 yok).
                // AraligiGetir arsivdeki (odenmis) kayitlari getirmez; ek filtre gerekmez.
                var harita = new Dictionary<DateTime, List<Kayit>>();
                foreach (var k in Veritabani.AraligiGetir(baslangic, baslangic.AddDays(KutuSayisi - 1)))
                {
                    DateTime anahtar = k.Tarih.Date;
                    List<Kayit> liste;
                    if (!harita.TryGetValue(anahtar, out liste))
                    {
                        liste = new List<Kayit>();
                        harita[anahtar] = liste;
                    }
                    liste.Add(k);
                }

                _izgara.SuspendLayout();
                try
                {
                    for (int i = 0; i < KutuSayisi; i++)
                    {
                        DateTime gun = baslangic.AddDays(i).Date;
                        List<Kayit> liste;
                        if (!harita.TryGetValue(gun, out liste)) liste = new List<Kayit>();

                        var kutu = _kutular[i];
                        kutu.Ayarla(gun, gun.Month != _aktifAy.Month || gun.Year != _aktifAy.Year, liste);
                        kutu.Secili = _seciliGun != DateTime.MinValue && _seciliGun.Date == gun;
                        _ipucu.SetToolTip(kutu, IpucuUret(gun, liste));
                    }
                }
                finally { _izgara.ResumeLayout(true); }

                if (_ustSerit != null) _ustSerit.Invalidate();
            }
            catch (Exception ex)
            {
                HataGoster("IzgarayiTazele", ex, "Takvim yenilenirken bir sorun oluştu.");
            }
        }

        private void SagPaneliTazele()
        {
            try
            {
                var gecikmis = Veritabani.GecmisBekleyenler();
                var yaklasan = Veritabani.Yaklasanlar(10);

                var bugun = new List<Kayit>();
                var ucGun = new List<Kayit>();
                var yediGun = new List<Kayit>();
                var onGun = new List<Kayit>();

                foreach (var k in yaklasan)
                {
                    int kalan = (k.Tarih.Date - DateTime.Today).Days;
                    if (kalan == 0) bugun.Add(k);
                    else if (kalan >= 1 && kalan <= 3) ucGun.Add(k);
                    else if (kalan >= 4 && kalan <= 7) yediGun.Add(k);
                    else if (kalan >= 8 && kalan <= 10) onGun.Add(k);
                }

                _gecikmisAdet = gecikmis.Count;
                _buHaftaAdet = bugun.Count + ucGun.Count + yediGun.Count;

                _akis.SuspendLayout();
                try
                {
                    // Eski kartlar once koleksiyondan cikarilir, sonra dispose edilir
                    _gecikmisBasligi = null;
                    var eskiler = new List<Control>();
                    foreach (Control c in _akis.Controls) eskiler.Add(c);
                    _akis.Controls.Clear();
                    foreach (var c in eskiler)
                    {
                        try { c.Dispose(); } catch { }
                    }

                    int genislik = KartGenisligi();
                    int eklenen = 0;

                    eklenen += GrupEkle("GECİKMİŞ", Tema.KritikKoyu, gecikmis, genislik);
                    eklenen += GrupEkle("BUGÜN", Tema.Kritik, bugun, genislik);
                    eklenen += GrupEkle("3 GÜN İÇİNDE", Tema.Kritik, ucGun, genislik);
                    eklenen += GrupEkle("7 GÜN İÇİNDE", Tema.Uyari, yediGun, genislik);
                    eklenen += GrupEkle("10 GÜN İÇİNDE", Tema.Notr, onGun, genislik);

                    if (eklenen == 0)
                    {
                        var bos = new Label
                        {
                            Text = "Önümüzdeki 10 gün için kayıt yok.",
                            AutoSize = false,
                            Width = genislik,
                            Height = 64,
                            TextAlign = ContentAlignment.MiddleCenter,
                            Font = Tema.FontGovde,
                            ForeColor = Tema.MetinSoluk,
                            BackColor = Tema.PanelZemin,
                            Margin = new Padding(0, 24, 0, 0)
                        };
                        _akis.Controls.Add(bos);
                    }
                }
                finally { _akis.ResumeLayout(true); }

                // Ilk dolumda kaydirma cubugu ancak yerlesim isledikten sonra belirir;
                // kart genisligi bu noktada bir kez daha duzeltilir.
                AkisYenidenBoyutlandi(this, EventArgs.Empty);

                if (_ozetKartlari != null) _ozetKartlari.Invalidate();
            }
            catch (Exception ex)
            {
                HataGoster("SagPaneliTazele", ex, "Yakın zamandaki kayıtlar listelenirken bir sorun oluştu.");
            }
        }

        /// <summary>Bir grubu (baslik + kartlar) ekler. Bos grup icin 0 doner.</summary>
        private int GrupEkle(string metin, Color renk, List<Kayit> liste, int genislik)
        {
            if (liste == null || liste.Count == 0) return 0;

            var baslik = new GrupBasligi(metin, renk, liste.Count);
            baslik.Dock = DockStyle.None;
            baslik.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            baslik.Margin = new Padding(0, _akis.Controls.Count == 0 ? 2 : 14, 0, 6);
            baslik.Width = genislik;
            if (baslik.Height <= 0) baslik.Height = 26;
            _akis.Controls.Add(baslik);

            if (metin == "GECİKMİŞ") _gecikmisBasligi = baslik;

            foreach (var k in liste)
            {
                var kart = new YaklasanKart(k);
                kart.Dock = DockStyle.None;
                kart.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                kart.Margin = new Padding(0, 0, 0, 8);
                kart.Width = genislik;
                kart.Tiklandi += Kart_Tiklandi;
                kart.CiftTiklandi += Kart_CiftTiklandi;
                kart.DurumDegistirildi += Kart_DurumDegistirildi;
                _akis.Controls.Add(kart);
            }

            return liste.Count;
        }

        private void DurumSeridiniTazele()
        {
            try
            {
                DateTime ayBasi = new DateTime(_aktifAy.Year, _aktifAy.Month, 1);
                DateTime aySonu = ayBasi.AddMonths(1).AddDays(-1);
                _ozet = Veritabani.AraligiOzetle(ayBasi, aySonu) ?? new Ozet();

                // "Odenen" vade tarihine gore degil, kaydin FIILEN kapandigi tarihe gore sayilir.
                // Arsiv penceresi de ayni olcutu kullanir; boylece iki ekran ayni rakami verir.
                var odenen = OdemeTarihineGoreOzet(ayBasi, aySonu);
                _ozet.OdenenTutar = odenen.OdenenTutar;
                _ozet.OdenenAdet = odenen.OdenenAdet;

                // "BU AY ÖDENEN" karti her zaman icinde bulunulan aya bakar (gezilen aya degil);
                // tiklaninca acilan Arsiv penceresi de varsayilan olarak "Bu Ay" filtresiyle gelir.
                DateTime buAyBasi = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                _buAyOdenen = buAyBasi == ayBasi
                    ? odenen.OdenenTutar
                    : OdemeTarihineGoreOzet(buAyBasi, buAyBasi.AddMonths(1).AddDays(-1)).OdenenTutar;

                if (_altSerit != null) _altSerit.Invalidate();
                if (_ozetKartlari != null) _ozetKartlari.Invalidate();
            }
            catch (Exception ex)
            {
                HataGoster("DurumSeridiniTazele", ex, "Ay özeti hesaplanırken bir sorun oluştu.");
            }
        }

        /// <summary>Verilen aralikta FIILEN kapatilan (odeme tarihi bu araliga dusen) kayitlarin ozeti.</summary>
        private static Ozet OdemeTarihineGoreOzet(DateTime baslangic, DateTime bitis)
        {
            try
            {
                var ozet = Veritabani.ArsivOzeti(new ArsivFiltre
                {
                    Baslangic = baslangic,
                    Bitis = bitis,
                    TarihAlani = "Odeme"
                });
                return ozet ?? new Ozet();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("OdemeTarihineGoreOzet", ex);
                return new Ozet();
            }
        }

        /// <summary>Arsiv sayaci ve yedek gostergesi gibi yardimci sayilari tazeler.</summary>
        private void SayaclariTazele()
        {
            try
            {
                _arsivAdedi = Veritabani.ArsivAdedi();
                YedekMetniniTazele();
                UstSeridiKonumlandir();
                if (_altSerit != null) _altSerit.Invalidate();
            }
            catch (Exception ex) { Veritabani.Hata("SayaclariTazele", ex); }
        }

        private void YeniDugmesiniTazele()
        {
            try
            {
                if (_btnYeni == null) return;

                string metin = "Yeni Kayıt";
                if (_seciliGun != DateTime.MinValue)
                    metin += " · " + _seciliGun.ToString("dd.MM", Tema.Tr);

                if (_btnYeni.Text == metin) return;
                _btnYeni.Text = metin;

                int genislik = TextRenderer.MeasureText(metin, Tema.FontGovdeKalin).Width + 28;
                if (genislik < 128) genislik = 128;
                if (genislik > 176) genislik = 176;
                _btnYeni.Width = genislik;

                UstSeridiKonumlandir();
            }
            catch (Exception ex) { Veritabani.Hata("YeniDugmesiniTazele", ex); }
        }

        private string IpucuUret(DateTime gun, List<Kayit> liste)
        {
            try
            {
                if (liste == null || liste.Count == 0) return string.Empty;

                var yazi = new StringBuilder();
                yazi.Append(gun.ToString("d MMMM yyyy dddd", Tema.Tr));

                int sinir = Math.Min(liste.Count, 12);
                for (int i = 0; i < sinir; i++)
                {
                    var k = liste[i];
                    yazi.AppendLine();
                    yazi.Append("• ");
                    yazi.Append(k.TipEtiketi);
                    yazi.Append(" · ");
                    yazi.Append(k.OzetMetni);
                    if (k.FinansalMi) yazi.Append(k.OdendiMi ? "  (Ödendi)" : "  (Bekliyor)");
                }
                if (liste.Count > sinir)
                {
                    yazi.AppendLine();
                    yazi.Append("… ve " + (liste.Count - sinir) + " kayıt daha");
                }
                return yazi.ToString();
            }
            catch { return string.Empty; }
        }

        // ==================================================================
        // OLAYLAR
        // ==================================================================

        private void Kutu_GunTiklandi(object gonderen, DateTime tarih)
        {
            BildirimPaneliniKapat();
            _seciliGun = tarih.Date;
            SecimiUygula();
            YeniDugmesiniTazele();
        }

        /// <summary>Gune cift tiklamak artik gun detayini acar (yeni kayit acmaz).</summary>
        private void Kutu_GunCiftTiklandi(object gonderen, DateTime tarih)
        {
            _seciliGun = tarih.Date;
            SecimiUygula();
            YeniDugmesiniTazele();
            GunDetayiniAc(tarih);
        }

        private void Kayit_CiftTiklandi(object gonderen, Kayit kayit)
        {
            if (kayit == null) return;
            _seciliGun = kayit.Tarih.Date;
            SecimiUygula();
            YeniDugmesiniTazele();
            GunDetayiniAc(kayit.Tarih);
        }

        private void Kart_Tiklandi(object gonderen, Kayit kayit)
        {
            if (kayit == null) return;
            BildirimPaneliniKapat();
            _seciliGun = kayit.Tarih.Date;

            var hedefAy = new DateTime(kayit.Tarih.Year, kayit.Tarih.Month, 1);
            if (hedefAy != _aktifAy)
            {
                _aktifAy = hedefAy;
                IzgarayiTazele();
                DurumSeridiniTazele();
            }
            else
            {
                SecimiUygula();
            }

            YeniDugmesiniTazele();
        }

        private void Kart_CiftTiklandi(object gonderen, Kayit kayit)
        {
            // Uygulamanin her yerinde cift tik = o gunun dokumunu ac.
            // Duzenleme gun detayindaki kalem dugmesinden ve sag tik menusunden yapilir.
            if (kayit == null) return;
            GunDetayiniAc(kayit.Tarih);
        }

        private void Kart_DurumDegistirildi(object gonderen, Kayit kayit)
        {
            if (kayit == null || kayit.Id <= 0) return;
            try
            {
                Veritabani.DurumAyarla(kayit.Id, Durumlar.Odendi);
                TumunuTazele();
            }
            catch (Exception ex)
            {
                HataGoster("Kart_DurumDegistirildi", ex, "Kaydın durumu güncellenemedi.");
            }
        }

        private void Kayit_SagTiklandi(object gonderen, Kayit kayit)
        {
            if (kayit == null) return;
            try
            {
                _menuKaydi = kayit;

                var eskiler = new List<ToolStripItem>();
                foreach (ToolStripItem it in _kayitMenu.Items) eskiler.Add(it);
                _kayitMenu.Items.Clear();
                foreach (var it in eskiler)
                {
                    try { it.Dispose(); } catch { }
                }

                var detay = new ToolStripMenuItem("Gün detayını aç") { Font = Tema.FontGovdeKalin };
                detay.Click += (g, e) => { if (_menuKaydi != null) GunDetayiniAc(_menuKaydi.Tarih); };
                _kayitMenu.Items.Add(detay);

                _kayitMenu.Items.Add(new ToolStripSeparator());

                var duzenle = new ToolStripMenuItem("Düzenle") { Font = Tema.FontGovde };
                duzenle.Click += (g, e) => KaydiDuzenle(_menuKaydi);
                _kayitMenu.Items.Add(duzenle);

                bool odendi = kayit.OdendiMi;
                var durum = new ToolStripMenuItem(odendi ? "Bekliyor olarak işaretle" : "Ödendi olarak işaretle")
                {
                    Font = Tema.FontGovde
                };
                durum.Click += (g, e) => DurumuDegistir(_menuKaydi, odendi ? Durumlar.Bekliyor : Durumlar.Odendi);
                _kayitMenu.Items.Add(durum);

                _kayitMenu.Items.Add(new ToolStripSeparator());

                var sil = new ToolStripMenuItem("Sil") { Font = Tema.FontGovde };
                sil.Click += (g, e) => KaydiSil(_menuKaydi);
                _kayitMenu.Items.Add(sil);

                _kayitMenu.Show(System.Windows.Forms.Cursor.Position);
            }
            catch (Exception ex)
            {
                HataGoster("Kayit_SagTiklandi", ex, "İşlem menüsü açılamadı.");
            }
        }

        private void SecimiUygula()
        {
            try
            {
                for (int i = 0; i < KutuSayisi; i++)
                {
                    DateTime gun = _izgaraBaslangici.AddDays(i).Date;
                    _kutular[i].Secili = _seciliGun != DateTime.MinValue && _seciliGun.Date == gun;
                }
            }
            catch (Exception ex) { Veritabani.Hata("SecimiUygula", ex); }
        }

        /// <summary>Secim varsa secili gun, yoksa bugun.</summary>
        private DateTime SeciliVeyaBugun()
        {
            return _seciliGun == DateTime.MinValue ? DateTime.Today : _seciliGun.Date;
        }

        // ==================================================================
        // ISLEMLER
        // ==================================================================

        private void YeniKayit(DateTime tarih)
        {
            try
            {
                BildirimPaneliniKapat();
                using (var form = new VeriGirisFormu(tarih.Date))
                {
                    var sonuc = form.ShowDialog(this);
                    if (sonuc == DialogResult.OK || form.Silindi)
                    {
                        _seciliGun = tarih.Date;
                        TumunuTazele();
                    }
                }
            }
            catch (Exception ex)
            {
                HataGoster("YeniKayit", ex, "Kayıt penceresi açılamadı.");
            }
        }

        private void GunDetayiniAc(DateTime gun)
        {
            try
            {
                BildirimPaneliniKapat();
                using (var form = new GunDetayFormu(gun.Date))
                {
                    form.ShowDialog(this);
                    if (form.DegisiklikYapildi) TumunuTazele();
                }
            }
            catch (Exception ex)
            {
                HataGoster("GunDetayiniAc", ex, "Gün detayı açılamadı.");
            }
        }

        private void ArsiviAc()
        {
            try
            {
                BildirimPaneliniKapat();
                using (var form = new ArsivFormu())
                {
                    form.ShowDialog(this);
                    if (form.DegisiklikYapildi) TumunuTazele();
                    else SayaclariTazele();
                }
            }
            catch (Exception ex)
            {
                HataGoster("ArsiviAc", ex, "Arşiv penceresi açılamadı.");
            }
        }

        private void KaydiDuzenle(Kayit kayit)
        {
            if (kayit == null) return;
            try
            {
                BildirimPaneliniKapat();
                using (var form = new VeriGirisFormu(kayit))
                {
                    var sonuc = form.ShowDialog(this);
                    if (sonuc == DialogResult.OK || form.Silindi)
                        TumunuTazele();
                }
            }
            catch (Exception ex)
            {
                HataGoster("KaydiDuzenle", ex, "Kayıt penceresi açılamadı.");
            }
        }

        private void DurumuDegistir(Kayit kayit, string yeniDurum)
        {
            if (kayit == null || kayit.Id <= 0) return;
            try
            {
                Veritabani.DurumAyarla(kayit.Id, yeniDurum);
                TumunuTazele();
            }
            catch (Exception ex)
            {
                HataGoster("DurumuDegistir", ex, "Kaydın durumu güncellenemedi.");
            }
        }

        private void KaydiSil(Kayit kayit)
        {
            if (kayit == null || kayit.Id <= 0) return;
            try
            {
                string ad = string.IsNullOrWhiteSpace(kayit.Baslik) ? kayit.TipEtiketi : kayit.Baslik.Trim();
                var onay = MessageBox.Show(this,
                    "Bu kayıt silinecek:\n\n" + ad + "\n" + kayit.Tarih.ToString("d MMMM yyyy", Tema.Tr) +
                    "\n\nSilmek istediğinize emin misiniz?",
                    "Kaydı Sil",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);

                if (onay != DialogResult.Yes) return;

                Veritabani.Sil(kayit.Id);
                BildirimMotoru.KayitSilindi(kayit.Id);
                TumunuTazele();
            }
            catch (Exception ex)
            {
                HataGoster("KaydiSil", ex, "Kayıt silinemedi.");
            }
        }

        private void AyaGit(DateTime ay)
        {
            try
            {
                BildirimPaneliniKapat();
                _aktifAy = new DateTime(ay.Year, ay.Month, 1);
                IzgarayiTazele();
                DurumSeridiniTazele();
                if (_ustSerit != null) _ustSerit.Invalidate();
            }
            catch (Exception ex)
            {
                HataGoster("AyaGit", ex, "Ay değiştirilirken bir sorun oluştu.");
            }
        }

        private void BugunuGoster()
        {
            _seciliGun = DateTime.Today;
            AyaGit(DateTime.Today);
            YeniDugmesiniTazele();
        }

        /// <summary>Elle yedekleme (Ctrl+B). Otomatik yedekten bagimsizdir.</summary>
        private void Yedekle()
        {
            try
            {
                using (var kaydet = new SaveFileDialog())
                {
                    kaydet.Title = "Yedek dosyasını kaydet";
                    kaydet.Filter = "Veri dosyası (*.db)|*.db";
                    kaydet.FileName = "FinansTakip-yedek-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".db";
                    kaydet.OverwritePrompt = true;

                    if (kaydet.ShowDialog(this) != DialogResult.OK) return;

                    if (Veritabani.Yedekle(kaydet.FileName))
                    {
                        MessageBox.Show(this,
                            "Yedek alındı.\n\n" + kaydet.FileName,
                            "Acme Finans Takip",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        MessageBox.Show(this,
                            "Yedek alınamadı. Seçtiğiniz klasöre yazma izniniz olduğundan emin olun.",
                            "Acme Finans Takip",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                HataGoster("Yedekle", ex, "Yedekleme sırasında bir sorun oluştu.");
            }
        }

        private void HataGoster(string nerede, Exception ex, string mesaj)
        {
            Veritabani.Hata(nerede, ex);
            try
            {
                MessageBox.Show(this,
                    mesaj + "\n\nProgram çalışmaya devam ediyor.",
                    "Acme Finans Takip",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch { }
        }

        // ==================================================================
        // OTOMATIK HATIRLATICI / KISAYOLLAR / YASAM DONGUSU
        // ==================================================================

        private void GunDegisimiKontrol(object gonderen, EventArgs e)
        {
            try
            {
                if (DateTime.Today != _sonBilinenGun)
                {
                    _sonBilinenGun = DateTime.Today;
                    _taramaSayaci = 0;
                    BildirimMotoru.Tara();
                    TumunuTazele();
                    return;
                }

                _taramaSayaci++;
                if (_taramaSayaci >= TaramaTickAraligi)
                {
                    _taramaSayaci = 0;
                    BildirimMotoru.Tara();
                }
            }
            catch (Exception ex) { Veritabani.Hata("GunDegisimiKontrol", ex); }
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            try
            {
                if (DateTime.Today != _sonBilinenGun)
                {
                    _sonBilinenGun = DateTime.Today;
                    BildirimMotoru.Tara();
                    TumunuTazele();
                }
            }
            catch (Exception ex) { Veritabani.Hata("OnActivated", ex); }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                BildirimMotoru.Baslat();
                Yedekleyici.Baslat();

                UstSeridiKonumlandir();
                BildirimPaneliniKonumlandir();
                TumunuTazele();

                BildirimMotoru.Tara();
                ZiliTazele();
            }
            catch (Exception ex) { Veritabani.Hata("MainForm.OnLoad", ex); }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            BildirimPaneliniKonumlandir();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            BildirimPaneliniKapat();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            IlkCalistirmaBilgisi();
        }

        private void IlkCalistirmaBilgisi()
        {
            try
            {
                string bayrak = Path.Combine(AppContext.BaseDirectory, ".ilk_calistirma");
                if (File.Exists(bayrak)) return;
                if (Veritabani.ToplamKayit() != 0) return;

                MessageBox.Show(this,
                    "Hoş geldiniz.\n\n" +
                    "• Bir güne ÇİFT TIKLAYARAK o günün tüm kayıtlarını görebilirsiniz.\n" +
                    "• Yeni kayıt eklemek için günü TEK TIKLA seçip sağ üstteki 'Yeni Kayıt' düğmesine basın.\n" +
                    "• Ödendi olarak işaretlediğiniz kayıtlar Arşiv'e taşınır.",
                    "Acme Finans Takip",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                try { File.WriteAllText(bayrak, string.Empty); }
                catch (Exception ex) { Veritabani.Hata("IlkCalistirmaBayragi", ex); }
            }
            catch (Exception ex) { Veritabani.Hata("IlkCalistirmaBilgisi", ex); }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (KisayolIsle(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (KisayolIsle(e.KeyData))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }

        /// <summary>Klavye kisayollari. Islendiyse true doner.</summary>
        private bool KisayolIsle(Keys keyData)
        {
            try
            {
                bool ctrl = (keyData & Keys.Control) == Keys.Control;
                Keys tus = keyData & Keys.KeyCode;
                bool metinKutusunda = ActiveControl is TextBoxBase;

                if (ctrl)
                {
                    if (metinKutusunda && (tus == Keys.A || tus == Keys.C || tus == Keys.V || tus == Keys.X))
                        return false;

                    switch (tus)
                    {
                        case Keys.N: YeniKayit(SeciliVeyaBugun()); return true;
                        case Keys.T: BugunuGoster(); return true;
                        case Keys.B: Yedekle(); return true;
                        case Keys.A: ArsiviAc(); return true;
                        case Keys.D: GunDetayiniAc(SeciliVeyaBugun()); return true;
                        case Keys.J: BildirimPaneliniDegistir(); return true;
                    }
                    return false;
                }

                switch (tus)
                {
                    case Keys.F5:
                        TumunuTazele();
                        return true;

                    case Keys.Home:
                        if (metinKutusunda) return false;
                        BugunuGoster();
                        return true;

                    case Keys.Enter:
                        if (metinKutusunda) return false;
                        GunDetayiniAc(SeciliVeyaBugun());
                        return true;

                    case Keys.Escape:
                        if (_bildirimPaneli != null && _bildirimPaneli.Acik)
                        {
                            BildirimPaneliniKapat();
                            return true;
                        }
                        _seciliGun = DateTime.MinValue;
                        SecimiUygula();
                        YeniDugmesiniTazele();
                        return true;

                    case Keys.Left:
                    case Keys.PageUp:
                        if (metinKutusunda) return false;
                        AyaGit(_aktifAy.AddMonths(-1));
                        return true;

                    case Keys.Right:
                    case Keys.PageDown:
                        if (metinKutusunda) return false;
                        AyaGit(_aktifAy.AddMonths(1));
                        return true;
                }
            }
            catch (Exception ex) { Veritabani.Hata("KisayolIsle", ex); }

            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try
                {
                    if (_yeniBildirimTutamak != null)
                    {
                        BildirimMotoru.YeniBildirim -= _yeniBildirimTutamak;
                        _yeniBildirimTutamak = null;
                    }
                    if (_bildirimDegistiTutamak != null)
                    {
                        BildirimMotoru.Degisti -= _bildirimDegistiTutamak;
                        _bildirimDegistiTutamak = null;
                    }
                    if (_yedekAlindiTutamak != null)
                    {
                        Yedekleyici.YedekAlindi -= _yedekAlindiTutamak;
                        _yedekAlindiTutamak = null;
                    }
                    if (_yedekBasarisizTutamak != null)
                    {
                        Yedekleyici.YedekBasarisiz -= _yedekBasarisizTutamak;
                        _yedekBasarisizTutamak = null;
                    }

                    try { Yedekleyici.Durdur(); } catch { }
                    try { AkanBildirim.TumunuKapat(); } catch { }

                    if (_gunDegisimZamanlayici != null)
                    {
                        _gunDegisimZamanlayici.Stop();
                        _gunDegisimZamanlayici.Tick -= GunDegisimiKontrol;
                        _gunDegisimZamanlayici.Dispose();
                        _gunDegisimZamanlayici = null;
                    }

                    if (_ozetZamanlayici != null)
                    {
                        _ozetZamanlayici.Stop();
                        _ozetZamanlayici.Tick -= OzetHoverTick;
                        _ozetZamanlayici.Dispose();
                        _ozetZamanlayici = null;
                    }

                    if (_ipucu != null) { _ipucu.Dispose(); _ipucu = null; }

                    if (_kayitMenu != null) { _kayitMenu.Dispose(); _kayitMenu = null; }
                }
                catch (Exception ex) { Veritabani.Hata("MainForm.Dispose", ex); }
                // Not: Tema'daki paylasilan Font / StringFormat ve Varliklar.Logo
                // uygulama omru boyunca yasar, burada dispose EDILMEZ.
            }
            base.Dispose(disposing);
        }

        // ==================================================================
        // Ic yardimci kontrol
        // ==================================================================

        /// <summary>Titremesiz ozel cizim icin hazirlanmis panel.</summary>
        private sealed class CizimPaneli : Panel
        {
            public CizimPaneli()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }
        }

        /// <summary>
        /// Ust seritte bir dugmenin sag ust kosesine binen kucuk sayac rozeti.
        /// Kendi penceresi oldugu icin gercek bir Button'in uzerinde gorunebilir
        /// (Panel.Paint ile dugmenin uzerine cizim yapilamaz).
        /// </summary>
        private sealed class SayacRozeti : Control
        {
            /// <summary>Rozet dairesinin capi (piksel).</summary>
            public const int Cap = 18;

            /// <summary>Daireyi ust seritten ayiran halkanin kalinligi.</summary>
            private const float HalkaKalinligi = 2f;

            /// <summary>Cok haneli sayida hapa donusurken yanlarda birakilan bosluk.</summary>
            private const int YanNefes = 10;

            /// <summary>Rozet sayisi ASLA kirpilmamali; bu yuzden Trimming = None.</summary>
            private static readonly StringFormat RozetBicimi = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.None,
                FormatFlags = StringFormatFlags.NoWrap
            };

            private int _sayi;

            public SayacRozeti()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);

                Size = new Size(Cap, Cap);
                BackColor = Tema.MarkaSiyah;
                Cursor = Cursors.Hand;
                TabStop = false;
            }

            /// <summary>
            /// Gosterilen sayi. 0 veya altinda rozet bos cizilir.
            /// Iki haneli sayilarda rozet daireden "hap" sekline genisler -
            /// sabit capa sigdirmaya calismak "11" degerini "1" olarak kirpar.
            /// </summary>
            public int Sayi
            {
                get { return _sayi; }
                set
                {
                    if (_sayi == value) return;
                    _sayi = value;
                    GenisligiTazele();
                    Invalidate();
                }
            }

            /// <summary>Metne gore rozet genisligini yeniden hesaplar.</summary>
            private void GenisligiTazele()
            {
                int hedef = Cap;
                if (_sayi > 0)
                {
                    string metin = Metin();
                    int olcu = TextRenderer.MeasureText(metin, Yazitipi(metin)).Width;
                    hedef = Math.Max(Cap, olcu + YanNefes);
                }
                if (Width != hedef) Size = new Size(hedef, Cap);
            }

            private string Metin()
            {
                return _sayi > 99 ? "99+" : _sayi.ToString(Tema.Tr);
            }

            private static Font Yazitipi(string metin)
            {
                return metin.Length > 2 ? Tema.FontMini : Tema.FontKucukKalin;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    Tema.CizimKalitesi(g);

                    // Zemin: ust seridin rengi (dugmeden ayiran halkayi olusturur)
                    using (var zemin = new SolidBrush(BackColor))
                        g.FillRectangle(zemin, ClientRectangle);

                    if (_sayi <= 0) return;

                    var dis = new RectangleF(0.5f, 0.5f, Width - 1f, Cap - 1f);
                    Tema.YuvarlatilmisDoldur(g, dis, dis.Height / 2f, Tema.MarkaSiyah);

                    var ic = new RectangleF(HalkaKalinligi, HalkaKalinligi,
                                            Width - HalkaKalinligi * 2f, Cap - HalkaKalinligi * 2f);
                    Tema.YuvarlatilmisDoldur(g, ic, ic.Height / 2f, Tema.MarkaTuruncu);

                    string metin = Metin();

                    // Tema.OrtaOrta EllipsisCharacter kirptigi icin BURADA KULLANILMAZ.
                    using (var f = new SolidBrush(Tema.MarkaSiyah))
                        g.DrawString(metin, Yazitipi(metin), f, new RectangleF(0, 0, Width, Cap), RozetBicimi);
                }
                catch { /* cizim hatasi kullaniciyi rahatsiz etmemeli */ }
            }
        }
    }
}
