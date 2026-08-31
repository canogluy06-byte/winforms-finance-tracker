using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using FinansTakip.Core;

namespace FinansTakip.Forms
{
    /// <summary>
    /// Takvimde bir gune cift tiklaninca acilan gun detay penceresi.
    /// O gune ait TUM kayitlari (arsivdekiler dahil) listeler; buradan yeni kayit
    /// eklenebilir, mevcut kayit duzenlenebilir, durumu degistirilebilir ya da silinebilir.
    /// Pencere kapanmadan onceki/sonraki gune gecilebilir.
    /// </summary>
    public sealed class GunDetayFormu : Form
    {
        // ---------- Olcu sabitleri (bosluk olcegi: 4 / 8 / 12 / 16 / 24) ----------
        private const int UstSeritYukseklik = 92;
        private const int OzetSeritYukseklik = 52;
        private const int AltBarYukseklik = 68;
        private const int KenarBosluk = 16;
        private const int SeritKenarBosluk = 24;
        private const int GezinmeGenislik = 132;
        private const int GezinmeYukseklik = 34;
        private const int GezinmeAralik = 10;
        private const int AltDugmeYukseklik = 40;
        private const int YeniDugmeGenislik = 140;
        private const int KapatDugmeGenislik = 104;

        // ---------- Durum ----------
        private DateTime _gun;
        private bool _mesgul;          // acik alt pencere varken tekrar acilmayi engeller
        private long _seciliKayitId;   // tek tikla secilen kart; 0 = secim yok
        private bool _olcekleniyor;    // liste yeniden olcekleme ozyinelemesini engeller

        // ---------- Kontroller ----------
        private readonly Font _fontGunNumarasi;
        private UstSerit _ustSerit;
        private OzetSerit _ozetSerit;
        private AltBar _altBar;
        private FlowLayoutPanel _liste;
        private Dugme _oncekiDugme;
        private Dugme _sonrakiDugme;
        private Dugme _yeniDugme;
        private Dugme _kapatDugme;
        private Label _bosEtiket;
        private ToolTip _ipucu;

        // ---------- Sozlesme ----------

        /// <summary>Bu pencere acikken veri uzerinde herhangi bir degisiklik yapildiysa true.</summary>
        public bool DegisiklikYapildi { get; private set; }

        /// <summary>Su anda gosterilen gun.</summary>
        public DateTime Gun
        {
            get { return _gun; }
        }

        public GunDetayFormu(DateTime gun)
        {
            _gun = gun.Date;

            // Tema'yi kirletmemek icin bu pencereye ozel dev gun numarasi fontu.
            // NOT: Pencere birden fazla kez acilabildigi icin bu font ORNEK duzeyinde
            // tutulur ve Dispose(bool) icinde birakilir; statik olsaydi ikinci acilista
            // atilmis bir font ile cizim yapilmaya calisilirdi.
            _fontGunNumarasi = new Font(Tema.FontDev.FontFamily, Tema.FontDev.Size * 2f, FontStyle.Bold);

            Kur();
            Tazele();
        }

        // ------------------------------------------------------------------
        // Arayuz kurulumu
        // ------------------------------------------------------------------

        private void Kur()
        {
            SuspendLayout();

            Text = "Gün Detayı";
            try { Icon = Varliklar.Ikon; } catch { /* ikon yoksa varsayilan kalir */ }
            BackColor = Tema.ArkaPlan;
            Font = Tema.FontGovde;
            Size = new Size(760, 620);
            MinimumSize = new Size(640, 480);
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            ShowInTaskbar = false;
            DoubleBuffered = true;

            _ipucu = new ToolTip();
            _ipucu.InitialDelay = 420;
            _ipucu.ReshowDelay = 160;
            _ipucu.AutoPopDelay = 12000;
            _ipucu.ShowAlways = true;

            // --- Liste (Fill) ---
            _liste = new FlowLayoutPanel();
            _liste.Dock = DockStyle.Fill;
            _liste.FlowDirection = FlowDirection.TopDown;
            _liste.WrapContents = false;
            _liste.AutoScroll = true;
            _liste.BackColor = Tema.ArkaPlan;
            _liste.Padding = new Padding(16, 12, 16, 12);
            _liste.ClientSizeChanged += ListeBoyutDegisti;
            Tema.CiftArabellek(_liste);

            // --- Alt bar (Bottom) ---
            _altBar = new AltBar();
            _altBar.Dock = DockStyle.Bottom;
            _altBar.Height = AltBarYukseklik;
            _altBar.Resize += AltBarBoyutDegisti;

            _yeniDugme = new Dugme("Yeni Kayıt", Tema.FontGovdeKalin, Tema.PanelZemin,
                                   Tema.MarkaSiyah, Tema.Karistir(Tema.MarkaSiyah, Tema.MarkaTuruncu, 0.30f),
                                   Tema.MetinTers, Color.Empty, 6f);
            _yeniDugme.Size = new Size(YeniDugmeGenislik, AltDugmeYukseklik);
            _yeniDugme.Click += (g, e) => YeniKayit();

            _kapatDugme = new Dugme("Kapat", Tema.FontGovdeKalin, Tema.PanelZemin,
                                    Tema.Kutu, Tema.KutuHover, Tema.Metin, Tema.Cizgi, 6f);
            _kapatDugme.Size = new Size(KapatDugmeGenislik, AltDugmeYukseklik);
            _kapatDugme.Click += (g, e) => Close();

            _altBar.Controls.Add(_yeniDugme);
            _altBar.Controls.Add(_kapatDugme);

            // --- Ozet seridi (Top) ---
            _ozetSerit = new OzetSerit();
            _ozetSerit.Dock = DockStyle.Top;
            _ozetSerit.Height = OzetSeritYukseklik;

            // --- Ust serit (Top) ---
            _ustSerit = new UstSerit(_fontGunNumarasi);
            _ustSerit.Dock = DockStyle.Top;
            _ustSerit.Height = UstSeritYukseklik;
            _ustSerit.Gun = _gun;
            _ustSerit.Resize += UstSeritBoyutDegisti;

            Color seritZemin = Tema.Karistir(Tema.MarkaSiyah, Tema.MarkaSiyah2, 0.5f);

            _oncekiDugme = new Dugme("◀ Önceki Gün", Tema.FontKucukKalin, seritZemin,
                                     Tema.Saydam(Tema.MetinTers, 20), Tema.Saydam(Tema.MetinTers, 54),
                                     Tema.MetinTers, Tema.Saydam(Tema.MetinTers, 48), 6f);
            _oncekiDugme.Size = new Size(GezinmeGenislik, GezinmeYukseklik);
            _oncekiDugme.Click += (g, e) => GuneGit(_gun.AddDays(-1));

            _sonrakiDugme = new Dugme("Sonraki Gün ▶", Tema.FontKucukKalin, seritZemin,
                                      Tema.Saydam(Tema.MetinTers, 20), Tema.Saydam(Tema.MetinTers, 54),
                                      Tema.MetinTers, Tema.Saydam(Tema.MetinTers, 48), 6f);
            _sonrakiDugme.Size = new Size(GezinmeGenislik, GezinmeYukseklik);
            _sonrakiDugme.Click += (g, e) => GuneGit(_gun.AddDays(1));

            _ustSerit.Controls.Add(_oncekiDugme);
            _ustSerit.Controls.Add(_sonrakiDugme);

            // Ekleme sirasi onemli: WinForms yerlesim motoru cocuklari ters sirada
            // yerlestirir, bu yuzden en distaki serit EN SON eklenir.
            Controls.Add(_liste);
            Controls.Add(_altBar);
            Controls.Add(_ozetSerit);
            Controls.Add(_ustSerit);

            ResumeLayout(true);

            UstSeritYerlesimi();
            AltBarYerlesimi();
        }

        // ------------------------------------------------------------------
        // Yerlesim
        // ------------------------------------------------------------------

        private void UstSeritBoyutDegisti(object gonderen, EventArgs e)
        {
            UstSeritYerlesimi();
        }

        private void UstSeritYerlesimi()
        {
            if (_ustSerit == null || _sonrakiDugme == null || _oncekiDugme == null) return;

            int ust = (UstSeritYukseklik - 2 - GezinmeYukseklik) / 2;

            // Dugmeler sag kenardan 24 px iceride biter, aralarinda sabit 10 px bosluk kalir.
            int sag = _ustSerit.ClientSize.Width - SeritKenarBosluk;

            int sonrakiSol = sag - GezinmeGenislik;
            int oncekiSol = sonrakiSol - GezinmeAralik - GezinmeGenislik;

            _sonrakiDugme.Bounds = new Rectangle(sonrakiSol, ust, GezinmeGenislik, GezinmeYukseklik);
            _oncekiDugme.Bounds = new Rectangle(oncekiSol, ust, GezinmeGenislik, GezinmeYukseklik);

            // Baslik metni dugmelerin altina girmesin.
            _ustSerit.SagSinir = oncekiSol - KenarBosluk;
        }

        private void AltBarBoyutDegisti(object gonderen, EventArgs e)
        {
            AltBarYerlesimi();
        }

        private void AltBarYerlesimi()
        {
            if (_altBar == null || _yeniDugme == null || _kapatDugme == null) return;

            int ust = (AltBarYukseklik - AltDugmeYukseklik) / 2;
            int sag = _altBar.ClientSize.Width - KenarBosluk;

            int kapatSol = sag - KapatDugmeGenislik;
            int yeniSol = kapatSol - 8 - YeniDugmeGenislik;

            _kapatDugme.Bounds = new Rectangle(kapatSol, ust, KapatDugmeGenislik, AltDugmeYukseklik);
            _yeniDugme.Bounds = new Rectangle(yeniSol, ust, YeniDugmeGenislik, AltDugmeYukseklik);
        }

        private void ListeBoyutDegisti(object gonderen, EventArgs e)
        {
            ListeyiOlcekle();
        }

        /// <summary>
        /// Kart genisliklerini liste genisligine oturtur, bos etiketi dikey ortalar.
        /// Kaydirma cubugu belirip kaybolunca ic alan degistigi icin en fazla uc gecis yapilir.
        /// </summary>
        private void ListeyiOlcekle()
        {
            if (_liste == null || _liste.IsDisposed || _olcekleniyor) return;

            _olcekleniyor = true;
            try
            {
                for (int gecis = 0; gecis < 3; gecis++)
                {
                    int genislik = _liste.ClientSize.Width - _liste.Padding.Horizontal;
                    if (genislik < 200) genislik = 200;

                    int bosYukseklik = _liste.ClientSize.Height - _liste.Padding.Vertical;
                    if (bosYukseklik < 120) bosYukseklik = 120;

                    foreach (Control c in _liste.Controls)
                    {
                        if (c == null || c.IsDisposed) continue;

                        if (c == _bosEtiket)
                        {
                            if (c.Width != genislik || c.Height != bosYukseklik)
                                c.Size = new Size(genislik, bosYukseklik);
                            continue;
                        }

                        if (c.Width != genislik) c.Width = genislik;
                    }

                    // Ic alan degismediyse yerlesim oturmustur.
                    if (_liste.ClientSize.Width - _liste.Padding.Horizontal == genislik) break;
                }
            }
            catch (Exception ex) { Veritabani.Hata("GunDetayFormu.ListeyiOlcekle", ex); }
            finally { _olcekleniyor = false; }
        }

        // ------------------------------------------------------------------
        // Veri
        // ------------------------------------------------------------------

        /// <summary>Baslik, ozet seridi ve kart listesini bastan kurar.</summary>
        private void Tazele()
        {
            List<Kayit> kayitlar;
            try
            {
                kayitlar = Veritabani.GunuGetir(_gun) ?? new List<Kayit>();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("GunDetayFormu.Tazele", ex);
                kayitlar = new List<Kayit>();
                Uyar("Bu güne ait kayıtlar okunamadı. Lütfen programı yeniden başlatıp deneyin.");
            }

            // Once bekleyenler, sonra tamamlananlar; her grup icinde tutar azalan.
            kayitlar.Sort(delegate (Kayit a, Kayit b)
            {
                int ax = a.OdendiMi ? 1 : 0;
                int bx = b.OdendiMi ? 1 : 0;
                if (ax != bx) return ax - bx;
                int t = b.Tutar.CompareTo(a.Tutar);
                if (t != 0) return t;
                return a.Id.CompareTo(b.Id);
            });

            if (_ustSerit != null) _ustSerit.Gun = _gun;
            OzetiTazele(kayitlar);
            ListeyiTazele(kayitlar);
        }

        private void OzetiTazele(List<Kayit> kayitlar)
        {
            if (_ozetSerit == null) return;

            try
            {
                int bekleyenAdet = 0, odenenAdet = 0, notAdet = 0;
                decimal bekleyenTutar = 0m, odenenTutar = 0m;

                foreach (var k in kayitlar)
                {
                    if (!k.FinansalMi) { notAdet++; continue; }
                    if (k.OdendiMi) { odenenAdet++; odenenTutar += k.Tutar; }
                    else { bekleyenAdet++; bekleyenTutar += k.Tutar; }
                }

                var cipler = new List<OzetCipi>();
                if (bekleyenAdet > 0)
                    cipler.Add(new OzetCipi("Bekleyen: " + bekleyenAdet + " · " + Tema.ParaBicimle(bekleyenTutar),
                                            Tema.Kritik));
                if (odenenAdet > 0)
                    cipler.Add(new OzetCipi("Tamamlanan: " + odenenAdet + " · " + Tema.ParaBicimle(odenenTutar),
                                            Tema.Tamam));
                if (notAdet > 0)
                    cipler.Add(new OzetCipi("Not: " + notAdet, Tema.Bilgi));

                _ozetSerit.Ayarla(cipler);
            }
            catch (Exception ex) { Veritabani.Hata("GunDetayFormu.OzetiTazele", ex); }
        }

        private void ListeyiTazele(List<Kayit> kayitlar)
        {
            if (_liste == null || _liste.IsDisposed) return;

            _liste.SuspendLayout();
            try
            {
                // Eski kartlar once toplanir, listeden cikarilir, EN SON atilir.
                var eskiler = new List<Control>();
                foreach (Control c in _liste.Controls) eskiler.Add(c);

                _liste.Controls.Clear();
                _bosEtiket = null;

                foreach (var c in eskiler)
                {
                    try
                    {
                        if (_ipucu != null) _ipucu.SetToolTip(c, string.Empty);
                        c.Dispose();
                    }
                    catch { /* atma hatasi kullaniciyi ilgilendirmez */ }
                }

                if (kayitlar.Count == 0)
                {
                    _bosEtiket = new Label();
                    _bosEtiket.AutoSize = false;
                    _bosEtiket.Text = "Bu güne henüz kayıt eklenmemiş." + Environment.NewLine +
                                      "Aşağıdan yeni kayıt ekleyebilirsiniz.";
                    _bosEtiket.Font = Tema.FontGovde;
                    _bosEtiket.ForeColor = Tema.MetinCokSoluk;
                    _bosEtiket.BackColor = Tema.ArkaPlan;
                    _bosEtiket.TextAlign = ContentAlignment.MiddleCenter;
                    _bosEtiket.Margin = Padding.Empty;

                    // Etiket dogdugu anda listenin ic alanini kaplasin ki metin ilk cizimde de
                    // dikey ORTADA dursun; kucuk sabit boyutla eklenirse uste yapisiyordu.
                    int bosEn = _liste.ClientSize.Width - _liste.Padding.Horizontal;
                    if (bosEn < 200) bosEn = 200;
                    int bosBoy = _liste.ClientSize.Height - _liste.Padding.Vertical;
                    if (bosBoy < 120) bosBoy = 120;

                    _bosEtiket.Size = new Size(bosEn, bosBoy);
                    _liste.Controls.Add(_bosEtiket);
                }
                else
                {
                    foreach (var k in kayitlar)
                    {
                        var kart = new GunKarti(k);
                        kart.Secili = k.Id != 0 && k.Id == _seciliKayitId;
                        kart.Tiklandi += KartTiklandi;
                        kart.CiftTiklandi += KartCiftTiklandi;
                        kart.DuzenleIstendi += KartDuzenleIstendi;
                        kart.SilIstendi += KartSilIstendi;
                        kart.DurumDegistirildi += KartDurumDegistirildi;
                        _liste.Controls.Add(kart);

                        if (_ipucu != null) _ipucu.SetToolTip(kart, kart.IpucuMetni());
                    }
                }
            }
            catch (Exception ex) { Veritabani.Hata("GunDetayFormu.ListeyiTazele", ex); }
            finally { _liste.ResumeLayout(true); }

            // Genislik hesabi ancak yerlesim isledikten (kaydirma cubugu belirdikten) sonra dogrudur.
            ListeyiOlcekle();
        }

        /// <summary>Kart olayindan tetiklenen tazelemeler ertelenir: kart kendi mesajini islerken atilmasin.</summary>
        private void TazeleGecikmeli()
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) { Tazele(); return; }
                BeginInvoke(new Action(Tazele));
            }
            catch (Exception ex)
            {
                Veritabani.Hata("GunDetayFormu.TazeleGecikmeli", ex);
                try { Tazele(); } catch { /* sessiz */ }
            }
        }

        private void GuneGit(DateTime yeniGun)
        {
            _gun = yeniGun.Date;
            if (_ustSerit != null) _ustSerit.Gun = _gun;
            Tazele();
        }

        // ------------------------------------------------------------------
        // Kart olaylari
        // ------------------------------------------------------------------

        private void KartTiklandi(object gonderen, Kayit kayit)
        {
            // Uygulamanin geri kalaniyla ayni kural: tek tik yalnizca secer.
            // Duzenleme kartin kalem dugmesi ya da cift tik ile yapilir.
            KartiSec(gonderen as GunKarti);
        }

        private void KartCiftTiklandi(object gonderen, Kayit kayit)
        {
            KartiSec(gonderen as GunKarti);
            KaydiDuzenle(kayit);
        }

        /// <summary>Listede tek bir karti secili yapar, digerlerinin secimini kaldirir.</summary>
        private void KartiSec(GunKarti secilen)
        {
            try
            {
                if (_liste == null || _liste.IsDisposed) return;

                _seciliKayitId = secilen != null && secilen.Kayit != null ? secilen.Kayit.Id : 0;

                foreach (Control c in _liste.Controls)
                {
                    var kart = c as GunKarti;
                    if (kart != null) kart.Secili = ReferenceEquals(kart, secilen);
                }
            }
            catch (Exception ex) { Veritabani.Hata("GunDetayFormu.KartiSec", ex); }
        }

        private void KartDuzenleIstendi(object gonderen, Kayit kayit)
        {
            KaydiDuzenle(kayit);
        }

        private void KartSilIstendi(object gonderen, Kayit kayit)
        {
            KaydiSil(kayit);
        }

        private void KartDurumDegistirildi(object gonderen, Kayit kayit)
        {
            DurumDegistir(kayit);
        }

        // ------------------------------------------------------------------
        // Islemler
        // ------------------------------------------------------------------

        private void YeniKayit()
        {
            if (_mesgul) return;
            _mesgul = true;
            try
            {
                using (var form = new VeriGirisFormu(_gun))
                {
                    if (form.ShowDialog(this) == DialogResult.OK)
                    {
                        DegisiklikYapildi = true;
                        Tazele();
                    }
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("GunDetayFormu.YeniKayit", ex);
                Uyar("Yeni kayıt penceresi açılamadı. Lütfen tekrar deneyin.");
            }
            finally { _mesgul = false; }
        }

        private void KaydiDuzenle(Kayit kayit)
        {
            if (kayit == null || _mesgul) return;
            _mesgul = true;
            try
            {
                using (var form = new VeriGirisFormu(kayit))
                {
                    var sonuc = form.ShowDialog(this);
                    if (sonuc == DialogResult.OK || form.Silindi)
                    {
                        DegisiklikYapildi = true;
                        TazeleGecikmeli();
                    }
                }
            }
            catch (Exception ex)
            {
                Veritabani.Hata("GunDetayFormu.KaydiDuzenle", ex);
                Uyar("Kayıt penceresi açılamadı. Lütfen tekrar deneyin.");
            }
            finally { _mesgul = false; }
        }

        private void DurumDegistir(Kayit kayit)
        {
            if (kayit == null || kayit.Id <= 0 || _mesgul) return;
            _mesgul = true;
            try
            {
                bool odendiydi = kayit.OdendiMi;
                string hedef = odendiydi ? Durumlar.Bekliyor : Durumlar.Odendi;

                if (!Veritabani.DurumAyarla(kayit.Id, hedef))
                {
                    Uyar("Kaydın durumu değiştirilemedi. Lütfen tekrar deneyin.");
                    return;
                }

                DegisiklikYapildi = true;

                string ozet = kayit.TipEtiketi + " · " + kayit.Ad +
                              (kayit.FinansalMi ? " · " + Tema.ParaBicimle(kayit.Tutar) : string.Empty);

                if (odendiydi)
                    BildirimMotoru.Olay("Arşivden çıkarıldı", ozet + " yeniden bekleyen listesine alındı.",
                                        BildirimOnemi.Bilgi, kayit.Id, BildirimTuru.Arsiv);
                else
                    BildirimMotoru.Olay("Arşive taşındı", ozet + " tamamlandı olarak işaretlendi.",
                                        BildirimOnemi.Bilgi, kayit.Id, BildirimTuru.Arsiv);

                TazeleGecikmeli();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("GunDetayFormu.DurumDegistir", ex);
                Uyar("İşlem tamamlanamadı. Lütfen tekrar deneyin.");
            }
            finally { _mesgul = false; }
        }

        private void KaydiSil(Kayit kayit)
        {
            if (kayit == null || kayit.Id <= 0 || _mesgul) return;
            _mesgul = true;
            try
            {
                var cevap = MessageBox.Show(this,
                    "\"" + kayit.Ad + "\" kaydı silinecek." + Environment.NewLine +
                    "Bu işlem geri alınamaz. Devam edilsin mi?",
                    "Kaydı Sil",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

                if (cevap != DialogResult.Yes) return;

                if (!Veritabani.Sil(kayit.Id))
                {
                    Uyar("Kayıt silinemedi. Lütfen tekrar deneyin.");
                    return;
                }

                BildirimMotoru.KayitSilindi(kayit.Id);
                DegisiklikYapildi = true;
                TazeleGecikmeli();
            }
            catch (Exception ex)
            {
                Veritabani.Hata("GunDetayFormu.KaydiSil", ex);
                Uyar("Kayıt silinirken bir sorun oluştu. Lütfen tekrar deneyin.");
            }
            finally { _mesgul = false; }
        }

        private void Uyar(string mesaj)
        {
            try
            {
                MessageBox.Show(this, mesaj, "Acme Finans Takip",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch { /* mesaj gosterilemiyorsa sessizce gec */ }
        }

        // ------------------------------------------------------------------
        // Kisayollar
        // ------------------------------------------------------------------

        protected override bool ProcessCmdKey(ref Message mesaj, Keys tus)
        {
            switch (tus)
            {
                case Keys.Escape:
                    Close();
                    return true;
                case Keys.Control | Keys.N:
                    YeniKayit();
                    return true;
                case Keys.F5:
                    Tazele();
                    return true;
                case Keys.Left:
                    GuneGit(_gun.AddDays(-1));
                    return true;
                case Keys.Right:
                    GuneGit(_gun.AddDays(1));
                    return true;
            }
            return base.ProcessCmdKey(ref mesaj, tus);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_liste != null) _liste.ClientSizeChanged -= ListeBoyutDegisti;
                if (_altBar != null) _altBar.Resize -= AltBarBoyutDegisti;
                if (_ustSerit != null) _ustSerit.Resize -= UstSeritBoyutDegisti;

                if (_ipucu != null)
                {
                    try { _ipucu.RemoveAll(); } catch { /* sessiz */ }
                    _ipucu.Dispose();
                    _ipucu = null;
                }
            }

            base.Dispose(disposing);

            // Cocuk kontroller cizimi bitirdikten sonra pencereye ozel font birakilir.
            if (disposing && _fontGunNumarasi != null)
            {
                try { _fontGunNumarasi.Dispose(); } catch { /* sessiz */ }
            }
        }

        // ==================================================================
        // Ozet cipi verisi
        // ==================================================================

        private struct OzetCipi
        {
            public readonly string Metin;
            public readonly Color Renk;

            public OzetCipi(string metin, Color renk)
            {
                Metin = metin;
                Renk = renk;
            }
        }

        // ==================================================================
        // Ust serit
        // ==================================================================

        /// <summary>Dev gun numarasi, ay/yil, gun adi ve gezinme dugmelerini tasiyan koyu baslik seridi.</summary>
        private sealed class UstSerit : Panel
        {
            private const int SolBosluk = 24;
            private const int VurguKalinlik = 2;
            private const float DaireEnAzCap = 64f;
            private const float DaireYatayNefes = 26f;
            private const float DaireMetinAralik = 16f;

            // Gun numarasi ASLA kirpilmaz: Tema.OrtaOrta EllipsisCharacter kullandigi icin
            // iki haneli sayilarda "2..." gibi bir sonuc uretebiliyor. Burada kirpmasiz
            // kendi formatimiz kullanilir. Paylasilan format gibi Dispose EDILMEZ.
            private static readonly StringFormat OrtaOrtaKirpmasiz = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.None,
                FormatFlags = StringFormatFlags.NoWrap
            };

            private readonly Font _fontGunNumarasi;
            private DateTime _gun = DateTime.Today;
            private int _sagSinir;

            public UstSerit(Font fontGunNumarasi)
            {
                _fontGunNumarasi = fontGunNumarasi;

                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);

                BackColor = Tema.MarkaSiyah;
                TabStop = false;
            }

            public DateTime Gun
            {
                get { return _gun; }
                set
                {
                    if (_gun.Date == value.Date) return;
                    _gun = value.Date;
                    Invalidate();
                }
            }

            /// <summary>Baslik metninin gecemeyecegi sag sinir (gezinme dugmelerinin solu).</summary>
            public int SagSinir
            {
                get { return _sagSinir; }
                set
                {
                    if (_sagSinir == value) return;
                    _sagSinir = value;
                    Invalidate();
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                try
                {
                    Tema.CizimKalitesi(g);

                    int en = ClientSize.Width;
                    int boy = ClientSize.Height;
                    if (en <= 0 || boy <= 0) return;

                    using (var firca = new LinearGradientBrush(new Rectangle(0, 0, en, boy + 1),
                                                               Tema.MarkaSiyah, Tema.MarkaSiyah2,
                                                               LinearGradientMode.Vertical))
                        g.FillRectangle(firca, 0, 0, en, boy);

                    using (var firca = new SolidBrush(Tema.MarkaTuruncu))
                        g.FillRectangle(firca, 0, boy - VurguKalinlik, en, VurguKalinlik);

                    float merkezY = (boy - VurguKalinlik) / 2f;
                    bool bugunMu = _gun.Date == DateTime.Today;

                    string gunNo = _gun.Day.ToString(Tema.Tr);

                    // Once olc, sonra yerlestir: iki haneli gun numarasi tek haneye gore
                    // boyutlanmis bir alana sigmadigi icin kirpiliyordu.
                    SizeF olcu = g.MeasureString(gunNo, _fontGunNumarasi);

                    // Cap hem en az degeri hem de olculen genisligi karsilar; yukseklik ile
                    // ayni tutuldugu icin sekil elips degil gercek bir daire kalir.
                    float cap = Math.Max(DaireEnAzCap, olcu.Width + DaireYatayNefes);

                    var daire = new RectangleF(SolBosluk, merkezY - cap / 2f, cap, cap);
                    if (bugunMu)
                    {
                        using (var firca = new SolidBrush(Tema.Bugun))
                            g.FillEllipse(firca, daire);
                    }

                    // Bugun degilse daire cizilmez ama numara yine ayni olculen alana yazilir.
                    using (var firca = new SolidBrush(bugunMu ? Tema.MarkaSiyah : Tema.MetinTers))
                        g.DrawString(gunNo, _fontGunNumarasi, firca, daire, OrtaOrtaKirpmasiz);

                    // Metin bloku sabit bir sayiya degil, dairenin gercek sag kenarina dayanir.
                    float metinSol = daire.Right + DaireMetinAralik;
                    float sag = _sagSinir > 0 ? _sagSinir : en - SolBosluk;
                    float metinGenislik = sag - metinSol;
                    if (metinGenislik < 40f) metinGenislik = 40f;

                    float blokUst = merkezY - 25f;

                    string ayYil = _gun.ToString("MMMM yyyy", Tema.Tr);
                    var satir1 = new RectangleF(metinSol, blokUst, metinGenislik, 26f);
                    using (var firca = new SolidBrush(Tema.MarkaTuruncu))
                        g.DrawString(Tema.Kisalt(g, ayYil, Tema.FontAltBaslik, metinGenislik),
                                     Tema.FontAltBaslik, firca, satir1, Tema.SolOrta);

                    string gunAdi = _gun.ToString("dddd", Tema.Tr);
                    var satir2 = new RectangleF(metinSol, blokUst + 26f, metinGenislik, 22f);
                    using (var firca = new SolidBrush(Tema.Saydam(Tema.MetinTers, 180)))
                        g.DrawString(Tema.Kisalt(g, gunAdi, Tema.FontKucuk, metinGenislik),
                                     Tema.FontKucuk, firca, satir2, Tema.SolOrta);
                }
                catch
                {
                    // Cizim hatasi kullaniciya gosterilmez.
                }
            }
        }

        // ==================================================================
        // Ozet seridi
        // ==================================================================

        /// <summary>Gunun bekleyen / tamamlanan / not ozetini cip halinde gosteren ince serit.</summary>
        private sealed class OzetSerit : Panel
        {
            private const int SolBosluk = 16;
            private const int CipYukseklik = 28;
            private const float CipYaricap = 6f;
            private const int NoktaCap = 8;
            private const int CipAralik = 8;

            private readonly List<OzetCipi> _cipler = new List<OzetCipi>();

            public OzetSerit()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);

                BackColor = Tema.Kutu;
                TabStop = false;
            }

            public void Ayarla(List<OzetCipi> cipler)
            {
                _cipler.Clear();
                if (cipler != null) _cipler.AddRange(cipler);
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                try
                {
                    Tema.CizimKalitesi(g);

                    int en = ClientSize.Width;
                    int boy = ClientSize.Height;
                    if (en <= 0 || boy <= 0) return;

                    using (var firca = new SolidBrush(Tema.Kutu))
                        g.FillRectangle(firca, 0, 0, en, boy);

                    using (var firca = new SolidBrush(Tema.Cizgi))
                        g.FillRectangle(firca, 0, boy - 1, en, 1);

                    float ortaY = (boy - 1) / 2f;

                    if (_cipler.Count == 0)
                    {
                        var bosAlan = new RectangleF(SolBosluk, 0f, Math.Max(40f, en - SolBosluk * 2f), boy - 1f);
                        using (var firca = new SolidBrush(Tema.MetinSoluk))
                            g.DrawString("Bu güne ait kayıt yok.", Tema.FontKucuk, firca, bosAlan, Tema.OrtaOrta);
                        return;
                    }

                    float x = SolBosluk;
                    foreach (var cip in _cipler)
                    {
                        if (string.IsNullOrEmpty(cip.Metin)) continue;

                        SizeF olcu = g.MeasureString(cip.Metin, Tema.FontKucukKalin);
                        float genislik = olcu.Width + 40f;
                        if (x + genislik > en - 12f) break;   // sigmayan cipi hic cizme

                        var alan = new RectangleF(x, ortaY - CipYukseklik / 2f, genislik, CipYukseklik);
                        Tema.YuvarlatilmisDoldur(g, alan, CipYaricap, Tema.Saydam(cip.Renk, 30));

                        using (var firca = new SolidBrush(cip.Renk))
                            g.FillEllipse(firca, x + 12f, ortaY - NoktaCap / 2f, NoktaCap, NoktaCap);

                        var metinAlani = new RectangleF(x + 28f, alan.Y, olcu.Width + 4f, CipYukseklik);
                        using (var firca = new SolidBrush(Tema.Metin))
                            g.DrawString(cip.Metin, Tema.FontKucukKalin, firca, metinAlani, Tema.SolOrta);

                        x += genislik + CipAralik;
                    }
                }
                catch
                {
                    // Cizim hatasi sessizce yutulur.
                }
            }
        }

        // ==================================================================
        // Alt bar
        // ==================================================================

        /// <summary>Eylem dugmelerini tasiyan alt seri; ustunde 1 px ayirici cizgi vardir.</summary>
        private sealed class AltBar : Panel
        {
            public AltBar()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);

                BackColor = Tema.PanelZemin;
                TabStop = false;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                try
                {
                    Tema.CizimKalitesi(g);

                    int en = ClientSize.Width;
                    int boy = ClientSize.Height;
                    if (en <= 0 || boy <= 0) return;

                    using (var firca = new SolidBrush(Tema.PanelZemin))
                        g.FillRectangle(firca, 0, 0, en, boy);

                    using (var firca = new SolidBrush(Tema.Cizgi))
                        g.FillRectangle(firca, 0, 0, en, 1);
                }
                catch
                {
                    // Cizim hatasi sessizce yutulur.
                }
            }
        }

        // ==================================================================
        // Dugme
        // ==================================================================

        /// <summary>
        /// Yumusak hover gecisli, kose yaricapli duz dugme.
        /// Zemin rengi saydam olabilir; arkasindaki yuzey rengi ctor'da verilir.
        /// </summary>
        private sealed class Dugme : Control
        {
            private const int AnimasyonAraligi = 15;
            private const float AnimasyonAdimi = 0.18f;

            private readonly Color _arkaZemin;
            private readonly Color _zemin;
            private readonly Color _hoverZemin;
            private readonly Color _yaziRengi;
            private readonly Color _kenarlik;
            private readonly float _yaricap;
            private readonly System.Windows.Forms.Timer _animasyon;

            private float _t;
            private float _hedef;
            private bool _basili;

            public Dugme(string metin, Font font, Color arkaZemin, Color zemin, Color hoverZemin,
                         Color yaziRengi, Color kenarlik, float yaricap)
            {
                _arkaZemin = arkaZemin;
                _zemin = zemin;
                _hoverZemin = hoverZemin;
                _yaziRengi = yaziRengi;
                _kenarlik = kenarlik;
                _yaricap = yaricap;

                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);

                Text = metin ?? string.Empty;
                Font = font ?? Tema.FontGovde;
                BackColor = arkaZemin;
                Cursor = Cursors.Hand;
                TabStop = false;

                _animasyon = new System.Windows.Forms.Timer();
                _animasyon.Interval = AnimasyonAraligi;
                _animasyon.Tick += AnimasyonTick;
            }

            private void AnimasyonTick(object gonderen, EventArgs e)
            {
                if (Math.Abs(_hedef - _t) <= AnimasyonAdimi)
                {
                    _t = _hedef;
                    _animasyon.Stop();
                }
                else
                {
                    _t += _hedef > _t ? AnimasyonAdimi : -AnimasyonAdimi;
                }

                if (_t < 0f) _t = 0f;
                if (_t > 1f) _t = 1f;
                Invalidate();
            }

            private void HedefeGit(float hedef)
            {
                _hedef = hedef;
                if (Math.Abs(_t - _hedef) > 0.001f && !_animasyon.Enabled) _animasyon.Start();
                Invalidate();
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                HedefeGit(1f);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _basili = false;
                HedefeGit(0f);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                _basili = true;
                Invalidate();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (!_basili) return;
                _basili = false;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                try
                {
                    Tema.CizimKalitesi(g);

                    int en = ClientSize.Width;
                    int boy = ClientSize.Height;
                    if (en <= 0 || boy <= 0) return;

                    using (var firca = new SolidBrush(_arkaZemin))
                        g.FillRectangle(firca, 0, 0, en, boy);

                    float t = Tema.Yumusat(_t);
                    Color zemin = Tema.Karistir(_zemin, _hoverZemin, t);
                    if (_basili) zemin = Tema.Koyulastir(zemin, 0.12f);

                    var govde = new RectangleF(0.5f, 0.5f, en - 1f, boy - 1f);
                    Tema.YuvarlatilmisDoldur(g, govde, _yaricap, zemin);

                    if (_kenarlik.A > 0)
                        Tema.YuvarlatilmisCerceve(g, govde, _yaricap, _kenarlik, 1f);

                    var metinAlani = new RectangleF(0f, 0f, en, boy);
                    using (var firca = new SolidBrush(_yaziRengi))
                        g.DrawString(Text, Font, firca, metinAlani, Tema.OrtaOrta);
                }
                catch
                {
                    // Cizim hatasi sessizce yutulur.
                }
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

        // ==================================================================
        // Gun karti
        // ==================================================================

        /// <summary>
        /// Gun detay listesindeki tek kayit karti.
        /// Sol serit + baslik + alt bilgi, sagda tutar ve durum rozeti,
        /// fare uzerindeyken sagda uc yuvarlak eylem dugmesi.
        /// </summary>
        private sealed class GunKarti : UserControl
        {
            private const int KartYukseklik = 76;
            private const int GovdeBosluk = 2;
            private const float Yaricap = 10f;
            private const int SeritGenislik = 5;
            private const int MetinSol = 16;
            private const int SagBosluk = 16;
            private const int DugmeCap = 28;
            private const int DugmeAralik = 6;
            private const int DugmeSayisi = 3;
            private const int AnimasyonAraligi = 15;
            private const float AnimasyonAdimi = 0.16f;

            private readonly Kayit _kayit;
            private readonly System.Windows.Forms.Timer _animasyon;
            private readonly Rectangle[] _dugmeAlanlari = new Rectangle[DugmeSayisi];

            private float _t;
            private float _hedef;
            private bool _fareIcerde;
            private bool _secili;
            private int _ustundeki = -1;

            /// <summary>Kartin govdesine tek tiklandi (eylem dugmeleri disinda). Yalnizca secim yapar.</summary>
            public event EventHandler<Kayit> Tiklandi;

            /// <summary>Kartin govdesine cift tiklandi; kayit duzenlenmeli.</summary>
            public event EventHandler<Kayit> CiftTiklandi;

            /// <summary>Kalem dugmesine tiklandi.</summary>
            public event EventHandler<Kayit> DuzenleIstendi;

            /// <summary>Carpi dugmesine tiklandi.</summary>
            public event EventHandler<Kayit> SilIstendi;

            /// <summary>Onay / geri al dugmesine tiklandi.</summary>
            public event EventHandler<Kayit> DurumDegistirildi;

            public GunKarti(Kayit kayit)
            {
                _kayit = kayit ?? new Kayit();

                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
                SetStyle(ControlStyles.Selectable, false);

                BackColor = Tema.ArkaPlan;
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

            /// <summary>Kartin temsil ettigi kayit.</summary>
            public Kayit Kayit
            {
                get { return _kayit; }
            }

            /// <summary>Listede su an secili olan kart mi? (Tek tik yalnizca bunu degistirir.)</summary>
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

            /// <summary>Fare uzerinde beklerken gosterilecek cok satirli ozet.</summary>
            public string IpucuMetni()
            {
                try
                {
                    var yazi = new System.Text.StringBuilder();
                    yazi.AppendLine(_kayit.Ad);
                    yazi.AppendLine("Tür: " + _kayit.TipEtiketi);
                    if (_kayit.FinansalMi) yazi.AppendLine("Tutar: " + Tema.ParaBicimle(_kayit.Tutar));
                    yazi.AppendLine("Vade: " + _kayit.TarihMetni);
                    if (_kayit.OdendiMi)
                        yazi.Append("Kapanış: " + _kayit.OdemeTarihiMetni + " (" + _kayit.KapanisPerformansi + ")");
                    else
                        yazi.Append("Durum: " + _kayit.DurumEtiketi + " · " + _kayit.VadeMetni);
                    return yazi.ToString();
                }
                catch (Exception ex)
                {
                    Veritabani.Hata("GunKarti.IpucuMetni", ex);
                    return string.Empty;
                }
            }

            // -------------------- Yerlesim --------------------

            private Rectangle GovdeAlani()
            {
                var c = ClientRectangle;
                int en = Math.Max(0, c.Width - GovdeBosluk * 2);
                int boy = Math.Max(0, c.Height - GovdeBosluk * 2);
                return new Rectangle(c.X + GovdeBosluk, c.Y + GovdeBosluk, en, boy);
            }

            private static int DugmeBlokGenisligi()
            {
                return DugmeCap * DugmeSayisi + DugmeAralik * (DugmeSayisi - 1);
            }

            private void AlanlariHesapla()
            {
                var govde = GovdeAlani();
                int blok = DugmeBlokGenisligi();

                if (govde.Width < blok + MetinSol + SagBosluk + 80 || govde.Height < DugmeCap + 8)
                {
                    for (int i = 0; i < DugmeSayisi; i++) _dugmeAlanlari[i] = Rectangle.Empty;
                    return;
                }

                int ust = govde.Y + (govde.Height - DugmeCap) / 2;
                int sol = govde.Right - SagBosluk - blok;
                for (int i = 0; i < DugmeSayisi; i++)
                    _dugmeAlanlari[i] = new Rectangle(sol + i * (DugmeCap + DugmeAralik), ust, DugmeCap, DugmeCap);
            }

            private bool DugmelerGorunur
            {
                get { return _fareIcerde && !_dugmeAlanlari[0].IsEmpty; }
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                AlanlariHesapla();
            }

            protected override void OnParentChanged(EventArgs e)
            {
                base.OnParentChanged(e);
                if (Parent != null) BackColor = Parent.BackColor;
            }

            // -------------------- Animasyon --------------------

            private void AnimasyonTick(object gonderen, EventArgs e)
            {
                if (Math.Abs(_hedef - _t) <= AnimasyonAdimi)
                {
                    _t = _hedef;
                    _animasyon.Stop();
                }
                else
                {
                    _t += _hedef > _t ? AnimasyonAdimi : -AnimasyonAdimi;
                }

                if (_t < 0f) _t = 0f;
                if (_t > 1f) _t = 1f;
                Invalidate();
            }

            private void HedefeGit(float hedef)
            {
                _hedef = hedef;
                if (Math.Abs(_t - _hedef) > 0.001f && !_animasyon.Enabled) _animasyon.Start();
                Invalidate();
            }

            // -------------------- Fare --------------------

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
                _ustundeki = -1;
                HedefeGit(0f);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);

                int yeni = -1;
                if (DugmelerGorunur)
                {
                    for (int i = 0; i < DugmeSayisi; i++)
                    {
                        if (_dugmeAlanlari[i].Contains(e.Location)) { yeni = i; break; }
                    }
                }

                if (yeni != _ustundeki)
                {
                    _ustundeki = yeni;
                    Invalidate();
                }
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                if (e.Button != MouseButtons.Left) return;

                if (DugmelerGorunur)
                {
                    for (int i = 0; i < DugmeSayisi; i++)
                    {
                        if (!_dugmeAlanlari[i].Contains(e.Location)) continue;

                        if (i == 0) Tetikle(DurumDegistirildi);
                        else if (i == 1) Tetikle(DuzenleIstendi);
                        else Tetikle(SilIstendi);
                        return;
                    }
                }

                Tetikle(Tiklandi);
            }

            protected override void OnMouseDoubleClick(MouseEventArgs e)
            {
                base.OnMouseDoubleClick(e);
                if (e.Button != MouseButtons.Left) return;

                // Eylem dugmelerinin uzerindeki cift tik duzenleme acmaz.
                if (DugmelerGorunur)
                {
                    for (int i = 0; i < DugmeSayisi; i++)
                        if (_dugmeAlanlari[i].Contains(e.Location)) return;
                }

                Tetikle(CiftTiklandi);
            }

            private void Tetikle(EventHandler<Kayit> olay)
            {
                if (olay != null) olay(this, _kayit);
            }

            // -------------------- Cizim --------------------

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                try
                {
                    Tema.CizimKalitesi(g);

                    using (var firca = new SolidBrush(BackColor))
                        g.FillRectangle(firca, ClientRectangle);

                    var govde = GovdeAlani();
                    if (govde.Width <= 24 || govde.Height <= 12) return;

                    var govdeF = new RectangleF(govde.X, govde.Y, govde.Width, govde.Height);
                    float t = Tema.Yumusat(_t);
                    Color anaRenk = Tema.KayitRengi(_kayit);

                    Tema.KartCiz(g, govdeF, Yaricap, Tema.Karistir(Tema.Kutu, Tema.KutuHover, t), 4, 30);
                    Tema.SolSeritCiz(g, govdeF, SeritGenislik, Yaricap, anaRenk);

                    // Fare uzerindeyken tutar ve rozet, eylem dugmelerine yer acmak icin sola kayar.
                    float kayma = (DugmeBlokGenisligi() + 12f) * t;
                    if (_dugmeAlanlari[0].IsEmpty) kayma = 0f;

                    float icSag = govde.Right - SagBosluk - kayma;
                    float metinSol = govde.X + MetinSol;

                    // 1) Tutar (sag ust)
                    float tutarGenislik = 0f;
                    if (_kayit.FinansalMi)
                    {
                        string tutarMetni = Tema.ParaBicimle(_kayit.Tutar);
                        tutarGenislik = g.MeasureString(tutarMetni, Tema.FontTutar).Width + 2f;
                        float enFazla = Math.Max(48f, govde.Width * 0.42f);
                        if (tutarGenislik > enFazla) tutarGenislik = enFazla;

                        var tutarAlani = new RectangleF(icSag - tutarGenislik, govde.Y + 12f, tutarGenislik, 24f);
                        using (var firca = new SolidBrush(anaRenk))
                            g.DrawString(tutarMetni, Tema.FontTutar, firca, tutarAlani, Tema.SagOrta);
                    }

                    // 2) Durum rozeti (sag alt)
                    float rozetGenislik = 0f;
                    string rozetMetni = Tema.RozetMetni(_kayit);
                    if (!string.IsNullOrEmpty(rozetMetni))
                    {
                        rozetGenislik = g.MeasureString(rozetMetni, Tema.FontMini).Width + 14f;
                        Tema.RozetCiz(g, rozetMetni, Tema.FontMini, anaRenk, Tema.MetinTers,
                                      icSag - rozetGenislik, govde.Y + 48f);
                    }

                    // 3) Sol metin bloku
                    float satir1Genislik = icSag - tutarGenislik - 12f - metinSol;
                    float satir2Genislik = icSag - rozetGenislik - 12f - metinSol;
                    if (satir1Genislik < 24f) satir1Genislik = 24f;
                    if (satir2Genislik < 24f) satir2Genislik = 24f;

                    bool odendi = _kayit.OdendiMi;

                    string ad = Tema.Kisalt(g, _kayit.Ad, Tema.FontGovdeKalin, satir1Genislik);
                    var satir1 = new RectangleF(metinSol, govde.Y + 12f, satir1Genislik, 24f);
                    using (var firca = new SolidBrush(odendi ? Tema.MetinSoluk : Tema.Metin))
                        g.DrawString(ad, Tema.FontGovdeKalin, firca, satir1, Tema.SolOrta);

                    if (odendi && !string.IsNullOrEmpty(ad))
                    {
                        float cizgiEn = g.MeasureString(ad, Tema.FontGovdeKalin).Width - 5f;
                        if (cizgiEn > 2f)
                        {
                            float cizgiY = satir1.Y + satir1.Height / 2f + 1f;
                            using (var kalem = new Pen(Tema.MetinSoluk, 1f))
                                g.DrawLine(kalem, metinSol + 1f, cizgiY, metinSol + 1f + cizgiEn, cizgiY);
                        }
                    }

                    string altBilgi = _kayit.TipEtiketi + " · " + _kayit.DurumEtiketi;
                    if (odendi) altBilgi += " · " + _kayit.OdemeTarihiMetni + " tarihinde";

                    var satir2 = new RectangleF(metinSol, govde.Y + 38f, satir2Genislik, 22f);
                    using (var firca = new SolidBrush(Tema.MetinSoluk))
                        g.DrawString(Tema.Kisalt(g, altBilgi, Tema.FontKucuk, satir2Genislik),
                                     Tema.FontKucuk, firca, satir2, Tema.SolOrta);

                    // 4) Eylem dugmeleri
                    if (t > 0.01f) DugmeleriCiz(g, t);

                    // 5) Secim cercevesi (tek tikla isaretlenen kart)
                    if (_secili)
                        Tema.YuvarlatilmisCerceve(g, govdeF, Yaricap, Tema.MarkaTuruncu, 2f);
                }
                catch
                {
                    // Cizim hatasi kullaniciya gosterilmez; kart bos kalir.
                }
            }

            private void DugmeleriCiz(Graphics g, float t)
            {
                int alfa = (int)Math.Round(255f * t);
                if (alfa < 8) return;

                for (int i = 0; i < DugmeSayisi; i++)
                {
                    var alan = _dugmeAlanlari[i];
                    if (alan.IsEmpty) continue;

                    Color renk = DugmeRengi(i);
                    if (_ustundeki == i) renk = Tema.Koyulastir(renk, 0.14f);

                    using (var golge = new SolidBrush(Tema.Saydam(Tema.MarkaSiyah, (int)(alfa * 0.10f))))
                        g.FillEllipse(golge, alan.X, alan.Y + 1, alan.Width, alan.Height);

                    using (var firca = new SolidBrush(Tema.Saydam(renk, alfa)))
                        g.FillEllipse(firca, alan);

                    var yaziAlani = new RectangleF(alan.X, alan.Y, alan.Width, alan.Height);
                    using (var firca = new SolidBrush(Tema.Saydam(Tema.MetinTers, alfa)))
                        g.DrawString(DugmeSimgesi(i), Tema.FontGovdeKalin, firca, yaziAlani, Tema.OrtaOrta);
                }
            }

            private Color DugmeRengi(int sira)
            {
                switch (sira)
                {
                    case 0: return _kayit.OdendiMi ? Tema.Uyari : Tema.Tamam;
                    case 1: return Tema.Bilgi;
                    default: return Tema.Kritik;
                }
            }

            private string DugmeSimgesi(int sira)
            {
                switch (sira)
                {
                    case 0: return _kayit.OdendiMi ? "↺" : "✓";
                    case 1: return "✎";
                    default: return "✕";
                }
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
    }
}
