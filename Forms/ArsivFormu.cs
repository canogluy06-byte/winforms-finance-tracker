using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using FinansTakip.Core;

namespace FinansTakip.Forms
{
    /// <summary>
    /// Arsiv penceresi: tamamlanmis / odenmis kayitlarin uzun tablo dokumu.
    /// Takvim izgarasi yoktur. Ust serit + filtre seridi + tablo + ozet seridi.
    /// </summary>
    public sealed class ArsivFormu : Form
    {
        // ---------- Yerlesim sabitleri ----------
        private const int UstYukseklik = 72;
        private const int FiltreYukseklik = 96;        // filtreler her zaman iki satir halinde durur
        private const int FiltreSatir1Y = 12;          // ust satirin ust kenari
        private const int FiltreSatir2Y = 52;          // alt satirin ust kenari
        private const int FiltreSatirYuksekligi = 32;
        private const int AramaEnAz = 200;             // arama kutusunun okunabilir kaldigi en dar hali
        private const int AramaEnCok = 360;            // genis pencerede gereksiz yere uzamasin
        private const int AltYukseklik = 56;
        private const int Kenar = 16;
        private const int DugmeYuksekligi = 36;

        // ---------- Sutun sirasi ----------
        private const int SVade = 0;
        private const int SOdeme = 1;
        private const int STur = 2;
        private const int SAciklama = 3;
        private const int STutar = 4;
        private const int SKapanis = 5;
        private const int SDurum = 6;

        private static readonly string[] SutunBasliklari =
            { "Vade Tarihi", "Ödendiği Tarih", "Tür", "Açıklama", "Tutar", "Kapanış", "Durum" };

        // Sutunun veritabanindaki siralama anahtari. null = siralanamaz.
        private static readonly string[] SutunSiralari =
            { "Vade", "Odeme", "Tip", "Baslik", "Tutar", null, null };

        private static readonly string[] HizliEtiketler = { "Bu Ay", "Son 3 Ay", "Bu Yıl", "Tümü" };

        // Hizli aralik dugmelerinin taban genislikleri. Gercek genislik metin olculup
        // Math.Max(taban, olcu + 20) ile bulunur; boylece metin asla kirpilmaz.
        private static readonly int[] HizliTabanGenislikler = { 78, 88, 78, 70 };

        // ---------- Durum ----------
        private readonly ArsivFiltre _filtre = new ArsivFiltre();
        private List<Kayit> _liste = new List<Kayit>();
        private bool _yukleniyor;
        private bool _tumZaman;
        private bool _filtreYerlesiyor;       // yukseklik degisimi Resize olayini yeniden tetikler
        private int _hizliSecim = 0;          // 0..3 hizli aralik, -1 elle secim
        private long _sonSeciliId;

        // ---------- Kontroller ----------
        private BaslikSeridi _ust;
        private Dugme _btnDisaAktar;
        private Dugme _btnKapat;

        private CizgiliSerit _filtreSerit;
        private Label _lblTarih;
        private ComboBox _cmbTarihAlani;
        private DateTimePicker _dtBas;
        private Label _lblTire;
        private DateTimePicker _dtBit;
        private Button[] _hizliDugmeler;
        private Label _lblTur;
        private ComboBox _cmbTur;
        private AramaKutusu _arama;
        private System.Windows.Forms.Timer _aramaZamanlayici;

        private IcerikPaneli _icerik;
        private DataGridView _tablo;
        private Label _lblBos;

        private OzetSeridi _alt;
        private Dugme _btnDuzenle;
        private Dugme _btnCikar;
        private Dugme _btnSil;

        private ContextMenuStrip _menu;

        // ---------- Sozlesme ----------

        /// <summary>Bu pencere acikken veri degistiyse true doner.</summary>
        public bool DegisiklikYapildi { get; private set; }

        public ArsivFormu()
        {
            Kur();
        }

        // ==================================================================
        // Kurulum
        // ==================================================================

        private void Kur()
        {
            Text = "Arşiv — Tamamlanan Kayıtlar";
            try { Icon = Varliklar.Ikon; } catch { /* ikon yoksa onemsiz */ }
            BackColor = Tema.ArkaPlan;
            Font = Tema.FontGovde;
            Size = new Size(1180, 760);
            MinimumSize = new Size(1040, 620);
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            DoubleBuffered = true;

            _yukleniyor = true;             // kurulum sirasindaki olaylar sorgu tetiklemesin

            MenuKur();
            IcerikKur();      // Dock = Fill once eklenir
            AltKur();         // sonra Bottom
            FiltreKur();      // sonra Top
            UstKur();         // en son Top -> en ustte kalir

            _aramaZamanlayici = new System.Windows.Forms.Timer();
            _aramaZamanlayici.Interval = 300;
            _aramaZamanlayici.Tick += AramaZamaniDoldu;

            HizliUygula(0, false);
            _filtre.SiralamaSutunu = "Odeme";
            _filtre.Artan = false;

            _yukleniyor = false;
            Load += (gonderen, e) => Tazele();
        }

        // ---------- 1) Ust serit ----------

        private void UstKur()
        {
            _ust = new BaslikSeridi();
            _ust.Dock = DockStyle.Top;
            _ust.Height = UstYukseklik;

            Color seritZemin = Tema.Karistir(Tema.MarkaSiyah, Tema.MarkaSiyah2, 0.5f);

            _btnDisaAktar = new Dugme();
            _btnDisaAktar.Text = "Excel'e Aktar (CSV)";
            _btnDisaAktar.Size = new Size(168, DugmeYuksekligi);
            _btnDisaAktar.Zemin = Tema.MarkaTuruncu;
            _btnDisaAktar.ZeminHover = Tema.Aciklastir(Tema.MarkaTuruncu, 0.16f);
            _btnDisaAktar.Yazi = Tema.MarkaSiyah;
            _btnDisaAktar.DisZemin = seritZemin;
            _btnDisaAktar.Click += (g, e) => DisaAktar();

            _btnKapat = new Dugme();
            _btnKapat.Text = "Kapat";
            _btnKapat.Size = new Size(92, DugmeYuksekligi);
            _btnKapat.Zemin = Tema.Saydam(Tema.MetinTers, 0);
            _btnKapat.ZeminHover = Tema.Saydam(Tema.MetinTers, 38);
            _btnKapat.Kenar = Tema.Saydam(Tema.MetinTers, 90);
            _btnKapat.Yazi = Tema.MetinTers;
            _btnKapat.DisZemin = seritZemin;
            _btnKapat.Click += (g, e) => Close();

            _ust.Controls.Add(_btnDisaAktar);
            _ust.Controls.Add(_btnKapat);
            _ust.Resize += (g, e) => UstYerlestir();

            Controls.Add(_ust);
            UstYerlestir();
        }

        private void UstYerlestir()
        {
            if (_ust == null || _btnKapat == null || _btnDisaAktar == null) return;
            int y = (UstYukseklik - DugmeYuksekligi) / 2 - 1;
            int sag = _ust.ClientSize.Width - 24;

            _btnKapat.Location = new Point(sag - _btnKapat.Width, y);
            _btnDisaAktar.Location = new Point(_btnKapat.Left - 12 - _btnDisaAktar.Width, y);
        }

        // ---------- 2) Filtre seridi ----------

        private void FiltreKur()
        {
            _filtreSerit = new CizgiliSerit();
            _filtreSerit.Dock = DockStyle.Top;
            _filtreSerit.Height = FiltreYukseklik;
            _filtreSerit.BackColor = Tema.Kutu;

            _lblTarih = Etiket("Tarih türü:");
            _cmbTarihAlani = Acilir(150);
            _cmbTarihAlani.Items.Add("Ödeme tarihi");
            _cmbTarihAlani.Items.Add("Vade tarihi");
            _cmbTarihAlani.SelectedIndex = 0;
            _cmbTarihAlani.SelectedIndexChanged += FiltreDegisti;

            _dtBas = Takvim();
            _dtBit = Takvim();
            _lblTire = Etiket("—");
            _lblTire.TextAlign = ContentAlignment.MiddleCenter;
            _lblTire.ForeColor = Tema.MetinCokSoluk;

            _hizliDugmeler = new Button[HizliEtiketler.Length];
            for (int i = 0; i < HizliEtiketler.Length; i++)
            {
                var d = new Button();
                d.Text = HizliEtiketler[i];
                // Metin sigmazsa dugme genisler; sabit genislik metni kirpmaz.
                int olcu = TextRenderer.MeasureText(HizliEtiketler[i], Tema.FontKucukKalin).Width + 20;
                int taban = i < HizliTabanGenislikler.Length ? HizliTabanGenislikler[i] : 70;
                d.Size = new Size(Math.Max(taban, olcu), 30);
                d.FlatStyle = FlatStyle.Flat;
                d.FlatAppearance.BorderSize = 0;
                d.FlatAppearance.MouseOverBackColor = Tema.KutuHover;
                d.FlatAppearance.MouseDownBackColor = Tema.Cizgi;
                d.BackColor = Tema.PanelZemin;
                d.ForeColor = Tema.Metin;
                d.Font = Tema.FontKucukKalin;
                d.Cursor = Cursors.Hand;
                d.TabStop = false;
                d.UseVisualStyleBackColor = false;
                d.Tag = i;
                d.Click += HizliTiklandi;
                _hizliDugmeler[i] = d;
            }

            _lblTur = Etiket("Tür:");
            _cmbTur = Acilir(130);
            _cmbTur.Items.Add("Tümü");
            for (int i = 0; i < KayitTipleri.Hepsi.Length; i++)
                _cmbTur.Items.Add(KayitTipleri.Etiket(KayitTipleri.Hepsi[i]));
            _cmbTur.SelectedIndex = 0;
            _cmbTur.SelectedIndexChanged += FiltreDegisti;

            _arama = new AramaKutusu();
            _arama.Size = new Size(AramaEnAz, 30);
            _arama.Kutu.TextChanged += AramaDegisti;

            _filtreSerit.Controls.Add(_lblTarih);
            _filtreSerit.Controls.Add(_cmbTarihAlani);
            _filtreSerit.Controls.Add(_dtBas);
            _filtreSerit.Controls.Add(_lblTire);
            _filtreSerit.Controls.Add(_dtBit);
            for (int i = 0; i < _hizliDugmeler.Length; i++) _filtreSerit.Controls.Add(_hizliDugmeler[i]);
            _filtreSerit.Controls.Add(_lblTur);
            _filtreSerit.Controls.Add(_cmbTur);
            _filtreSerit.Controls.Add(_arama);

            _filtreSerit.Resize += (g, e) => FiltreYerlestir();

            Controls.Add(_filtreSerit);
            FiltreYerlestir();
        }

        /// <summary>
        /// Etiketi kendi metnine gore olculmus genislikte kurar. Sabit genislik
        /// kullanilmaz; boylece "Tarih türü:" gibi metinler asla kirpilmaz.
        /// </summary>
        private Label Etiket(string metin)
        {
            var l = new Label();
            l.Text = metin;
            l.AutoSize = true;
            l.MinimumSize = new Size(TextRenderer.MeasureText(metin, Tema.FontGovde).Width + 6, 22);
            l.Font = Tema.FontGovde;
            l.ForeColor = Tema.MetinSoluk;
            l.BackColor = Color.Transparent;
            l.TextAlign = ContentAlignment.MiddleLeft;
            return l;
        }

        private ComboBox Acilir(int genislik)
        {
            var c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.Font = Tema.FontGovde;
            c.BackColor = Tema.PanelZemin;
            c.ForeColor = Tema.Metin;
            c.Width = genislik;
            c.TabStop = false;
            return c;
        }

        private DateTimePicker Takvim()
        {
            var t = new DateTimePicker();
            t.Format = DateTimePickerFormat.Short;
            t.Font = Tema.FontGovde;
            t.Width = 120;
            t.Height = 26;
            t.CalendarMonthBackground = Tema.Kutu;
            t.CalendarForeColor = Tema.Metin;
            t.CalendarTitleBackColor = Tema.MarkaSiyah;
            t.CalendarTitleForeColor = Tema.MetinTers;
            t.CalendarTrailingForeColor = Tema.MetinCokSoluk;
            t.TabStop = false;
            t.ValueChanged += TarihDegisti;
            return t;
        }

        /// <summary>
        /// Filtre seridini iki satir halinde yerlestirir.
        /// Ust satir: tarih turu + tarih araligi + hizli aralik dugmeleri.
        /// Alt satir: tur secimi ve saga yaslanmis arama kutusu.
        /// Kontroller soldan saga zincirlenir (her biri bir oncekinin Right degerine gore),
        /// boylece etiket ve dugme metinleri hicbir genislikte kirpilmaz.
        /// </summary>
        private void FiltreYerlestir()
        {
            if (_filtreSerit == null || _arama == null || _filtreYerlesiyor) return;
            _filtreYerlesiyor = true;

            try
            {
                int gen = _filtreSerit.ClientSize.Width;
                if (gen <= 0) return;

                if (_filtreSerit.Height != FiltreYukseklik)
                {
                    _filtreSerit.Height = FiltreYukseklik;
                    gen = _filtreSerit.ClientSize.Width;
                    if (gen <= 0) return;
                }

                int satir1 = FiltreSatir1Y + FiltreSatirYuksekligi / 2;
                int satir2 = FiltreSatir2Y + FiltreSatirYuksekligi / 2;

                // --- 1. satir ---
                int x = Kenar;

                Konumla(_lblTarih, x, satir1); x = _lblTarih.Right + 8;
                Konumla(_cmbTarihAlani, x, satir1); x = _cmbTarihAlani.Right + 12;
                Konumla(_dtBas, x, satir1); x = _dtBas.Right + 8;
                Konumla(_lblTire, x, satir1); x = _lblTire.Right + 8;
                Konumla(_dtBit, x, satir1); x = _dtBit.Right + 14;

                for (int i = 0; i < _hizliDugmeler.Length; i++)
                {
                    Konumla(_hizliDugmeler[i], x, satir1);
                    x = _hizliDugmeler[i].Right + 6;
                }

                // --- 2. satir ---
                x = Kenar;

                Konumla(_lblTur, x, satir2); x = _lblTur.Right + 8;
                Konumla(_cmbTur, x, satir2); x = _cmbTur.Right + 16;

                // Arama kutusu saga yaslanir; esneyen alan odur, etiketler degil.
                int kalan = gen - Kenar - x;
                int aramaGen = kalan;
                if (aramaGen > AramaEnCok) aramaGen = AramaEnCok;
                if (aramaGen < AramaEnAz) aramaGen = AramaEnAz;

                int aramaX = gen - Kenar - aramaGen;
                if (aramaX < x) aramaX = x;

                _arama.Size = new Size(aramaGen, 30);
                Konumla(_arama, aramaX, satir2);
            }
            catch (Exception ex) { Veritabani.Hata("ArsivFormu.FiltreYerlestir", ex); }
            finally { _filtreYerlesiyor = false; }
        }

        /// <summary>Kontrolu verilen X'e, dikeyde verilen orta cizgiye oturtur.</summary>
        private static void Konumla(Control c, int x, int merkezY)
        {
            if (c == null) return;
            c.Location = new Point(x, merkezY - c.Height / 2);
        }

        // ---------- 3) Tablo ----------

        private void IcerikKur()
        {
            _icerik = new IcerikPaneli();
            _icerik.Dock = DockStyle.Fill;
            _icerik.Padding = new Padding(16, 12, 16, 12);
            _icerik.BackColor = Tema.ArkaPlan;

            _lblBos = new Label();
            _lblBos.Dock = DockStyle.Fill;
            _lblBos.Text = "Bu filtreye uyan tamamlanmış kayıt yok.";
            _lblBos.TextAlign = ContentAlignment.MiddleCenter;
            _lblBos.Font = Tema.FontAltBaslik;
            _lblBos.ForeColor = Tema.MetinSoluk;
            _lblBos.BackColor = Color.Transparent;
            _lblBos.Visible = false;

            _tablo = new DataGridView();
            _tablo.Dock = DockStyle.Fill;
            _tablo.BorderStyle = BorderStyle.None;
            _tablo.BackgroundColor = Tema.ArkaPlan;
            _tablo.EnableHeadersVisualStyles = false;
            _tablo.AllowUserToAddRows = false;
            _tablo.AllowUserToDeleteRows = false;
            _tablo.AllowUserToResizeRows = false;
            _tablo.ReadOnly = true;
            _tablo.MultiSelect = false;
            _tablo.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _tablo.RowHeadersVisible = false;
            _tablo.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _tablo.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            _tablo.GridColor = Tema.Cizgi;
            _tablo.RowTemplate.Height = 40;
            _tablo.ScrollBars = ScrollBars.Vertical;
            _tablo.Font = Tema.FontGovde;
            _tablo.ColumnHeadersHeight = 40;
            _tablo.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _tablo.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;

            _tablo.ColumnHeadersDefaultCellStyle.BackColor = Tema.PanelZemin;
            _tablo.ColumnHeadersDefaultCellStyle.ForeColor = Tema.MetinSoluk;
            _tablo.ColumnHeadersDefaultCellStyle.SelectionBackColor = Tema.PanelZemin;
            _tablo.ColumnHeadersDefaultCellStyle.SelectionForeColor = Tema.MetinSoluk;
            _tablo.ColumnHeadersDefaultCellStyle.Font = Tema.FontKucukKalin;
            _tablo.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _tablo.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);

            _tablo.DefaultCellStyle.BackColor = Tema.Kutu;
            _tablo.DefaultCellStyle.ForeColor = Tema.Metin;
            _tablo.DefaultCellStyle.Font = Tema.FontGovde;
            _tablo.DefaultCellStyle.SelectionBackColor = Tema.Saydam(Tema.MarkaTuruncu, 46);
            _tablo.DefaultCellStyle.SelectionForeColor = Tema.Metin;
            _tablo.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            _tablo.AlternatingRowsDefaultCellStyle.BackColor = Tema.KutuDisAy;

            SutunlariKur();

            _tablo.CellFormatting += HucreBicimlendir;
            _tablo.ColumnHeaderMouseClick += BaslikTiklandi;
            _tablo.CellDoubleClick += SatirCiftTiklandi;
            _tablo.CellMouseDown += SatirFareIndi;
            _tablo.SelectionChanged += (gonderen, e) => SecimGuncelle();
            _tablo.Resize += (gonderen, e) => TabloBolgesi();
            _tablo.ContextMenuStrip = _menu;

            _icerik.Controls.Add(_tablo);
            _icerik.Controls.Add(_lblBos);
            Controls.Add(_icerik);
        }

        private void SutunlariKur()
        {
            // Agirliklar en dar pencerede (1040 px) bile Durum / Kapanis / tarih hucrelerinin
            // "..." ile kesilmemesine gore secildi. Yalnizca Aciklama sutunu kirpilabilir.
            _tablo.Columns.Add(Sutun("Vade", SutunBasliklari[SVade], 12, DataGridViewContentAlignment.MiddleCenter, Tema.FontGovde));
            _tablo.Columns.Add(Sutun("Odeme", SutunBasliklari[SOdeme], 14, DataGridViewContentAlignment.MiddleCenter, Tema.FontGovde));
            _tablo.Columns.Add(Sutun("Tur", SutunBasliklari[STur], 9, DataGridViewContentAlignment.MiddleLeft, Tema.FontGovde));
            _tablo.Columns.Add(Sutun("Aciklama", SutunBasliklari[SAciklama], 27, DataGridViewContentAlignment.MiddleLeft, Tema.FontGovde));
            _tablo.Columns.Add(Sutun("Tutar", SutunBasliklari[STutar], 14, DataGridViewContentAlignment.MiddleRight, Tema.FontGovdeKalin));
            _tablo.Columns.Add(Sutun("Kapanis", SutunBasliklari[SKapanis], 14, DataGridViewContentAlignment.MiddleCenter, Tema.FontGovde));
            _tablo.Columns.Add(Sutun("Durum", SutunBasliklari[SDurum], 13, DataGridViewContentAlignment.MiddleCenter, Tema.FontGovdeKalin));

            _tablo.Columns[STutar].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            _tablo.Columns[SVade].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _tablo.Columns[SOdeme].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _tablo.Columns[SKapanis].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _tablo.Columns[SDurum].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }

        private static DataGridViewTextBoxColumn Sutun(string ad, string baslik, int agirlik,
                                                       DataGridViewContentAlignment hiza, Font yazitipi)
        {
            var s = new DataGridViewTextBoxColumn();
            s.Name = ad;
            s.HeaderText = baslik;
            s.FillWeight = agirlik;
            s.ReadOnly = true;
            s.Resizable = DataGridViewTriState.False;
            s.SortMode = DataGridViewColumnSortMode.NotSortable;
            s.DefaultCellStyle.Alignment = hiza;
            s.DefaultCellStyle.Font = yazitipi;
            return s;
        }

        private void TabloBolgesi()
        {
            try
            {
                if (_tablo == null || _tablo.Width <= 2 || _tablo.Height <= 2) return;

                // Control.Region set edilirken eski Region WinForms tarafindan birakilmaz;
                // her Resize'da bir HRGN sizmasin diye acikca dispose edilir.
                var eskiBolge = _tablo.Region;
                using (var yol = Tema.YuvarlatilmisYol(new RectangleF(0, 0, _tablo.Width, _tablo.Height), 9f))
                    _tablo.Region = new Region(yol);
                if (eskiBolge != null) eskiBolge.Dispose();
            }
            catch { /* bolge kurulamazsa kose kare kalir, onemsiz */ }
        }

        // ---------- 4) Alt ozet seridi ----------

        private void AltKur()
        {
            _alt = new OzetSeridi();
            _alt.Dock = DockStyle.Bottom;
            _alt.Height = AltYukseklik;
            _alt.BackColor = Tema.Kutu;

            _btnDuzenle = AltDugme("Düzenle", 108, Tema.PanelZemin, Tema.Metin);
            _btnDuzenle.Click += (g, e) => Duzenle();

            _btnCikar = AltDugme("Arşivden Çıkar", 140, Tema.PanelZemin, Tema.Metin);
            _btnCikar.Click += (g, e) => ArsivdenCikar();

            _btnSil = AltDugme("Sil", 84, Tema.Kritik, Tema.MetinTers);
            _btnSil.ZeminHover = Tema.KritikKoyu;
            _btnSil.Click += (g, e) => Sil();

            _alt.Controls.Add(_btnDuzenle);
            _alt.Controls.Add(_btnCikar);
            _alt.Controls.Add(_btnSil);
            _alt.Resize += (g, e) => AltYerlestir();

            Controls.Add(_alt);
            AltYerlestir();
        }

        private Dugme AltDugme(string metin, int genislik, Color zemin, Color yazi)
        {
            var d = new Dugme();
            d.Text = metin;
            d.Size = new Size(genislik, DugmeYuksekligi);
            d.Zemin = zemin;
            d.ZeminHover = Tema.Koyulastir(zemin, 0.07f);
            d.Yazi = yazi;
            d.DisZemin = Tema.Kutu;
            d.Enabled = false;
            return d;
        }

        private void AltYerlestir()
        {
            if (_alt == null || _btnSil == null) return;
            int y = (AltYukseklik - DugmeYuksekligi) / 2;
            int sag = _alt.ClientSize.Width - Kenar;

            _btnSil.Location = new Point(sag - _btnSil.Width, y);
            _btnCikar.Location = new Point(_btnSil.Left - 8 - _btnCikar.Width, y);
            _btnDuzenle.Location = new Point(_btnCikar.Left - 8 - _btnDuzenle.Width, y);
            _alt.CipSiniri = _btnDuzenle.Left - 12;
        }

        // ---------- Sag tik menusu ----------

        private void MenuKur()
        {
            _menu = new ContextMenuStrip();
            _menu.Font = Tema.FontGovde;
            _menu.BackColor = Tema.Kutu;
            _menu.ForeColor = Tema.Metin;
            _menu.ShowImageMargin = false;
            _menu.Renderer = new ToolStripProfessionalRenderer(new MenuRenkleri());

            var duzenle = new ToolStripMenuItem("Düzenle");
            duzenle.Click += (g, e) => Duzenle();

            var cikar = new ToolStripMenuItem("Arşivden Çıkar");
            cikar.Click += (g, e) => ArsivdenCikar();

            var sil = new ToolStripMenuItem("Sil");
            sil.ForeColor = Tema.KritikKoyu;
            sil.Click += (g, e) => Sil();

            _menu.Items.Add(duzenle);
            _menu.Items.Add(cikar);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(sil);
            _menu.Opening += (g, e) => { if (SeciliKayit() == null) e.Cancel = true; };
        }

        // ==================================================================
        // Filtre olaylari
        // ==================================================================

        private void FiltreDegisti(object gonderen, EventArgs e)
        {
            if (_yukleniyor) return;
            Tazele();
        }

        private void TarihDegisti(object gonderen, EventArgs e)
        {
            if (_yukleniyor) return;
            _tumZaman = false;
            _hizliSecim = -1;
            HizliGorunum();
            Tazele();
        }

        private void AramaDegisti(object gonderen, EventArgs e)
        {
            if (_yukleniyor || _aramaZamanlayici == null) return;
            _aramaZamanlayici.Stop();
            _aramaZamanlayici.Start();
        }

        private void AramaZamaniDoldu(object gonderen, EventArgs e)
        {
            _aramaZamanlayici.Stop();
            Tazele();
        }

        private void HizliTiklandi(object gonderen, EventArgs e)
        {
            var d = gonderen as Button;
            if (d == null || !(d.Tag is int)) return;
            HizliUygula((int)d.Tag, true);
        }

        /// <summary>Hizli aralik dugmelerinin tarih araligini uygular.</summary>
        private void HizliUygula(int secim, bool tazele)
        {
            DateTime bugun = DateTime.Today;
            DateTime bas, bit;

            switch (secim)
            {
                case 1:
                    bas = bugun.AddMonths(-3);
                    bit = bugun;
                    _tumZaman = false;
                    break;
                case 2:
                    bas = new DateTime(bugun.Year, 1, 1);
                    bit = new DateTime(bugun.Year, 12, 31);
                    _tumZaman = false;
                    break;
                case 3:
                    bas = new DateTime(2000, 1, 1);
                    bit = bugun.AddYears(1);
                    _tumZaman = true;
                    break;
                default:
                    secim = 0;
                    bas = new DateTime(bugun.Year, bugun.Month, 1);
                    bit = bas.AddMonths(1).AddDays(-1);
                    _tumZaman = false;
                    break;
            }

            _hizliSecim = secim;

            bool eski = _yukleniyor;
            _yukleniyor = true;
            try
            {
                if (bas < _dtBas.MinDate) bas = _dtBas.MinDate;
                if (bit > _dtBit.MaxDate) bit = _dtBit.MaxDate;
                _dtBas.Value = bas;
                _dtBit.Value = bit;
            }
            catch (Exception ex) { Veritabani.Hata("ArsivFormu.HizliUygula", ex); }
            finally { _yukleniyor = eski; }

            HizliGorunum();
            if (tazele) Tazele();
        }

        private void HizliGorunum()
        {
            if (_hizliDugmeler == null) return;
            for (int i = 0; i < _hizliDugmeler.Length; i++)
            {
                bool secili = i == _hizliSecim;
                _hizliDugmeler[i].BackColor = secili ? Tema.MarkaSiyah : Tema.PanelZemin;
                _hizliDugmeler[i].ForeColor = secili ? Tema.MetinTers : Tema.Metin;
                _hizliDugmeler[i].FlatAppearance.MouseOverBackColor =
                    secili ? Tema.MarkaSiyah2 : Tema.KutuHover;
            }
        }

        // ==================================================================
        // Veri
        // ==================================================================

        private void FiltreyiTopla()
        {
            _filtre.TarihAlani = _cmbTarihAlani.SelectedIndex == 1 ? "Vade" : "Odeme";

            if (_tumZaman)
            {
                _filtre.Baslangic = null;
                _filtre.Bitis = null;
            }
            else
            {
                DateTime bas = _dtBas.Value.Date;
                DateTime bit = _dtBit.Value.Date;
                if (bas > bit) { DateTime g = bas; bas = bit; bit = g; }
                _filtre.Baslangic = bas;
                _filtre.Bitis = bit;
            }

            int t = _cmbTur.SelectedIndex;
            _filtre.Tip = t <= 0 || t > KayitTipleri.Hepsi.Length ? null : KayitTipleri.Hepsi[t - 1];

            string metin = _arama.Kutu.Text;
            _filtre.AramaMetni = string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();
        }

        /// <summary>Filtreyi okur, listeyi yeniden sorgular ve tabloyu doldurur.</summary>
        private void Tazele()
        {
            if (_tablo == null || _alt == null || _arama == null) return;

            try
            {
                var secili = SeciliKayit();
                if (secili != null) _sonSeciliId = secili.Id;

                FiltreyiTopla();
                _liste = Veritabani.ArsiviGetir(_filtre) ?? new List<Kayit>();
                Ozet ozet = Veritabani.ArsivOzeti(_filtre) ?? new Ozet();

                bool bosMu = _liste.Count == 0;
                _tablo.Visible = !bosMu;
                _lblBos.Visible = bosMu;

                BasliklariTazele();
                SatirlariDoldur();

                _alt.SayiMetni = _liste.Count.ToString("#,##0", Tema.Tr);
                _alt.ToplamMetni = Tema.ParaBicimle(ozet.ToplamTutar);
                _alt.Invalidate();

                SecimGuncelle();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("ArsivFormu.Tazele", ex);
                MessageBox.Show(this,
                    "Arşiv listesi getirilemedi. Lütfen programı kapatıp yeniden açmayı deneyin.",
                    "Arşiv", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BasliklariTazele()
        {
            for (int i = 0; i < _tablo.Columns.Count && i < SutunBasliklari.Length; i++)
            {
                string ok = string.Empty;
                if (SutunSiralari[i] != null && SutunSiralari[i] == _filtre.SiralamaSutunu)
                    ok = _filtre.Artan ? "  ▲" : "  ▼";
                _tablo.Columns[i].HeaderText = SutunBasliklari[i] + ok;
            }
        }

        private void SatirlariDoldur()
        {
            _tablo.SuspendLayout();
            try
            {
                _tablo.Rows.Clear();

                for (int i = 0; i < _liste.Count; i++)
                {
                    var k = _liste[i];
                    int satir = _tablo.Rows.Add(
                        k.TarihMetni,
                        k.OdemeTarihiMetni,
                        k.TipEtiketi,
                        k.Ad,
                        k.FinansalMi ? k.TutarMetni : "—",
                        k.KapanisPerformansi,
                        k.DurumEtiketi);
                    _tablo.Rows[satir].Tag = k;
                }

                // Onceki secimi geri getirmeye calis.
                if (_sonSeciliId > 0)
                {
                    for (int i = 0; i < _tablo.Rows.Count; i++)
                    {
                        var k = _tablo.Rows[i].Tag as Kayit;
                        if (k == null || k.Id != _sonSeciliId) continue;
                        _tablo.CurrentCell = _tablo.Rows[i].Cells[0];
                        break;
                    }
                }
            }
            catch (Exception ex) { Veritabani.Hata("ArsivFormu.SatirlariDoldur", ex); }
            finally { _tablo.ResumeLayout(); }
        }

        private Kayit SeciliKayit()
        {
            try
            {
                if (_tablo == null) return null;
                if (_tablo.SelectedRows.Count > 0) return _tablo.SelectedRows[0].Tag as Kayit;
                return _tablo.CurrentRow == null ? null : _tablo.CurrentRow.Tag as Kayit;
            }
            catch { return null; }
        }

        private void SecimGuncelle()
        {
            if (_alt == null || _btnDuzenle == null || _btnCikar == null || _btnSil == null) return;

            var k = SeciliKayit();
            bool varMi = k != null;

            _btnDuzenle.Enabled = varMi;
            _btnCikar.Enabled = varMi;
            _btnSil.Enabled = varMi;

            if (k != null) _sonSeciliId = k.Id;
            _alt.SeciliMetni = k == null ? "—" : (k.FinansalMi ? Tema.ParaBicimle(k.Tutar) : "Not");
            _alt.Invalidate();
        }

        // ==================================================================
        // Tablo olaylari
        // ==================================================================

        private void HucreBicimlendir(object gonderen, DataGridViewCellFormattingEventArgs e)
        {
            try
            {
                if (e.ColumnIndex == SKapanis)
                {
                    string s = Convert.ToString(e.Value);
                    if (!string.IsNullOrEmpty(s) && s.IndexOf("gün geç", StringComparison.Ordinal) >= 0)
                        e.CellStyle.ForeColor = Tema.KritikKoyu;
                    else if (!string.IsNullOrEmpty(s) && s.IndexOf("erken", StringComparison.Ordinal) >= 0)
                        e.CellStyle.ForeColor = Tema.Tamam;
                    else if (s == "Gününde")
                        e.CellStyle.ForeColor = Tema.MetinSoluk;
                    else
                        e.CellStyle.ForeColor = Tema.MetinCokSoluk;
                }
                else if (e.ColumnIndex == SDurum)
                {
                    e.CellStyle.ForeColor = Tema.Tamam;
                }
                else if (e.ColumnIndex == STur)
                {
                    e.CellStyle.ForeColor = Tema.MetinSoluk;
                }
            }
            catch { /* bicimlendirme hatasi kullaniciyi ilgilendirmez */ }
        }

        private void BaslikTiklandi(object gonderen, DataGridViewCellMouseEventArgs e)
        {
            if (e.ColumnIndex < 0 || e.ColumnIndex >= SutunSiralari.Length) return;
            string anahtar = SutunSiralari[e.ColumnIndex];
            if (anahtar == null) return;

            if (_filtre.SiralamaSutunu == anahtar)
                _filtre.Artan = !_filtre.Artan;
            else
            {
                _filtre.SiralamaSutunu = anahtar;
                _filtre.Artan = anahtar == "Baslik" || anahtar == "Tip";
            }

            Tazele();
        }

        private void SatirCiftTiklandi(object gonderen, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            Duzenle();
        }

        private void SatirFareIndi(object gonderen, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            try
            {
                // Sag tiklanan satir once secilir ki menu dogru kayda islesin.
                _tablo.CurrentCell = _tablo.Rows[e.RowIndex].Cells[0];
            }
            catch { /* secim yapilamadiysa menu bos kayitla acilmaz */ }
        }

        // ==================================================================
        // Eylemler
        // ==================================================================

        private void Duzenle()
        {
            var k = SeciliKayit();
            if (k == null) return;

            try
            {
                using (var pencere = new VeriGirisFormu(k))
                {
                    if (pencere.ShowDialog(this) != DialogResult.OK) return;
                    DegisiklikYapildi = true;
                    Tazele();
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("ArsivFormu.Duzenle", ex);
                MessageBox.Show(this, "Kayıt penceresi açılamadı.", "Arşiv",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ArsivdenCikar()
        {
            var k = SeciliKayit();
            if (k == null) return;

            var cevap = MessageBox.Show(this,
                "Bu kayıt tekrar bekleyen listesine dönecek ve takvimde yeniden görünecek.\n\n" +
                Ozetle(k) + "\n\nDevam edilsin mi?",
                "Arşivden çıkar", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);
            if (cevap != DialogResult.Yes) return;

            try
            {
                if (!Veritabani.ArsivdenCikar(k.Id))
                {
                    MessageBox.Show(this, "Kayıt arşivden çıkarılamadı. Lütfen tekrar deneyin.",
                        "Arşiv", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                BildirimMotoru.Olay("Arşivden çıkarıldı", Ozetle(k),
                    BildirimOnemi.Bilgi, k.Id, BildirimTuru.Arsiv);

                DegisiklikYapildi = true;
                _sonSeciliId = 0;
                Tazele();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("ArsivFormu.ArsivdenCikar", ex);
                MessageBox.Show(this, "Kayıt arşivden çıkarılamadı.", "Arşiv",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void Sil()
        {
            var k = SeciliKayit();
            if (k == null) return;

            var cevap = MessageBox.Show(this,
                "Bu kayıt kalıcı olarak silinecek. Bu işlem geri alınamaz.\n\n" +
                Ozetle(k) + "\n\nSilinsin mi?",
                "Kaydı sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (cevap != DialogResult.Yes) return;

            try
            {
                string ozet = Ozetle(k);
                if (!Veritabani.Sil(k.Id))
                {
                    MessageBox.Show(this, "Kayıt silinemedi. Lütfen tekrar deneyin.",
                        "Arşiv", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                BildirimMotoru.KayitSilindi(k.Id);
                BildirimMotoru.Olay("Kayıt silindi", ozet, BildirimOnemi.Uyari);

                DegisiklikYapildi = true;
                _sonSeciliId = 0;
                Tazele();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("ArsivFormu.Sil", ex);
                MessageBox.Show(this, "Kayıt silinemedi.", "Arşiv",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static string Ozetle(Kayit k)
        {
            if (k == null) return string.Empty;
            string s = k.TipEtiketi + " · " + k.Ad;
            if (k.FinansalMi) s += " · " + Tema.ParaBicimle(k.Tutar);
            return s + " · " + k.TarihMetni;
        }

        private void DisaAktar()
        {
            if (_liste == null || _liste.Count == 0)
            {
                MessageBox.Show(this, "Aktarılacak kayıt yok. Önce filtreyi genişletin.",
                    "Excel'e aktar", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string yol = null;
            try
            {
                using (var kaydet = new SaveFileDialog())
                {
                    kaydet.Title = "Arşivi Excel'e aktar";
                    kaydet.Filter = "CSV dosyası (*.csv)|*.csv";
                    kaydet.FileName = "Acme-Arsiv-" + DateTime.Now.ToString("yyyyMMdd") + ".csv";
                    kaydet.AddExtension = true;
                    kaydet.OverwritePrompt = true;
                    try { kaydet.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); }
                    catch { /* masaustu bulunamadiysa varsayilan klasor kullanilir */ }

                    if (kaydet.ShowDialog(this) != DialogResult.OK) return;
                    yol = kaydet.FileName;
                }

                if (!Veritabani.CsvyeAktar(_liste, yol))
                {
                    MessageBox.Show(this,
                        "Dosya yazılamadı. Aynı isimli dosya açıksa kapatıp tekrar deneyin.",
                        "Excel'e aktar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("ArsivFormu.DisaAktar", ex);
                MessageBox.Show(this, "Dosya oluşturulamadı. Lütfen tekrar deneyin.",
                    "Excel'e aktar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var cevap = MessageBox.Show(this,
                _liste.Count + " kayıt dosyaya yazıldı.\n\n" + yol + "\n\nDosyayı açmak ister misiniz?",
                "Aktarma tamamlandı", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (cevap != DialogResult.Yes) return;

            try
            {
                Process.Start(new ProcessStartInfo(yol) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Veritabani.Hata("ArsivFormu.DosyaAc", ex);
                MessageBox.Show(this, "Dosya açılamadı. Dosyayı kaydedildiği klasörden açabilirsiniz.",
                    "Excel'e aktar", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        // ==================================================================
        // Kisayollar
        // ==================================================================

        protected override bool ProcessCmdKey(ref Message m, Keys keyData)
        {
            try
            {
                if (keyData == Keys.Escape) { Close(); return true; }
                if (keyData == Keys.F5) { Tazele(); return true; }
                if (keyData == (Keys.Control | Keys.E)) { DisaAktar(); return true; }

                bool aramada = _arama != null && _arama.Kutu.Focused;

                if (keyData == Keys.Delete && !aramada && SeciliKayit() != null) { Sil(); return true; }

                if (keyData == Keys.Enter)
                {
                    if (aramada)
                    {
                        if (_aramaZamanlayici != null) _aramaZamanlayici.Stop();
                        Tazele();
                        return true;
                    }
                    if (_tablo != null && _tablo.Focused && SeciliKayit() != null) { Duzenle(); return true; }
                }
            }
            catch (Exception ex) { Veritabani.Hata("ArsivFormu.ProcessCmdKey", ex); }

            return base.ProcessCmdKey(ref m, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_aramaZamanlayici != null)
                {
                    _aramaZamanlayici.Stop();
                    _aramaZamanlayici.Tick -= AramaZamaniDoldu;
                    _aramaZamanlayici.Dispose();
                    _aramaZamanlayici = null;
                }
                if (_menu != null) { _menu.Dispose(); _menu = null; }
            }
            base.Dispose(disposing);
        }

        // ==================================================================
        // Ic kontroller
        // ==================================================================

        /// <summary>Ust marka seridi: dikey degrade + altta turuncu cizgi.</summary>
        private sealed class BaslikSeridi : Control
        {
            public BaslikSeridi()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Tema.MarkaSiyah;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    Tema.CizimKalitesi(g);

                    var alan = new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height));
                    using (var f = new LinearGradientBrush(alan, Tema.MarkaSiyah, Tema.MarkaSiyah2,
                                                           LinearGradientMode.Vertical))
                        g.FillRectangle(f, alan);

                    using (var f = new SolidBrush(Tema.MarkaTuruncu))
                        g.FillRectangle(f, 0, Height - 2, Width, 2);

                    using (var f = new SolidBrush(Tema.MetinTers))
                        g.DrawString("ARŞİV", Tema.FontBaslik, f,
                                     new RectangleF(24, 12, Math.Max(10, Width - 340), 26), Tema.SolOrta);

                    using (var f = new SolidBrush(Tema.Saydam(Tema.MetinTers, 170)))
                        g.DrawString("Ödenmiş ve tamamlanmış kayıtların tam dökümü", Tema.FontKucuk, f,
                                     new RectangleF(24, 38, Math.Max(10, Width - 340), 20), Tema.SolOrta);
                }
                catch { /* cizim hatasi sessiz gecilir */ }
            }
        }

        /// <summary>Altinda ince ayirici cizgi olan duz serit.</summary>
        private sealed class CizgiliSerit : Panel
        {
            public CizgiliSerit()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Tema.Kutu;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    using (var f = new SolidBrush(BackColor))
                        g.FillRectangle(f, ClientRectangle);
                    using (var f = new SolidBrush(Tema.Cizgi))
                        g.FillRectangle(f, 0, Height - 1, Width, 1);
                }
                catch { }
            }
        }

        /// <summary>Tabloyu tasiyan kart zemini.</summary>
        private sealed class IcerikPaneli : Panel
        {
            public IcerikPaneli()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Tema.ArkaPlan;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    Tema.CizimKalitesi(g);

                    using (var f = new SolidBrush(BackColor))
                        g.FillRectangle(f, ClientRectangle);

                    var kart = new RectangleF(15, 11, Math.Max(2, Width - 30), Math.Max(2, Height - 22));
                    Tema.KartCiz(g, kart, 10f, Tema.Kutu, 4, 26);
                    Tema.YuvarlatilmisCerceve(g, kart, 10f, Tema.Cizgi, 1f);
                }
                catch { }
            }
        }

        /// <summary>Alt ozet seridi: sol tarafta cipler, sagda eylem dugmeleri.</summary>
        private sealed class OzetSeridi : Control
        {
            private string _sayi = "0";
            private string _toplam = "0,00 ₺";
            private string _secili = "—";

            public OzetSeridi()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Tema.Kutu;
                CipSiniri = 600;
            }

            /// <summary>Ciplerin tasmamasi gereken sag sinir (dugmelerin sol kenari).</summary>
            public int CipSiniri { get; set; }

            public string SayiMetni
            {
                get { return _sayi; }
                set { _sayi = value ?? "0"; }
            }

            public string ToplamMetni
            {
                get { return _toplam; }
                set { _toplam = value ?? string.Empty; }
            }

            public string SeciliMetni
            {
                get { return _secili; }
                set { _secili = string.IsNullOrEmpty(value) ? "—" : value; }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    Tema.CizimKalitesi(g);

                    using (var f = new SolidBrush(BackColor))
                        g.FillRectangle(f, ClientRectangle);
                    using (var f = new SolidBrush(Tema.Cizgi))
                        g.FillRectangle(f, 0, 0, Width, 1);

                    float h = 32f;
                    float y = (Height - h) / 2f;
                    float x = 16f;
                    float sinir = CipSiniri <= 0 ? Width - 16f : CipSiniri;

                    x = Cip(g, x, y, h, sinir, Tema.Bilgi, "Kayıt sayısı:", _sayi);
                    x = Cip(g, x, y, h, sinir, Tema.Tamam, "Toplam tutar:", _toplam);
                    Cip(g, x, y, h, sinir, Tema.MarkaTuruncu, "Seçili:", _secili);
                }
                catch { }
            }

            private static float Cip(Graphics g, float x, float y, float h, float sinir,
                                     Color nokta, string etiket, string deger)
            {
                if (string.IsNullOrEmpty(deger)) deger = "—";

                SizeF eOlcu = g.MeasureString(etiket, Tema.FontKucuk);
                SizeF dOlcu = g.MeasureString(deger, Tema.FontGovdeKalin);
                float gen = 14f + 8f + 8f + eOlcu.Width + 4f + dOlcu.Width + 14f;
                if (x + gen > sinir) return x;

                var alan = new RectangleF(x, y, gen, h);
                Tema.YuvarlatilmisDoldur(g, alan, 10f, Tema.PanelZemin);

                using (var f = new SolidBrush(nokta))
                    g.FillEllipse(f, x + 14f, y + h / 2f - 4f, 8f, 8f);

                float mx = x + 14f + 8f + 8f;
                using (var f = new SolidBrush(Tema.MetinSoluk))
                    g.DrawString(etiket, Tema.FontKucuk, f,
                                 new RectangleF(mx, y, eOlcu.Width + 2f, h), Tema.SolOrta);

                mx += eOlcu.Width + 4f;
                using (var f = new SolidBrush(Tema.Metin))
                    g.DrawString(deger, Tema.FontGovdeKalin, f,
                                 new RectangleF(mx, y, dOlcu.Width + 2f, h), Tema.SolOrta);

                return x + gen + 8f;
            }
        }

        /// <summary>Yuvarlak koseli, yumusak gecisli ozel dugme.</summary>
        private sealed class Dugme : Control
        {
            private readonly System.Windows.Forms.Timer _zamanlayici;
            private float _oran;
            private float _hedef;
            private bool _basili;

            public Color Zemin = Tema.PanelZemin;
            public Color ZeminHover = Tema.KutuHover;
            public Color Yazi = Tema.Metin;
            public Color Kenar = Color.Empty;
            public Color DisZemin = Tema.Kutu;
            public float Yaricap = 6f;
            public Font Yazitipi = Tema.FontGovdeKalin;

            public Dugme()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                TabStop = false;
                Cursor = Cursors.Hand;

                _zamanlayici = new System.Windows.Forms.Timer();
                _zamanlayici.Interval = 15;
                _zamanlayici.Tick += Adim;
            }

            private void Hedefle(float hedef)
            {
                _hedef = hedef;
                if (Math.Abs(_oran - _hedef) < 0.01f)
                {
                    _oran = _hedef;
                    _zamanlayici.Stop();
                    Invalidate();
                    return;
                }
                _zamanlayici.Start();
            }

            private void Adim(object gonderen, EventArgs e)
            {
                float fark = _hedef - _oran;
                if (Math.Abs(fark) <= 0.06f)
                {
                    _oran = _hedef;
                    _zamanlayici.Stop();        // hedefe varinca zamanlayici durur
                }
                else
                {
                    _oran += Math.Sign(fark) * 0.14f;
                }
                Invalidate();
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                if (Enabled) Hedefle(1f);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _basili = false;
                Hedefle(0f);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                _basili = true;
                Invalidate();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                _basili = false;
                Invalidate();
            }

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                Invalidate();
            }

            protected override void OnEnabledChanged(EventArgs e)
            {
                base.OnEnabledChanged(e);
                if (!Enabled)
                {
                    _basili = false;
                    _oran = 0f;
                    _hedef = 0f;
                    _zamanlayici.Stop();
                }
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    Tema.CizimKalitesi(g);

                    using (var f = new SolidBrush(DisZemin))
                        g.FillRectangle(f, ClientRectangle);

                    var alan = new RectangleF(0, 0, Math.Max(1, Width), Math.Max(1, Height));

                    Color zemin;
                    Color yazi;
                    if (Enabled)
                    {
                        zemin = Tema.Karistir(Zemin, ZeminHover, Tema.Yumusat(_oran));
                        if (_basili) zemin = Tema.Koyulastir(zemin, 0.10f);
                        yazi = Yazi;
                    }
                    else
                    {
                        zemin = Tema.Karistir(DisZemin, Zemin, 0.45f);
                        yazi = Tema.Karistir(DisZemin, Yazi, 0.40f);
                    }

                    if (zemin.A > 0) Tema.YuvarlatilmisDoldur(g, alan, Yaricap, zemin);
                    if (Kenar != Color.Empty && Kenar.A > 0)
                        Tema.YuvarlatilmisCerceve(g, alan, Yaricap,
                            Enabled ? Kenar : Tema.Saydam(Kenar, Kenar.A / 2), 1f);

                    using (var f = new SolidBrush(yazi))
                        g.DrawString(Text, Yazitipi ?? Tema.FontGovdeKalin, f, alan, Tema.OrtaOrta);
                }
                catch { }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _zamanlayici != null)
                {
                    _zamanlayici.Stop();
                    _zamanlayici.Tick -= Adim;
                    _zamanlayici.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        /// <summary>Buyutec simgeli, yuvarlak koseli arama kutusu.</summary>
        private sealed class AramaKutusu : Panel
        {
            public TextBox Kutu { get; private set; }

            public AramaKutusu()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Tema.Kutu;

                Kutu = new TextBox();
                Kutu.BorderStyle = BorderStyle.None;
                Kutu.Font = Tema.FontGovde;
                Kutu.BackColor = Tema.PanelZemin;
                Kutu.ForeColor = Tema.Metin;
                Kutu.PlaceholderText = "Açıklamada ara…";
                Controls.Add(Kutu);
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                if (Kutu == null) return;
                int sol = 32;
                int gen = Math.Max(20, Width - sol - 10);
                Kutu.SetBounds(sol, Math.Max(0, (Height - Kutu.Height) / 2), gen, Kutu.Height);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    Tema.CizimKalitesi(g);

                    using (var f = new SolidBrush(BackColor))
                        g.FillRectangle(f, ClientRectangle);

                    var alan = new RectangleF(0, 0, Math.Max(1, Width), Math.Max(1, Height));
                    Tema.YuvarlatilmisDoldur(g, alan, 6f, Tema.PanelZemin);
                    Tema.YuvarlatilmisCerceve(g, alan, 6f, Tema.Cizgi, 1f);

                    float x = 12f;
                    float y = Height / 2f - 5f;
                    using (var kalem = new Pen(Tema.MetinCokSoluk, 1.6f))
                    {
                        g.DrawEllipse(kalem, x, y, 8.5f, 8.5f);
                        g.DrawLine(kalem, x + 7.8f, y + 7.8f, x + 11.5f, y + 11.5f);
                    }
                }
                catch { }
            }
        }

        /// <summary>Sag tik menusunun marka renkleri.</summary>
        private sealed class MenuRenkleri : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Tema.Kutu; } }
            public override Color MenuBorder { get { return Tema.Cizgi; } }
            public override Color MenuItemBorder { get { return Tema.MarkaTuruncu; } }
            public override Color MenuItemSelected { get { return Tema.Saydam(Tema.MarkaTuruncu, 46); } }
            public override Color MenuItemSelectedGradientBegin { get { return Tema.Saydam(Tema.MarkaTuruncu, 46); } }
            public override Color MenuItemSelectedGradientEnd { get { return Tema.Saydam(Tema.MarkaTuruncu, 46); } }
            public override Color ImageMarginGradientBegin { get { return Tema.Kutu; } }
            public override Color ImageMarginGradientMiddle { get { return Tema.Kutu; } }
            public override Color ImageMarginGradientEnd { get { return Tema.Kutu; } }
            public override Color SeparatorDark { get { return Tema.Cizgi; } }
            public override Color SeparatorLight { get { return Tema.Cizgi; } }
        }
    }
}
