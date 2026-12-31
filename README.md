<p align="center">
  <img src="src/PixForge.App/Assets/kimg-logo.svg" alt="Kimg Resizer Logo" width="120" height="120" />
</p>

<h1 align="center">Kimg Resizer</h1>

<p align="center">
  Windows için toplu görsel boyutlandırma, kareye tamamlama, WebP / AVIF dönüştürme ve EXIF / AI izi temizleme aracı.<br/>
  <em>Batch image resizer, pad-to-square tool, WebP / AVIF converter, and EXIF / C2PA / AI metadata cleaner for Windows (.NET 10 + WPF + Magick.NET).</em>
</p>

---

## Özellikler

- **Toplu boyutlandırma ve kare tamamlama:** Orantıyı koruyarak içine sığdırma (varsayılan), ortadan kırpma, esnetme, boyutu koruma ve kenarlara boşluk ekleyerek kare veya tuval oluşturma (beyaz, siyah, şeffaf, otomatik köşe rengi, özel HEX, yüzde iç boşluk payı ve en uzun kenardan otomatik 1:1 kare).
- **Modern format desteği:** WebP (kayıplı ve kayıpsız), AVIF, JPEG, PNG, BMP, TIFF ve ICO dönüştürme, hedef KB sınırına göre otomatik kalite ayarı ve DPI değiştirme.
- **Formatı koruyup yerinde üzerine yazma:** İstenirse görselin kendi uzantısını (`.jpeg` dahil) bozmadan mevcut dosyanın üzerine yazar.
- **EXIF ve AI izi temizliği:** EXIF, GPS, XMP, IPTC, JPEG APP11 (JUMBF/C2PA), PNG `caBX`, `tEXt`, `iTXt` (`parameters`, `prompt`, `workflow`) ve WebP/AVIF etiket kutularını kaldırır. Varsayılan modda ham RGB/RGBA piksellerden sıfırdan yeni dosya oluşturur, EXIF yönünü silmeden önce düzeltir ve Display P3/CMYK renklerini sRGB uzayına çevirir.
- **Canlı önizleme ve doğrulama:** Seçili görselde anlık ayar önizlemesi, kaynak dosyanın metadata ve AI izi dökümü, işlem sonrası çıktıyı tekrar tarayan `Doğrula` aracı.
- **Hızlı toplu kullanım:** Sürükle bırak kuyruğu, tıklanabilir sütun sıralaması (`Dosya Adı` sayısal doğal sıralama, `Ölçü`, `Boyut` byte bazlı, `EXIF / AI İzi`, `Durum`), işlem sonrası önceki ve sonraki toplam boyut karşılaştırma penceresi, metin veya logo PNG filigranı, `%F`, `%W`, `%H`, `%N`, `%D` dosya adı şablonları, hazır ve özel profiller, koyu antrasit + `#F49D13` altın veya açık tema.
- **Windows sağ tık menüsü:** `HKCU` kayıt defteri anahtarı üzerinden yönetici izni gerektirmeden Dosya Gezgini sağ tık menüsüne eklenebilir.

> **Not:** Bu araç dosya başlıklarındaki ve chunk kutularındaki metadata, PNG prompt ve C2PA/JUMBF izlerini temizler. SynthID gibi doğrudan piksel frekanslarına gömülen görünmez filigranlar dosya metadatası olmadığı için bu işlemin kapsamı dışındadır.

## Kurulum (Hazır Uygulama)

1. Sağ taraftaki **Releases** bölümünden son sürümü (`KimgResizer.exe`) indirin.
2. Bilgisayarınızda **.NET 10 Desktop Runtime (x64)** yüklü olması gerekir.
3. Kurulum gerekmez; `KimgResizer.exe` doğrudan taşınabilir olarak çalışır.

> **Güvenlik yazılımı notu:** Uygulama henüz kod imzalama sertifikasıyla imzalanmadığı için COMODO gibi otomatik sanal alan (Auto-Containment) kullanan güvenlik programları çıktıları sanal klasöre yönlendirebilir. İsterseniz uygulamayı koyduğunuz klasörü güvenilir dizin listesine ekleyebilirsiniz.

## Kaynak Koddan Derleme ve Test

Gereksinimler: Windows 10/11 (x64) ve **.NET 10 SDK**.

```powershell
# Derleme ve testler
dotnet test tests/PixForge.Tests/PixForge.Tests.csproj -c Release

# Tek dosyalık taşınabilir exe üretimi
dotnet publish src/PixForge.App/PixForge.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

Çıktı dosyası `publish/KimgResizer.exe` konumunda oluşur.

## Lisans

Bu proje **GNU General Public License v3.0 (GPLv3)** ile lisanslanmıştır. Ayrıntılar için [LICENSE](LICENSE) dosyasına bakın.

Bu lisans kapsamında herkes kodu inceleyebilir ve değiştirebilir; ancak programı veya türevlerini dağıtan herkes aynı açık kaynak lisansıyla (GPLv3) kaynak kodunu da paylaşmak zorundadır. Kapalı kaynak olarak paketlenip satılamaz.
