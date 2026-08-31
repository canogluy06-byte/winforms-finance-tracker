using System;
using System.Drawing;
using System.Windows.Forms;
using FinansTakip.Core;

namespace FinansTakip.Forms
{
    /// <summary>
    /// Tek kayit girme / duzenleme penceresi.
    /// Bilgisayar kullanmayi bilmeyen kullanici icin sade tutulmustur:
    /// tur secimi acilir liste degil, dort buyuk dugmedir.
    /// Dogrulama uyarilari MessageBox ile degil, formun altindaki
    /// kendiliginden solan serit ile bildirilir.
    /// </summary>
    public sealed class VeriGirisFormu : Form
    {
        // ---------- Yatay yerlesim ----------
        private const int Sol = 28;
        private const int Gen = 404;
        private const int SeritYuksekligi = 64;
        private const int AltBarYuksekligi = 68;
        private const int TurGenisligi = 98;
        private const int TurYuksekligi = 62;
        private const int TurAraligi = 4;

        // ---------- Dikey yerlesim ----------
        // Onay kutusu degistiginde HICBIR kontrol kaymaz; odeme alaninin yeri bastan ayrilmistir.
        private const int YSoru = 76;
        private const int YTur = 96;

        private const int YEtiketTarih = 170;
        private const int YKutuTarih = 190;
        private const int HKutuTarih = 38;

        private const int YEtiketAciklama = 240;
        private const int YKutuAciklama = 260;
        private const int HKutuAciklama = 40;

        private const int YEtiketTutar = 312;
        private const int YKutuTutar = 332;
        private const int HKutuTutar = 42;

        private const int YOnay = 386;
        private const int HOnay = 24;                 // onay kutusu icin ayrilan en az yukseklik

        // Odeme alani onay kutusu isaretlenince belirir, ama yeri bastan ayrilir ki
        // form yuksekligi degismesin. Ayrilan yer gercek ihtiyac kadardir:
        // etiket 18 + bosluk 6 + secici 32 + bosluk 10 + arsiv satiri 22 = 88 px.
        private const int OnayAltBoslugu = 8;
        private const int HEtiketOdeme = 18;
        private const int OdemeEtiketBoslugu = 6;
        private const int HKutuOdeme = 32;
        private const int OdemeAltBoslugu = 10;
        private const int HArsivBilgi = 22;

        // Uyari seridi alt barin hemen ustunde durur; gorunmezken de yer kaplar,
        // boylece serit belirdiginde hicbir kontrol kaymaz.
        private const int UyariUstBoslugu = 6;
        private const int HUyari = 30;
        private const int UyariAltBoslugu = 4;

        private const int FormGenisligi = 460;

        // ---------- Metinler ----------
        private const string OnayFinansal = "Bu ödeme yapıldı / tahsil edildi";
        private const string OnayNot = "Bu hatırlatma tamamlandı";
        private const string OdemeEtiketi = "Ödendiği / tamamlandığı tarih";
        private const string ArsivUyarisi = "Bu kayıt kaydedildiğinde Arşiv'e taşınacak ve takvimden kalkacak.";

        // ---------- Durum ----------
        private readonly Kayit _orijinal;          // duzenleme modunda dolu, yeni kayitta null
        private readonly bool _duzenleme;
        private readonly DateTime _tarih;
        private string _seciliTur = KayitTipleri.Cek;

        // ---------- Kontroller ----------
        private CizimPaneli _serit;
        private CizimPaneli _altBar;
        private Label _lblSoru;
        private TurDugmesi[] _turDugmeleri;
        private Label _lblTarih;
        private GirisKutusu _kutuTarih;
        private DateTimePicker _dtTarih;
        private Label _lblAciklama;
        private GirisKutusu _kutuAciklama;
        private TextBox _txtAciklama;
        private Label _lblTutar;
        private GirisKutusu _kutuTutar;
        private NumericUpDown _numTutar;
        private CheckBox _chkDurum;
        private Label _lblOdeme;
        private GirisKutusu _kutuOdeme;
        private DateTimePicker _dtOdeme;
        private BilgiSatiri _arsivBilgi;
        private UyariSeridi _uyari;
        private Button _btnKaydet;
        private Button _btnVazgec;
        private Button _btnSil;

        // ---------- Sozlesme ----------

        /// <summary>Kullanici kaydi sildiyse true.</summary>
        public bool Silindi { get; private set; }

        /// <summary>Kaydedilen (ya da silinen) kaydin son hali. Islem yapilmadiysa null.</summary>
        public Kayit SonKayit { get; private set; }

        /// <summary>Yeni kayit modu.</summary>
        public VeriGirisFormu(DateTime tarih)
        {
            _tarih = tarih.Date;
            _orijinal = null;
            _duzenleme = false;
            Kur();
            YeniIcinDoldur();
        }

        /// <summary>Duzenleme modu.</summary>
        public VeriGirisFormu(Kayit mevcut)
        {
            if (mevcut == null)
            {
                _tarih = DateTime.Today;
                _orijinal = null;
                _duzenleme = false;
                Kur();
                YeniIcinDoldur();
                return;
            }

            _orijinal = mevcut.Kopyala();
            _tarih = _orijinal.Tarih.Date;
            _duzenleme = true;
            Kur();
            MevcuttanDoldur();
        }

        // ------------------------------------------------------------------
        // Arayuz kurulumu
        // ------------------------------------------------------------------

        private void Kur()
        {
            SuspendLayout();

            // Yerlesim tamamen sabit piksel oldugu icin, DPI %125 / %150 gibi degerlerde
            // yalnizca punto tabanli yazi tipleri buyurdu ve metinler kutulara sigmiyordu.
            // AutoScaleMode.Dpi tum cocuk kontrollerin Bounds'unu DeviceDpi / 96 orani ile
            // buyutur; 96 dpi'da carpan 1'dir, yani normal ekranda hicbir sey degismez.
            // (AutoScaleDimensions once yazilmalidir: mod Inherit'ten degistiginde korunur.)
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            Text = _duzenleme ? "Kaydı Düzenle" : "Yeni Kayıt";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Tema.ArkaPlan;
            Font = Tema.FontGovde;
            KeyPreview = true;
            if (Varliklar.Ikon != null) Icon = Varliklar.Ikon;

            IcerikKur();

            // Yukseklik sabit sayi degildir: son kontrolun (uyari seridi alani) altina
            // dip boslugu ve alt bar eklenerek hesaplanir. Onay kutusu isaretli olsun ya da
            // olmasin ayni deger cikar, cunku odeme alaninin yeri bastan ayrilmistir.
            int istenenYukseklik = _uyari.Bottom + UyariAltBoslugu + AltBarYuksekligi;
            ClientSize = new Size(FormGenisligi, istenenYukseklik);

            UstSeritKur();
            AltBarKur();

            AcceptButton = _btnKaydet;
            CancelButton = _btnVazgec;

            Shown += FormGorundu;

            ResumeLayout(false);
        }

        private void UstSeritKur()
        {
            _serit = new CizimPaneli
            {
                Dock = DockStyle.Top,
                Height = SeritYuksekligi,
                BackColor = Tema.MarkaSiyah
            };
            _serit.Paint += SeritCiz;
            Controls.Add(_serit);
        }

        private void SeritCiz(object gonderen, PaintEventArgs e)
        {
            try
            {
                var g = e.Graphics;
                Tema.CizimKalitesi(g);

                // Marka bandi: dikey degrade + altta 2px turuncu cizgi
                var alan = _serit.ClientRectangle;
                if (alan.Width > 0 && alan.Height > 0)
                {
                    using (var degrade = new System.Drawing.Drawing2D.LinearGradientBrush(
                               alan, Tema.MarkaSiyah, Tema.MarkaSiyah2, 90f))
                        g.FillRectangle(degrade, alan);
                }

                string baslik = _duzenleme ? "Kaydı Düzenle" : "Yeni Kayıt";
                var baslikAlani = new RectangleF(Sol, 8f, _serit.Width - Sol * 2, 26f);
                using (var f = new SolidBrush(Tema.MetinTers))
                    g.DrawString(baslik, Tema.FontBaslik, f, baslikAlani, Tema.SolOrta);

                string altYazi = SeciliTarih().ToString("dd MMMM yyyy dddd", Tema.Tr);
                var altAlan = new RectangleF(Sol, 34f, _serit.Width - Sol * 2, 20f);
                using (var f = new SolidBrush(Tema.MarkaTuruncu))
                    g.DrawString(altYazi, Tema.FontKucuk, f, altAlan, Tema.SolOrta);

                using (var cizgi = new SolidBrush(Tema.MarkaTuruncu))
                    g.FillRectangle(cizgi, 0, _serit.Height - 2, _serit.Width, 2);
            }
            catch { /* cizim hatasi kullaniciyi rahatsiz etmemeli */ }
        }

        private void IcerikKur()
        {
            _lblSoru = Etiket("Ne kaydediyorsunuz?", YSoru, Tema.FontKucukKalin, Tema.MetinSoluk);
            Controls.Add(_lblSoru);

            _turDugmeleri = new TurDugmesi[KayitTipleri.Hepsi.Length];
            for (int i = 0; i < KayitTipleri.Hepsi.Length; i++)
            {
                string tur = KayitTipleri.Hepsi[i];
                var d = new TurDugmesi(tur, TurRengi(tur))
                {
                    Location = new Point(Sol + i * (TurGenisligi + TurAraligi), YTur),
                    Size = new Size(TurGenisligi, TurYuksekligi)
                };
                d.Click += TurTiklandi;
                _turDugmeleri[i] = d;
                Controls.Add(d);
            }

            // ----- Vade / tarih -----
            _lblTarih = Etiket("Vade / Tarih", YEtiketTarih, Tema.FontKucukKalin, Tema.MetinSoluk);
            Controls.Add(_lblTarih);

            _dtTarih = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Font = Tema.FontGovde,
                TabIndex = 0
            };
            _dtTarih.ValueChanged += TarihDegisti;

            _kutuTarih = new GirisKutusu(_dtTarih, 24, true)
            {
                Location = new Point(Sol, YKutuTarih),
                Size = new Size(Gen, HKutuTarih),
                TabIndex = 0
            };
            Controls.Add(_kutuTarih);

            // ----- Aciklama -----
            _lblAciklama = Etiket("Açıklama — kimden, kime, ne için", YEtiketAciklama,
                                  Tema.FontKucukKalin, Tema.MetinSoluk);
            Controls.Add(_lblAciklama);

            _txtAciklama = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = Tema.FontGovde,
                BackColor = Tema.Kutu,
                ForeColor = Tema.Metin,
                MaxLength = 200,
                Multiline = true,      // yukseklik ayarlanabilsin diye
                WordWrap = false,      // tek satir gibi davransin
                AcceptsReturn = false, // Enter tusu Kaydet dugmesine gitsin
                ScrollBars = ScrollBars.None,
                TabIndex = 0
            };
            _txtAciklama.TextChanged += GirisDegisti;

            _kutuAciklama = new GirisKutusu(_txtAciklama, 20, false)
            {
                Location = new Point(Sol, YKutuAciklama),
                Size = new Size(Gen, HKutuAciklama),
                TabIndex = 1
            };
            Controls.Add(_kutuAciklama);

            // ----- Tutar -----
            _lblTutar = Etiket("Tutar (₺)", YEtiketTutar, Tema.FontKucukKalin, Tema.MetinSoluk);
            Controls.Add(_lblTutar);

            _numTutar = new NumericUpDown
            {
                AutoSize = false,
                Minimum = 0m,
                Maximum = 999999999m,
                DecimalPlaces = 2,
                ThousandsSeparator = true,
                TextAlign = HorizontalAlignment.Right,
                Font = Tema.FontTutar,
                BorderStyle = BorderStyle.None,
                BackColor = Tema.Kutu,
                ForeColor = Tema.Metin,
                TabIndex = 0
            };
            _numTutar.ValueChanged += GirisDegisti;

            _kutuTutar = new GirisKutusu(_numTutar, 26, false)
            {
                Location = new Point(Sol, YKutuTutar),
                Size = new Size(Gen, HKutuTutar),
                TabIndex = 2
            };
            Controls.Add(_kutuTutar);

            // ----- Durum onayi (her turde gorunur) -----
            // AutoSize acik: metin ture gore degistigi icin genisligi kontrol kendisi
            // belirlesin, sabit genislikte kirpilmasin.
            _chkDurum = new CheckBox
            {
                Location = new Point(Sol, YOnay),
                AutoSize = true,
                Text = OnayFinansal,
                Font = Tema.FontGovde,
                ForeColor = Tema.Metin,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand,
                TabIndex = 3
            };
            _chkDurum.CheckedChanged += OnayDegisti;
            Controls.Add(_chkDurum);

            // ----- Odeme / tamamlanma tarihi (yeri bastan ayrilmistir) -----
            // Kontroller sabit Y degerleri ile degil, bir onceki kontrolun Bottom
            // degerine zincirlenerek yerlestirilir.
            int onayAlt = YOnay + Math.Max(HOnay, _chkDurum.Height);

            _lblOdeme = Etiket(OdemeEtiketi, onayAlt + OnayAltBoslugu, Tema.FontKucukKalin, Tema.MetinSoluk);
            _lblOdeme.Height = HEtiketOdeme;
            _lblOdeme.Visible = false;
            Controls.Add(_lblOdeme);

            _dtOdeme = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Font = Tema.FontGovde,
                TabIndex = 0
            };

            _kutuOdeme = new GirisKutusu(_dtOdeme, 24, true)
            {
                Location = new Point(Sol, _lblOdeme.Bottom + OdemeEtiketBoslugu),
                Size = new Size(Gen, HKutuOdeme),
                TabIndex = 4,
                Visible = false
            };
            Controls.Add(_kutuOdeme);

            // ----- Arsiv bilgi satiri -----
            _arsivBilgi = new BilgiSatiri
            {
                Location = new Point(Sol, _kutuOdeme.Bottom + OdemeAltBoslugu),
                Size = new Size(Gen, HArsivBilgi),
                Text = ArsivUyarisi,
                Visible = false
            };
            Controls.Add(_arsivBilgi);

            // ----- Dogrulama uyari seridi -----
            // Bu alan her zaman ayrilidir; serit gorunmezken de yer kaplar.
            _uyari = new UyariSeridi
            {
                Location = new Point(Sol, _arsivBilgi.Bottom + UyariUstBoslugu),
                Size = new Size(Gen, HUyari)
            };
            Controls.Add(_uyari);
        }

        private void AltBarKur()
        {
            _altBar = new CizimPaneli
            {
                Dock = DockStyle.Bottom,
                Height = AltBarYuksekligi,
                BackColor = Tema.PanelZemin,
                TabIndex = 5
            };
            _altBar.Paint += AltBarCiz;

            int y = (AltBarYuksekligi - 40) / 2;

            _btnKaydet = Dugme("Kaydet", 132, Tema.MarkaSiyah, Tema.MetinTers, Tema.MarkaSiyah, 0);
            _btnKaydet.Location = new Point(ClientSize.Width - Sol - 132, y);
            _btnKaydet.FlatAppearance.MouseOverBackColor = Tema.MarkaTuruncu;
            _btnKaydet.FlatAppearance.MouseDownBackColor = Tema.MarkaSari;
            _btnKaydet.TabIndex = 0;
            _btnKaydet.MouseEnter += KaydetUzerinde;
            _btnKaydet.MouseLeave += KaydetAyrildi;
            _btnKaydet.Click += KaydetTiklandi;
            _altBar.Controls.Add(_btnKaydet);

            _btnVazgec = Dugme("Vazgeç", 104, Tema.Kutu, Tema.Metin, Tema.Cizgi, 1);
            _btnVazgec.Location = new Point(_btnKaydet.Left - 12 - 104, y);
            _btnVazgec.FlatAppearance.MouseOverBackColor = Tema.KutuHover;
            _btnVazgec.FlatAppearance.MouseDownBackColor = Tema.KutuHover;
            _btnVazgec.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            _btnVazgec.TabIndex = 1;
            _altBar.Controls.Add(_btnVazgec);

            _btnSil = Dugme("Sil", 92, Tema.Kritik, Tema.MetinTers, Tema.Kritik, 0);
            _btnSil.Location = new Point(Sol, y);
            _btnSil.FlatAppearance.MouseOverBackColor = Tema.KritikKoyu;
            _btnSil.FlatAppearance.MouseDownBackColor = Tema.KritikKoyu;
            _btnSil.Visible = _duzenleme;
            _btnSil.TabIndex = 2;
            _btnSil.Click += SilTiklandi;
            _altBar.Controls.Add(_btnSil);

            Controls.Add(_altBar);
        }

        private void KaydetUzerinde(object gonderen, EventArgs e)
        {
            try { if (_btnKaydet != null) _btnKaydet.ForeColor = Tema.MarkaSiyah; }
            catch { /* sessiz */ }
        }

        private void KaydetAyrildi(object gonderen, EventArgs e)
        {
            try { if (_btnKaydet != null) _btnKaydet.ForeColor = Tema.MetinTers; }
            catch { /* sessiz */ }
        }

        private void AltBarCiz(object gonderen, PaintEventArgs e)
        {
            try
            {
                var g = e.Graphics;
                Tema.CizimKalitesi(g);

                using (var zemin = new SolidBrush(Tema.PanelZemin))
                    g.FillRectangle(zemin, _altBar.ClientRectangle);

                using (var kalem = new Pen(Tema.Cizgi, 1f))
                    g.DrawLine(kalem, 0, 0, _altBar.Width, 0);
            }
            catch { /* sessiz */ }
        }

        private static Label Etiket(string metin, int ust, Font yaziTipi, Color renk)
        {
            return new Label
            {
                Text = metin,
                Location = new Point(Sol, ust),
                Size = new Size(Gen, 17),
                Font = yaziTipi,
                ForeColor = renk,
                BackColor = Color.Transparent,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private static Button Dugme(string metin, int genislik, Color zemin, Color yazi, Color kenar, int kenarKalinligi)
        {
            var d = new Button
            {
                Text = metin,
                Size = new Size(genislik, 40),
                FlatStyle = FlatStyle.Flat,
                BackColor = zemin,
                ForeColor = yazi,
                Font = Tema.FontGovdeKalin,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            d.FlatAppearance.BorderSize = kenarKalinligi;
            d.FlatAppearance.BorderColor = kenar;
            return d;
        }

        private static Color TurRengi(string tur)
        {
            switch (tur)
            {
                case KayitTipleri.Cek: return Tema.Bilgi;
                case KayitTipleri.Senet: return Tema.Uyari;
                case KayitTipleri.Odeme: return Tema.Tamam;
                default: return Tema.Notr;
            }
        }

        // ------------------------------------------------------------------
        // Doldurma
        // ------------------------------------------------------------------

        private void YeniIcinDoldur()
        {
            try
            {
                _dtTarih.Value = _tarih;
                _dtOdeme.Value = DateTime.Today;
                TuruSec(KayitTipleri.Cek);
                _txtAciklama.Text = string.Empty;
                _numTutar.Value = 0m;
                _chkDurum.Checked = false;
                OdemeAlaniGuncelle();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.YeniIcinDoldur", ex);
            }
        }

        private void MevcuttanDoldur()
        {
            try
            {
                _dtTarih.Value = _orijinal.Tarih.Date;
                TuruSec(Gecerlitur(_orijinal.Tip));
                _txtAciklama.Text = _orijinal.Baslik ?? string.Empty;

                decimal t = _orijinal.Tutar;
                if (t < _numTutar.Minimum) t = _numTutar.Minimum;
                if (t > _numTutar.Maximum) t = _numTutar.Maximum;
                _numTutar.Value = decimal.Round(t, 2);

                _dtOdeme.Value = OdemeBaslangici(_orijinal);
                _chkDurum.Checked = _orijinal.OdendiMi;
                OdemeAlaniGuncelle();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.MevcuttanDoldur", ex);
                MessageBox.Show(this,
                    "Kayıt bilgileri ekrana getirilirken bir sorun oldu. Lütfen bilgileri kontrol ediniz.",
                    "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>Duzenleme modunda odeme tarihi kutusunun baslangic degeri.</summary>
        private static DateTime OdemeBaslangici(Kayit k)
        {
            if (k != null && k.OdemeTarihi.HasValue)
            {
                DateTime d = k.OdemeTarihi.Value.Date;
                if (d >= new DateTime(1900, 1, 1) && d <= new DateTime(2100, 12, 31)) return d;
            }
            return DateTime.Today;
        }

        private static string Gecerlitur(string tip)
        {
            if (tip == KayitTipleri.Cek || tip == KayitTipleri.Senet ||
                tip == KayitTipleri.Odeme || tip == KayitTipleri.Not) return tip;
            return KayitTipleri.Not;
        }

        private DateTime SeciliTarih()
        {
            return _dtTarih == null ? _tarih : _dtTarih.Value.Date;
        }

        private void TuruSec(string tur)
        {
            _seciliTur = Gecerlitur(tur);
            if (_turDugmeleri != null)
            {
                for (int i = 0; i < _turDugmeleri.Length; i++)
                    _turDugmeleri[i].Secili = _turDugmeleri[i].Tur == _seciliTur;
            }
            AlanGorunurluguGuncelle();
            if (_uyari != null) _uyari.Gizle();
        }

        /// <summary>
        /// Tutar alani yalnizca Not turunde gizlenir.
        /// Durum onayi her turde gorunur, yalnizca metni degisir.
        /// </summary>
        private void AlanGorunurluguGuncelle()
        {
            bool finansal = KayitTipleri.FinansalMi(_seciliTur);

            if (_lblTutar != null) _lblTutar.Visible = finansal;
            if (_kutuTutar != null) _kutuTutar.Visible = finansal;

            if (_chkDurum != null)
            {
                _chkDurum.Visible = true;
                _chkDurum.Text = finansal ? OnayFinansal : OnayNot;
            }

            OdemeAlaniGuncelle();
        }

        /// <summary>Odeme tarihi ve arsiv bilgisi yalnizca onay kutusu isaretliyken gorunur.</summary>
        private void OdemeAlaniGuncelle()
        {
            bool acik = _chkDurum != null && _chkDurum.Checked;
            if (_lblOdeme != null) _lblOdeme.Visible = acik;
            if (_kutuOdeme != null) _kutuOdeme.Visible = acik;
            if (_arsivBilgi != null) _arsivBilgi.Visible = acik;
        }

        // ------------------------------------------------------------------
        // Olaylar
        // ------------------------------------------------------------------

        private void FormGorundu(object gonderen, EventArgs e)
        {
            try
            {
                if (_txtAciklama != null && _txtAciklama.CanFocus)
                {
                    _txtAciklama.Focus();
                    _txtAciklama.SelectionStart = _txtAciklama.TextLength;
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.FormGorundu", ex);
            }
        }

        private void TurTiklandi(object gonderen, EventArgs e)
        {
            try
            {
                var d = gonderen as TurDugmesi;
                if (d == null) return;
                TuruSec(d.Tur);
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.TurTiklandi", ex);
                Uyar("Tür seçimi yapılamadı. Lütfen tekrar deneyiniz.", null);
            }
        }

        private void TarihDegisti(object gonderen, EventArgs e)
        {
            try
            {
                if (_serit != null) _serit.Invalidate();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.TarihDegisti", ex);
            }
        }

        private void OnayDegisti(object gonderen, EventArgs e)
        {
            try
            {
                OdemeAlaniGuncelle();
                if (_uyari != null) _uyari.Gizle();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.OnayDegisti", ex);
            }
        }

        /// <summary>Kullanici duzeltmeye baslayinca uyari seridi kendiliginden kalkar.</summary>
        private void GirisDegisti(object gonderen, EventArgs e)
        {
            try { if (_uyari != null) _uyari.Gizle(); }
            catch { /* sessiz */ }
        }

        private void KaydetTiklandi(object gonderen, EventArgs e)
        {
            try
            {
                if (!Dogrula()) return;

                var k = _orijinal != null ? _orijinal.Kopyala() : new Kayit();
                bool finansal = KayitTipleri.FinansalMi(_seciliTur);
                bool yeni = k.Id <= 0;
                bool oncedenOdendi = _orijinal != null && _orijinal.OdendiMi;
                bool odendi = _chkDurum.Checked;

                k.Tarih = _dtTarih.Value.Date;
                k.Tip = _seciliTur;
                k.Baslik = (_txtAciklama.Text ?? string.Empty).Trim();
                k.Tutar = finansal ? decimal.Round(_numTutar.Value, 2) : 0m;
                k.Durum = odendi ? Durumlar.Odendi : Durumlar.Bekliyor;

                if (odendi)
                {
                    k.OdemeTarihi = _dtOdeme.Value.Date;
                    k.Arsiv = true;
                    k.ArsivTarihi = k.ArsivTarihi ?? DateTime.Now;
                }
                else
                {
                    k.OdemeTarihi = null;
                    k.Arsiv = false;
                    k.ArsivTarihi = null;
                }

                bool basarili = yeni ? Veritabani.Ekle(k) > 0 : Veritabani.Guncelle(k);

                if (!basarili)
                {
                    MessageBox.Show(this,
                        "Kayıt edilemedi." + Environment.NewLine + Environment.NewLine +
                        "Ayrıntı: " + (string.IsNullOrWhiteSpace(Veritabani.SonHata)
                            ? "Bilinmeyen bir sorun oluştu." : Veritabani.SonHata),
                        "Kayıt Edilemedi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                BildirimleriUret(k, yeni, odendi && !oncedenOdendi);

                SonKayit = k;
                DialogResult = System.Windows.Forms.DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.KaydetTiklandi", ex);
                MessageBox.Show(this,
                    "Kayıt edilemedi. Lütfen bilgileri kontrol edip tekrar deneyiniz.",
                    "Kayıt Edilemedi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SilTiklandi(object gonderen, EventArgs e)
        {
            try
            {
                if (_orijinal == null || _orijinal.Id <= 0)
                {
                    Uyar("Bu kayıt henüz kaydedilmediği için silinemez.", null);
                    return;
                }

                var cevap = MessageBox.Show(this,
                    "Bu kaydı silmek istediğinize emin misiniz?" + Environment.NewLine + Environment.NewLine + SilmeOzeti(),
                    "Kaydı Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);

                if (cevap != System.Windows.Forms.DialogResult.Yes) return;

                if (!Veritabani.Sil(_orijinal.Id))
                {
                    MessageBox.Show(this,
                        "Kayıt silinemedi." + Environment.NewLine + Environment.NewLine +
                        "Ayrıntı: " + (string.IsNullOrWhiteSpace(Veritabani.SonHata)
                            ? "Bilinmeyen bir sorun oluştu." : Veritabani.SonHata),
                        "Silinemedi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                SilmeBildirimi(_orijinal);

                Silindi = true;
                SonKayit = _orijinal;
                DialogResult = System.Windows.Forms.DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.SilTiklandi", ex);
                MessageBox.Show(this, "Kayıt silinemedi. Lütfen tekrar deneyiniz.",
                    "Silinemedi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private string SilmeOzeti()
        {
            try
            {
                string ad = string.IsNullOrWhiteSpace(_orijinal.Baslik)
                    ? _orijinal.TipEtiketi : _orijinal.Baslik.Trim();

                string satir = _orijinal.TipEtiketi + " — " + ad;
                if (_orijinal.FinansalMi) satir += Environment.NewLine + Tema.ParaBicimle(_orijinal.Tutar);
                satir += Environment.NewLine + _orijinal.Tarih.ToString("dd MMMM yyyy dddd", Tema.Tr);
                return satir;
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.SilmeOzeti", ex);
                return string.Empty;
            }
        }

        // ------------------------------------------------------------------
        // Bildirimler
        // ------------------------------------------------------------------

        /// <summary>"Çek · Ahmet Bey · 12.500,00 ₺ · 4 Eylül 2026" bicimli tek satirlik ozet.</summary>
        private static string KayitOzeti(Kayit k)
        {
            if (k == null) return string.Empty;
            try
            {
                string s = k.TipEtiketi + " · " + k.Ad;
                if (k.FinansalMi) s += " · " + Tema.ParaBicimle(k.Tutar);
                return s + " · " + k.Tarih.ToString("d MMMM yyyy", Tema.Tr);
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.KayitOzeti", ex);
                return string.Empty;
            }
        }

        private static void BildirimleriUret(Kayit k, bool yeni, bool arsiveDustu)
        {
            try
            {
                string ozet = KayitOzeti(k);

                BildirimMotoru.Olay(yeni ? "Yeni kayıt eklendi" : "Kayıt güncellendi",
                                    ozet, BildirimOnemi.Bilgi, k.Id, BildirimTuru.Islem);

                if (arsiveDustu)
                {
                    string ek = (k.FinansalMi ? "Ödendiği tarih: " : "Tamamlandığı tarih: ") + k.OdemeTarihiMetni;
                    BildirimMotoru.Olay("Arşive taşındı", ozet + " · " + ek,
                                        BildirimOnemi.Bilgi, k.Id, BildirimTuru.Arsiv);
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.BildirimleriUret", ex);
            }
        }

        private static void SilmeBildirimi(Kayit k)
        {
            try
            {
                if (k != null) BildirimMotoru.KayitSilindi(k.Id);
                BildirimMotoru.Olay("Kayıt silindi", KayitOzeti(k),
                                    BildirimOnemi.Uyari, 0, BildirimTuru.Islem);
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.SilmeBildirimi", ex);
            }
        }

        // ------------------------------------------------------------------
        // Dogrulama
        // ------------------------------------------------------------------

        private bool Dogrula()
        {
            try
            {
                string aciklama = (_txtAciklama.Text ?? string.Empty).Trim();
                bool finansal = KayitTipleri.FinansalMi(_seciliTur);

                // Not turunde tutar yok; tek zorunlu alan aciklamadir.
                if (!finansal && aciklama.Length == 0)
                {
                    Uyar("Lütfen kısa bir açıklama yazın.", _txtAciklama);
                    return false;
                }

                // Finansal turde tutar zorunludur; aciklama bos olabilir.
                if (finansal && _numTutar.Value <= 0m)
                {
                    Uyar("Tutar giriniz ya da tür olarak Not seçiniz.", _numTutar);
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.Dogrula", ex);
                Uyar("Bilgiler kontrol edilemedi. Lütfen tekrar deneyiniz.", null);
                return false;
            }
        }

        /// <summary>Uyariyi alttaki seritte gosterir; MessageBox acmaz.</summary>
        private void Uyar(string mesaj, Control odak)
        {
            try
            {
                if (_uyari != null) _uyari.Goster(mesaj);
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.Uyar", ex);
            }

            try
            {
                if (odak != null && odak.Visible && odak.CanFocus)
                {
                    odak.Focus();
                    var kutu = odak as TextBox;
                    if (kutu != null) kutu.SelectAll();
                    var sayi = odak as NumericUpDown;
                    if (sayi != null) sayi.Select(0, sayi.Text.Length);
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("VeriGirisFormu.Uyar.Odak", ex);
            }
        }

        // ------------------------------------------------------------------
        // Ic kontroller
        // ------------------------------------------------------------------

        /// <summary>Cift arabellekli, kendi Paint olayi ile cizilen sade panel.</summary>
        private sealed class CizimPaneli : Panel
        {
            public CizimPaneli()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }
        }

        /// <summary>
        /// Bir giris kontrolunu saran, yuvarlatilmis 1px cerceve cizen kapsayici.
        /// Odaklaninca cerceve 15 ms'lik yumusak gecisle Tema.MarkaTuruncu olur.
        /// Kendi cercevesi olan kontroller (DateTimePicker) icin kirpma paneli kullanilir.
        /// </summary>
        private sealed class GirisKutusu : Panel
        {
            private const int IcBosluk = 6;   // kontrolun yatay ic boslugu
            private const int Yaricap = 6;
            private const int TasmaPayi = 2;  // kirpilan kontrolun kendi cercevesi bu kadar disarida kalir

            private readonly Control _ic;
            private readonly Panel _kirpma;   // yalnizca kirpma gerekiyorsa dolu
            private readonly int _icYukseklik;

            private System.Windows.Forms.Timer _zaman;
            private float _t;       // 0 = sakin cerceve, 1 = odak cercevesi
            private float _hedef;

            /// <summary>Sarilan giris kontrolu.</summary>
            public Control Ic { get { return _ic; } }

            public GirisKutusu(Control ic, int icYukseklik, bool kirp)
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

                BackColor = Tema.ArkaPlan;
                TabStop = false;

                _ic = ic;
                _icYukseklik = icYukseklik < 8 ? 8 : icYukseklik;

                if (kirp)
                {
                    _kirpma = new Panel
                    {
                        BackColor = Tema.Kutu,
                        BorderStyle = BorderStyle.None,
                        TabStop = false
                    };
                    _kirpma.Controls.Add(_ic);
                    Controls.Add(_kirpma);
                }
                else
                {
                    Controls.Add(_ic);
                }

                _ic.Enter += IcOdaklandi;
                _ic.Leave += IcAyrildi;
                _ic.GotFocus += IcOdaklandi;
                _ic.LostFocus += IcAyrildi;
            }

            protected override void OnCreateControl()
            {
                base.OnCreateControl();
                Yerlestir();
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                Yerlestir();
            }

            private void Yerlestir()
            {
                try
                {
                    if (_ic == null) return;

                    // Ic olculer mantiksal (96 dpi) pikseldir; yuksek DPI'da yazi tipi ile
                    // birlikte buyumeleri gerekir, aksi halde metin kirpilir.
                    int icBosluk = LogicalToDeviceUnits(IcBosluk);
                    int tasma = LogicalToDeviceUnits(TasmaPayi);

                    int gen = Width - icBosluk * 2;
                    if (gen < 8) gen = 8;

                    int yuk = LogicalToDeviceUnits(_icYukseklik);
                    int enFazla = Height - LogicalToDeviceUnits(6);
                    if (yuk > enFazla) yuk = Math.Max(8, enFazla);

                    int ust = (Height - yuk) / 2;
                    if (ust < 0) ust = 0;

                    if (_kirpma != null)
                    {
                        _kirpma.SetBounds(icBosluk, ust, gen, yuk);
                        // Kontrolun kendi cercevesi kirpma panelinin disina tasar ve gorunmez.
                        _ic.SetBounds(-tasma, -tasma, gen + tasma * 2, yuk + tasma * 2);
                    }
                    else
                    {
                        _ic.SetBounds(icBosluk, ust, gen, yuk);
                    }
                }
                catch { /* yerlesim hatasi kullaniciyi rahatsiz etmemeli */ }
            }

            private void IcOdaklandi(object gonderen, EventArgs e)
            {
                _hedef = 1f;
                Canlandir();
            }

            private void IcAyrildi(object gonderen, EventArgs e)
            {
                _hedef = 0f;
                Canlandir();
            }

            private void Canlandir()
            {
                try
                {
                    if (_zaman == null)
                    {
                        _zaman = new System.Windows.Forms.Timer { Interval = 15 };
                        _zaman.Tick += Tik;
                    }
                    if (Math.Abs(_hedef - _t) < 0.001f) { _zaman.Stop(); return; }
                    if (!_zaman.Enabled) _zaman.Start();
                }
                catch { /* sessiz */ }
            }

            private void Tik(object gonderen, EventArgs e)
            {
                try
                {
                    const float Adim = 0.12f;
                    if (Math.Abs(_hedef - _t) <= Adim)
                    {
                        _t = _hedef;
                        if (_zaman != null) _zaman.Stop();   // hedefe varinca DUR
                    }
                    else
                    {
                        _t += _hedef > _t ? Adim : -Adim;
                    }
                    Invalidate();
                }
                catch { /* sessiz */ }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    Tema.CizimKalitesi(g);
                    g.Clear(BackColor);

                    var govde = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                    Tema.YuvarlatilmisDoldur(g, govde, Yaricap, Tema.Kutu);

                    float o = Tema.Yumusat(_t);
                    Color kenar = Tema.Karistir(Tema.Cizgi, Tema.MarkaTuruncu, o);
                    Tema.YuvarlatilmisCerceve(g, govde, Yaricap, kenar, 1f);
                }
                catch { /* sessiz */ }
            }

            protected override void Dispose(bool yonetiliyor)
            {
                if (yonetiliyor && _zaman != null)
                {
                    try { _zaman.Stop(); _zaman.Tick -= Tik; _zaman.Dispose(); }
                    catch { /* sessiz */ }
                    _zaman = null;
                }
                base.Dispose(yonetiliyor);
            }
        }

        /// <summary>Solunda kucuk daire simgesi olan tek satirlik bilgi metni.</summary>
        private sealed class BilgiSatiri : Control
        {
            private const float DaireBoyu = 14f;

            public BilgiSatiri()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

                BackColor = Tema.ArkaPlan;
                TabStop = false;
            }

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    Tema.CizimKalitesi(g);
                    g.Clear(BackColor);

                    float cap = LogicalToDeviceUnits((int)DaireBoyu);
                    var daire = new RectangleF(0f, (Height - cap) / 2f, cap, cap);
                    Tema.SimgeDairesi(g, "✓", Tema.FontMini, Tema.Tamam, Tema.MetinTers, daire);

                    float x = cap + LogicalToDeviceUnits(8);
                    var yaziAlani = new RectangleF(x, 0f, Math.Max(0f, Width - x), Height);
                    using (var f = new SolidBrush(Tema.Tamam))
                        g.DrawString(Text, Tema.FontKucuk, f, yaziAlani, Tema.SolOrta);
                }
                catch { /* sessiz */ }
            }
        }

        /// <summary>
        /// Dogrulama uyarisi seridi: belirir, 3 saniye bekler, 15 ms'lik timer ile solup kaybolur.
        /// MessageBox yerine kullanilir.
        /// </summary>
        private sealed class UyariSeridi : Control
        {
            private const int Yaricap = 8;
            private const int BeklemeSuresi = 3000;   // ms
            private const float DaireBoyu = 18f;

            private System.Windows.Forms.Timer _zaman;
            private float _alfa;        // 0 = gorunmez, 1 = tam belirgin
            private int _kalanBekleme;
            private int _asama;         // 0 kapali, 1 beliriyor, 2 bekliyor, 3 soluyor

            public UyariSeridi()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

                BackColor = Tema.ArkaPlan;
                TabStop = false;
                Visible = false;
            }

            /// <summary>Uyariyi gosterir ve geri sayimi bastan baslatir.</summary>
            public void Goster(string mesaj)
            {
                try
                {
                    Text = mesaj ?? string.Empty;
                    _asama = 1;
                    _kalanBekleme = BeklemeSuresi;
                    if (!Visible) { _alfa = 0f; Visible = true; }
                    BringToFront();
                    Baslat();
                    Invalidate();
                }
                catch { /* sessiz */ }
            }

            /// <summary>Uyariyi aninda kaldirir.</summary>
            public void Gizle()
            {
                try
                {
                    if (_zaman != null) _zaman.Stop();
                    _asama = 0;
                    _alfa = 0f;
                    if (Visible) Visible = false;
                }
                catch { /* sessiz */ }
            }

            private void Baslat()
            {
                if (_zaman == null)
                {
                    _zaman = new System.Windows.Forms.Timer { Interval = 15 };
                    _zaman.Tick += Tik;
                }
                if (!_zaman.Enabled) _zaman.Start();
            }

            private void Tik(object gonderen, EventArgs e)
            {
                try
                {
                    switch (_asama)
                    {
                        case 1:
                            _alfa += 0.14f;
                            if (_alfa >= 1f) { _alfa = 1f; _asama = 2; }
                            Invalidate();
                            break;

                        case 2:
                            _kalanBekleme -= 15;
                            if (_kalanBekleme <= 0) _asama = 3;
                            break;

                        case 3:
                            _alfa -= 0.06f;
                            if (_alfa <= 0f)
                            {
                                _alfa = 0f;
                                _asama = 0;
                                if (_zaman != null) _zaman.Stop();   // hedefe varinca DUR
                                Visible = false;
                            }
                            Invalidate();
                            break;

                        default:
                            if (_zaman != null) _zaman.Stop();
                            break;
                    }
                }
                catch { /* sessiz */ }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    Tema.CizimKalitesi(g);
                    g.Clear(BackColor);

                    float o = Tema.Yumusat(_alfa);
                    if (o <= 0.01f) return;

                    var govde = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                    Tema.YuvarlatilmisDoldur(g, govde, Yaricap, Tema.Saydam(Tema.Kritik, (int)(30 * o)));
                    Tema.YuvarlatilmisCerceve(g, govde, Yaricap, Tema.Saydam(Tema.Kritik, (int)(80 * o)), 1f);

                    float cap = LogicalToDeviceUnits((int)DaireBoyu);
                    float sol = LogicalToDeviceUnits(10);

                    var daire = new RectangleF(sol, (Height - cap) / 2f, cap, cap);
                    Tema.SimgeDairesi(g, "!", Tema.FontKucukKalin,
                                      Tema.Saydam(Tema.KritikKoyu, (int)(255 * o)),
                                      Tema.Saydam(Tema.MetinTers, (int)(255 * o)), daire);

                    float x = sol + cap + sol;
                    var yaziAlani = new RectangleF(x, 0f,
                                                   Math.Max(0f, Width - x - LogicalToDeviceUnits(12)), Height);
                    using (var f = new SolidBrush(Tema.Saydam(Tema.KritikKoyu, (int)(255 * o))))
                        g.DrawString(Text, Tema.FontGovde, f, yaziAlani, Tema.SolOrta);
                }
                catch { /* sessiz */ }
            }

            protected override void Dispose(bool yonetiliyor)
            {
                if (yonetiliyor && _zaman != null)
                {
                    try { _zaman.Stop(); _zaman.Tick -= Tik; _zaman.Dispose(); }
                    catch { /* sessiz */ }
                    _zaman = null;
                }
                base.Dispose(yonetiliyor);
            }
        }

        /// <summary>
        /// Tur secimi icin buyuk, dokunmasi kolay ozel cizimli dugme.
        /// Secim ve fare gecisleri 15 ms'lik tek timer ile yumusatilir;
        /// hedefe varildiginda timer durur.
        /// </summary>
        private sealed class TurDugmesi : Control
        {
            private const float Adim = 0.12f;

            private readonly Color _vurgu;

            private System.Windows.Forms.Timer _zaman;
            private float _s, _sHedef;    // secim gecisi
            private float _h, _hHedef;    // fare gecisi

            public string Tur { get; private set; }

            private bool _secili;
            public bool Secili
            {
                get { return _secili; }
                set
                {
                    if (_secili == value) return;
                    _secili = value;
                    _sHedef = value ? 1f : 0f;
                    Canlandir();
                }
            }

            public TurDugmesi(string tur, Color vurgu)
            {
                Tur = tur;
                _vurgu = vurgu;

                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

                BackColor = Tema.ArkaPlan;
                Cursor = Cursors.Hand;
                TabStop = false;
                Text = KayitTipleri.Etiket(tur);
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                _hHedef = 1f;
                Canlandir();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _hHedef = 0f;
                Canlandir();
            }

            private void Canlandir()
            {
                try
                {
                    if (_zaman == null)
                    {
                        _zaman = new System.Windows.Forms.Timer { Interval = 15 };
                        _zaman.Tick += Tik;
                    }
                    if (Math.Abs(_sHedef - _s) < 0.001f && Math.Abs(_hHedef - _h) < 0.001f)
                    {
                        _zaman.Stop();
                        Invalidate();
                        return;
                    }
                    if (!_zaman.Enabled) _zaman.Start();
                }
                catch { /* sessiz */ }
            }

            private void Tik(object gonderen, EventArgs e)
            {
                try
                {
                    bool bitti = true;
                    _s = Yaklas(_s, _sHedef, ref bitti);
                    _h = Yaklas(_h, _hHedef, ref bitti);
                    if (bitti && _zaman != null) _zaman.Stop();   // hedefe varinca DUR
                    Invalidate();
                }
                catch { /* sessiz */ }
            }

            private static float Yaklas(float deger, float hedef, ref bool bitti)
            {
                if (Math.Abs(hedef - deger) <= Adim) return hedef;
                bitti = false;
                return deger + (hedef > deger ? Adim : -Adim);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                try
                {
                    var g = e.Graphics;
                    Tema.CizimKalitesi(g);
                    g.Clear(BackColor);

                    float s = Tema.Yumusat(_s);
                    float h = Tema.Yumusat(_h);

                    var govde = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);

                    Color sakin = Tema.Karistir(Tema.Kutu, Tema.KutuHover, h);
                    Color zemin = Tema.Karistir(sakin, Tema.MarkaSiyah, s);

                    if (s > 0.02f) Tema.GolgeCiz(g, govde, 8f, 3, (int)(26 * s));
                    Tema.YuvarlatilmisDoldur(g, govde, 8f, zemin);

                    if (s < 0.98f)
                        Tema.YuvarlatilmisCerceve(g, govde, 8f,
                            Tema.Saydam(Tema.Cizgi, (int)(255 * (1f - s))), 1f);

                    // ust taraftaki renkli isaret cubugu
                    var isaret = new RectangleF(Width / 2f - 10f, 13f, 20f, 6f);
                    Tema.YuvarlatilmisDoldur(g, isaret, 3f, Tema.Karistir(_vurgu, Tema.MarkaTuruncu, s));

                    var yaziAlani = new RectangleF(3f, 24f, Width - 6f, Height - 34f);
                    using (var f = new SolidBrush(Tema.Karistir(Tema.Metin, Tema.MetinTers, s)))
                        g.DrawString(Text, Tema.FontGovdeKalin, f, yaziAlani, Tema.OrtaOrta);

                    // secili halin 2px turuncu alt cizgisi
                    if (s > 0.02f)
                    {
                        float tamGenislik = Width - 28f;
                        if (tamGenislik > 0f)
                        {
                            float gen = tamGenislik * s;
                            var cizgi = new RectangleF((Width - gen) / 2f, Height - 9f, gen, 2f);
                            Tema.YuvarlatilmisDoldur(g, cizgi, 1f, Tema.MarkaTuruncu);
                        }
                    }
                }
                catch { /* sessiz */ }
            }

            protected override void Dispose(bool yonetiliyor)
            {
                if (yonetiliyor && _zaman != null)
                {
                    try { _zaman.Stop(); _zaman.Tick -= Tik; _zaman.Dispose(); }
                    catch { /* sessiz */ }
                    _zaman = null;
                }
                base.Dispose(yonetiliyor);
            }
        }
    }
}
