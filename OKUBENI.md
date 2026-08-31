# ACME FİNANS TAKİP

Çek, senet, ödeme ve günlük notlarınızı tek ekranda takip eden, **kurulum derdi olmayan**,
**tamamen çevrimdışı** masaüstü asistanı.

---

## 1. Kurulum — tek dosya, tek tık

Masaüstünüzdeki **`FinansTakip-Setup.exe`** dosyasına çift tıklayın. Hepsi bu.

Kurulum kendiliğinden başlar, başka hiçbir şeye tıklamanız gerekmez:

1. Program `%LOCALAPPDATA%\FinansTakip` klasörüne açılır
2. Masaüstüne ve Başlat Menüsü'ne kısayol koyulur
3. Uygulama kendiliğinden açılır

> **Yönetici şifresi istemez.** `Program Files` yerine kullanıcı klasörüne kurulduğu için
> hem izin sorunu çıkmaz hem de veri dosyası sorunsuz oluşur.

**Zaten kuruluysa** yeni Setup'ı çalıştırmak programı günceller — `FinansTakip.db`
dosyanıza ve `Yedekler` klasörünüze **dokunmaz.**

**Kaldırmak için** kurulum klasöründeki `Kaldir.bat` dosyasını çalıştırın. Verileriniz
silinmez, `Masaüstü\FinansTakip-Veri` klasörüne taşınır.

### Geliştirici tarafı

| Ne yapmak istiyorum | Ne yapmalıyım |
|---|---|
| Kaynak koddan çalıştırmak | `CALISTIR.bat` |
| Setup paketini yeniden üretmek | `PAKETLE.bat` |
| Sadece taşınabilir EXE üretmek | `YAYINLA.bat` |

`PAKETLE.bat` uygulamayı yayınlar, Setup'ın içine gömer ve bitmiş
`FinansTakip-Setup.exe` dosyasını hem proje klasörüne hem masaüstüne bırakır.

---

## 2. Günlük kullanım

### Takvim

- **Bir güne TEK TIKLA** → o günü seçersiniz. Sağ üstteki **Yeni Kayıt** düğmesi artık
  o güne kayıt ekler (düğmenin üzerinde seçili tarih yazar).
- **Bir güne ÇİFT TIKLA** → **Gün Detayı** penceresi açılır: o günün *bütün* kayıtları,
  tamamlananlar dahil. Buradan düzenleyebilir, silebilir, ödendi işaretleyebilir,
  önceki/sonraki güne geçebilirsiniz.
- **Bir kayda SAĞ TIKLA** → Gün detayını aç / Düzenle / Ödendi işaretle / Sil menüsü.

### Kayıt eklemek

**Yeni Kayıt** penceresinde sırayla:

1. **Ne kaydediyorsunuz?** → Çek / Senet / Ödeme / Not
2. **Vade / Tarih**
3. **Açıklama** → kimden, kime, ne için
4. **Tutar** → Not türünde bu alan gizlenir
5. **Bu ödeme yapıldı / tahsil edildi** → işaretlerseniz *ödendiği tarihi* de seçebilirsiniz
   ve kayıt kaydedildiğinde doğrudan **Arşiv**'e gider

### Arşiv

Ödendi/tamamlandı işaretlediğiniz her kayıt **takvimden kalkar ve Arşiv'e düşer**.
Takviminiz yalnızca sizi hâlâ ilgilendiren işlerle dolu kalır.

Üst şeritteki **Arşiv** düğmesi (yanındaki sayı arşivdeki kayıt adedini gösterir) uzun bir
tablo açar:

| Vade Tarihi | Ödendiği Tarih | Tür | Açıklama | Tutar | Kapanış | Durum |
|---|---|---|---|---|---|---|

- **Kapanış** sütunu işi vadesinden kaç gün önce/sonra kapattığınızı söyler
  (*1 gün erken* yeşil, *3 gün geç* kırmızı).
- Tarih aralığı, tür ve açıklama araması ile filtreleyebilirsiniz.
- Sütun başlığına tıklayarak sıralarsınız.
- Altta kayıt sayısı, toplam tutar ve seçili satırın tutarı görünür.
- **Düzenle**, **Arşivden Çıkar** (kayıt tekrar bekleyenlere döner) ve **Sil** düğmeleri vardır.
- **Excel'e Aktar (CSV)** ile tüm liste Excel'in doğrudan açabildiği bir dosyaya çıkar.

### Bildirim merkezi

Üst şeritteki **çan** simgesi okunmamış bildirim sayısını gösterir. Tıklayınca sağdan
bildirim paneli kayar.

Program şu durumlarda kendiliğinden bildirim üretir:

| Ne zaman | Önem |
|---|---|
| Vadesine **10 / 7 gün** kaldı | Bilgi |
| Vadesine **3 gün / 1 gün** kaldı | Uyarı |
| **Bugün** vadesi geldi | Kritik |
| Vade **geçti** (her gün yeniden hatırlatır) | Kritik |
| Kayıt eklendi / güncellendi / silindi | Bilgi |
| Kayıt arşive taşındı | Bilgi |
| Otomatik yedek alındı ya da alınamadı | Bilgi / Uyarı |

Aynı kayıt için aynı eşik **iki kez bildirilmez**. Sekiz taneden fazla gecikmiş kayıt varsa
tek tek değil, tek bir özet bildirim gelir. Önemli bildirimler ayrıca sağ alt köşede
kendiliğinden kapanan balon olarak belirir.

Bildirime tıklayınca ilgili kaydın gününe gidilir.

### Klavye kısayolları

| Tuş | İşlev |
|---|---|
| `Ctrl + N` | Seçili güne yeni kayıt |
| `Ctrl + D` / `Enter` | Seçili günün detayını aç |
| `Ctrl + A` | Arşiv |
| `Ctrl + J` | Bildirim panelini aç/kapat |
| `← / →` · `PageUp / PageDown` | Önceki / sonraki ay |
| `Home` · `Ctrl + T` | Bugüne dön |
| `F5` | Ekranı tazele |
| `Ctrl + B` | Seçtiğiniz konuma elle yedek al |
| `Esc` | Bildirim panelini kapat / seçimi kaldır |

---

## 3. Renklerin anlamı

| Renk | Anlamı |
|---|---|
| 🔴 Koyu kırmızı | **Gecikmiş** — vadesi geçmiş, hâlâ kapanmamış |
| 🔴 Mercan kırmızısı | **Acil** — vadesine 3 gün veya daha az kaldı |
| 🟠 Amber | **Yaklaşıyor** — vadesine 4–10 gün kaldı |
| ⚪ Gri | **Uzak vade** — 10 günden uzak |
| 🟢 Nane yeşili | **Tamamlandı / ödendi** (arşivde) |
| 🔵 Bebek mavisi | **Not / hatırlatıcı** |
| 🟡 Altın çerçeve | **Bugün** |

Program açıkken gece 00:00'ı geçtiğinde kendini tazeler; vadesi yaklaşan kayıtların rengi
kendiliğinden koyulaşır ve yeni bildirimler düşer. Bir şey yapmanıza gerek yoktur.

---

## 4. Verileriniz ve yedekler

Tüm veriler programın yanındaki **`FinansTakip.db`** dosyasındadır.
İnternet kullanılmaz, hiçbir veri dışarı çıkmaz. Sunucu, kullanıcı adı, şifre, port yoktur.

### Otomatik yedekleme

**Her kayıt ekleme, düzenleme, silme ve ödeme işleminden sonra program kendini yedekler.**

- Yedekler `Yedekler\` klasörüne `FinansTakip-20260821-143205.db` biçiminde yazılır
- Son **40** yedek saklanır, daha eskiler kendiliğinden silinir
- Yedek, SQLite'ın `VACUUM INTO` komutuyla alınır — yani yazma sırasında bile **tutarlı** bir
  anlık görüntüdür, yarım kalmış dosya oluşmaz
- Arka planda alınır, programı bekletmez; hızlı ardışık işlemler tek yedeğe birleşir
- Alt şeritte "Otomatik yedek: 14:32 · 12 yedek" yazar; **bu yazıya tıklayınca yedek klasörü açılır**

Ayrıca `Ctrl + B` ile istediğiniz konuma (USB bellek, ağ sürücüsü) elle yedek alabilirsiniz.

Bir sorun olursa program çökmez; teknik ayrıntı `hata_kaydi.log` dosyasına yazılır.

---

## 5. Teknik bilgi (geliştirici notu)

| | |
|---|---|
| Platform | .NET 8 · Windows Forms (`net8.0-windows`) |
| Veri katmanı | `Microsoft.Data.Sqlite` — saf ADO.NET, Entity Framework yok |
| SQLite | `SQLitePCLRaw.bundle_e_sqlite3` 3.0.5 açıkça sabitlendi (2.1.11'deki GHSA-2m69-gcr7-jv3q açığı için) |
| Şema | `Kayitlar` · `Bildirimler` · `Ayarlar` — açılışta kendini kurar ve yükseltir |
| Journal modu | `DELETE` — tek `.db` dosyası kalsın diye (WAL kapalı, USB için güvenli) |
| Arayüz | Designer dosyası yok; tüm arayüz elle kodlanmış, özel GDI+ çizim |
| Yayın | Self-contained · single-file · win-x64 (hedefte .NET gerekmez) |
| Kurulum | Uygulamayı gömen ayrı WinForms sihirbazı → tek `Setup.exe` |

### Klasör yapısı

```
FinansTakip/
├─ FinansTakip.csproj
├─ Program.cs                  Giriş, tr-TR kültür, tek örnek kilidi, global hata yakalama
├─ Core/
│  ├─ Kayit.cs                 Veri modeli, tip/durum sabitleri, arşiv filtresi
│  ├─ Tema.cs                  Tek renk/tipografi/GDI+ kaynağı
│  ├─ Veritabani.cs            SQLite veri katmanı + şema yükseltme + CSV
│  ├─ Bildirim.cs              Bildirim modeli ve üretim motoru
│  ├─ Yedekleyici.cs           Otomatik yedek motoru (debounce + rotasyon)
│  └─ Varliklar.cs             Gömülü logo ve ikon
├─ Controls/
│  ├─ DayBox.cs                Takvim gün kutusu (gölge + hover animasyonu)
│  ├─ YaklasanKart.cs          Sağ panel kartı + grup başlığı
│  ├─ BildirimZili.cs          Rozetli çan (elle çizilmiş, sallanma animasyonu)
│  ├─ BildirimSatiri.cs        Bildirim satırı
│  ├─ BildirimPaneli.cs        Sağdan kayan bildirim merkezi
│  └─ AkanBildirim.cs          Sağ alt köşe balon bildirimi
├─ Forms/
│  ├─ MainForm.cs              Ana ekran: takvim, sağ panel, durum şeridi
│  ├─ GunDetayFormu.cs         Bir günün tüm kayıtları
│  ├─ VeriGirisFormu.cs        Kayıt ekleme/düzenleme
│  └─ ArsivFormu.cs            Tamamlananların tam dökümü
├─ Kurulum/                    Ayrı proje → Setup.exe
├─ Assets/                     Logo (png) ve uygulama ikonu (ico)
├─ CALISTIR.bat · YAYINLA.bat · PAKETLE.bat
```

Renk, font veya ölçü değiştirmek isterseniz **yalnızca `Core/Tema.cs`** dosyasına dokunun;
tüm arayüz renklerini oradan alır.

---

© ACME MÜHENDİSLİK
