using System;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using FinansTakip.Core;
using FinansTakip.Forms;

namespace FinansTakip
{
    internal static class Program
    {
        private static Mutex _tekOrnek;

        [STAThread]
        private static void Main()
        {
            // --- Turkce bicimlendirme her yerde gecerli olsun ---
            var kultur = CultureInfo.GetCultureInfo("tr-TR");
            CultureInfo.DefaultThreadCurrentCulture = kultur;
            CultureInfo.DefaultThreadCurrentUICulture = kultur;
            Thread.CurrentThread.CurrentCulture = kultur;
            Thread.CurrentThread.CurrentUICulture = kultur;

            // --- Beklenmeyen hatalar programi kapatmasin ---
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => HatayiBildir("Arayüz", e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => HatayiBildir("Sistem", e.ExceptionObject as Exception);

            ApplicationConfiguration.Initialize();

            // --- Ayni veritabanina iki kopyanin yazmasini engelle ---
            bool yeni;
            _tekOrnek = new Mutex(true, "Global\\FinansTakip_TekOrnek", out yeni);
            if (!yeni)
            {
                MessageBox.Show(
                    "Acme Finans Takip zaten açık.\n\nGörev çubuğundaki açık pencereyi kullanabilirsiniz.",
                    "Acme Finans Takip",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // --- Veritabanini kur ---
            if (!Veritabani.Hazirla())
            {
                MessageBox.Show(
                    "Veri dosyası açılamadı.\n\n" + Veritabani.SonHata +
                    "\n\nProgramın bulunduğu klasöre yazma izni olduğundan emin olun " +
                    "(örneğin Program Files yerine Masaüstü veya bir USB bellek kullanın).",
                    "Acme Finans Takip - Veri Hatası",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                HatayiBildir("Başlangıç", ex);
            }
            finally
            {
                try { _tekOrnek.ReleaseMutex(); } catch { }
                _tekOrnek?.Dispose();
            }
        }

        private static void HatayiBildir(string nerede, Exception ex)
        {
            Veritabani.Hata(nerede, ex);
            try
            {
                MessageBox.Show(
                    "Beklenmeyen bir durum oluştu, ancak programınız çalışmaya devam ediyor.\n\n" +
                    "Ayrıntı: " + (ex == null ? "bilinmiyor" : ex.Message) +
                    "\n\nTeknik kayıt: hata_kaydi.log",
                    "Acme Finans Takip",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch { }
        }
    }
}
