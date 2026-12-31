<p align="center">
  <img src="src/PixForge.App/Assets/kimg-logo.svg" alt="Kimg Resizer Logo" width="136" height="136" />
</p>

<h1 align="center">Kimg Resizer</h1>

<p align="center">
  Batch image resizer, pad-to-square tool, WebP / AVIF converter, and EXIF / AI trace cleaner for Windows.<br/>
  <em>Windows için toplu görsel boyutlandırma, kareye tamamlama, WebP / AVIF dönüştürme ve EXIF / AI izi temizleme aracı.</em>
</p>

<p align="center">
  <a href="https://github.com/kursatbaydin/kimg-resizer/releases/latest">
    <img src="https://img.shields.io/github/v/release/kursatbaydin/kimg-resizer?style=for-the-badge&color=F49D13&labelColor=202020" alt="Latest Release" />
  </a>
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/license-GPL--3.0-F49D13?style=for-the-badge&labelColor=202020" alt="GPL-3.0 License" />
  </a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-F49D13?style=for-the-badge&labelColor=202020" alt="Windows 10/11 x64" />
  <img src="https://img.shields.io/badge/.NET-10%20WPF-F49D13?style=for-the-badge&labelColor=202020" alt=".NET 10 WPF" />
</p>

<p align="center">
  <a href="https://github.com/kursatbaydin/kimg-resizer/releases/latest"><strong>Download Latest Release (KimgResizer.exe)</strong></a>
  &nbsp;·&nbsp;
  <a href="#english">English</a>
  &nbsp;·&nbsp;
  <a href="#türkçe">Türkçe</a>
</p>

<p align="center">
  <img src="docs/images/kimg-resizer-screenshot.png" alt="Kimg Resizer Dark UI" width="100%" />
</p>

---

## English

### Features
- **Batch resize & pad to square:** Fit while keeping aspect ratio (default), pad to canvas or square (white, black, transparent, auto corner color, custom HEX, inner margin %, auto 1:1 from longest edge), center crop, stretch, or keep original size.
- **Modern format support:** Convert to WebP (lossy and lossless), AVIF, JPEG, PNG, BMP, TIFF, and ICO, with automatic target file size compression (KB) and DPI control.
- **Overwrite in place:** Resize images without changing their original format or extension (including `.jpeg`).
- **EXIF & AI trace cleaner:** Removes EXIF, GPS, XMP, IPTC, JPEG APP11 (JUMBF/C2PA), PNG `caBX`, `tEXt`, `iTXt` (`parameters`, `prompt`, `workflow`), and WebP/AVIF metadata chunks using clean pixel re-encoding. Auto-orients photos before stripping and converts Display P3/CMYK to clean sRGB.
- **Live preview & verifier:** Instant settings preview, source metadata and AI tag inspector, output `Verify` check, and a post-batch completion dialog showing total size reduction (green) or increase (red) with an `Open Output Folder` button.
- **Bilingual UI (EN / TR):** Defaults to English and remembers the last selected language (`EN` / `TR` button next to the theme toggle).
- **Desktop workflow:** Drag and drop queue, clickable column sorting (natural filename order, pixel dimensions, exact byte size, metadata status), text or PNG watermark, filename masks (`%F`, `%W`, `%H`, `%N`, `%D`), saved profiles, dark anthracite + `#F49D13` gold and light themes, and optional Windows Explorer context menu (`HKCU`, no admin rights needed).

<p align="center">
  <img src="docs/images/kimg-resizer-summary.png" alt="Process Summary and EXIF / AI Trace Verification" width="100%" />
</p>

> **Note:** This tool removes file metadata headers, PNG prompt chunks, and C2PA/JUMBF provenance tags. Invisible watermarks embedded directly into pixel frequencies (such as SynthID) are not file metadata and fall outside metadata stripping.

### Download & Run
1. Download `KimgResizer.exe` from the [Releases](https://github.com/kursatbaydin/kimg-resizer/releases/latest) page.
2. Requires Windows 10/11 (x64) and [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0).
3. Portable single executable, no installation required.

> **Antivirus note:** Because releases are not yet code-signed, security tools with automatic sandboxing (such as COMODO Auto-Containment) may redirect outputs to a sandboxed folder unless the folder containing `KimgResizer.exe` is added to trusted locations.

### Build from Source
Requirements: Windows 10/11 (x64) and **.NET 10 SDK**.

```powershell
# Build & run unit tests
dotnet test tests/PixForge.Tests/PixForge.Tests.csproj -c Release

# Publish portable single-file executable
dotnet publish src/PixForge.App/PixForge.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

---

## Türkçe

### Özellikler
- **Toplu boyutlandırma ve kare tamamlama:** Orantıyı koruyarak içine sığdırma (varsayılan), ortadan kırpma, esnetme, boyutu koruma ve kenarlara boşluk ekleyerek kare veya tuval oluşturma (beyaz, siyah, şeffaf, otomatik köşe rengi, özel HEX, yüzde iç boşluk payı ve en uzun kenardan otomatik 1:1 kare).
- **Modern format desteği:** WebP (kayıplı ve kayıpsız), AVIF, JPEG, PNG, BMP, TIFF ve ICO dönüştürme, hedef KB sınırına göre otomatik kalite ayarı ve DPI değiştirme.
- **Formatı koruyup yerinde üzerine yazma:** İstenirse görselin kendi uzantısını (`.jpeg` dahil) bozmadan mevcut dosyanın üzerine yazar.
- **EXIF ve AI izi temizliği:** EXIF, GPS, XMP, IPTC, JPEG APP11 (JUMBF/C2PA), PNG `caBX`, `tEXt`, `iTXt` (`parameters`, `prompt`, `workflow`) ve WebP/AVIF etiket kutularını kaldırır. Varsayılan modda ham RGB/RGBA piksellerden sıfırdan yeni dosya oluşturur, EXIF yönünü silmeden önce düzeltir ve Display P3/CMYK renklerini sRGB uzayına çevirir.
- **Canlı önizleme ve doğrulama:** Seçili görselde anlık ayar önizlemesi, kaynak dosyanın metadata ve AI izi dökümü, işlem sonrası çıktıyı tekrar tarayan `Doğrula` aracı ve boyut düşüşünü (yeşil) veya artışını (kırmızı) gösteren sonuç penceresi.
- **İki dilli arayüz (EN / TR):** Varsayılan dil İngilizcedir; tema düğmesinin yanındaki `EN` / `TR` düğmesiyle Türkçe veya İngilizceye geçilir ve son seçim hatırlanır.
- **Hızlı toplu kullanım:** Sürükle bırak kuyruğu, tıklanabilir sütun sıralaması (`Dosya Adı` sayısal doğal sıralama, `Ölçü`, `Boyut` byte bazlı, `EXIF / AI İzi`, `Durum`), metin veya logo PNG filigranı, `%F`, `%W`, `%H`, `%N`, `%D` dosya adı şablonları, hazır ve özel profiller, koyu antrasit + `#F49D13` altın veya açık tema ve yönetici izinsiz Windows sağ tık menüsü (`HKCU`).

> **Not:** Bu araç dosya başlıklarındaki ve chunk kutularındaki metadata, PNG prompt ve C2PA/JUMBF izlerini temizler. SynthID gibi doğrudan piksel frekanslarına gömülen görünmez filigranlar dosya metadatası olmadığı için bu işlemin kapsamı dışındadır.

### Kurulum (Hazır Uygulama)
1. [Releases](https://github.com/kursatbaydin/kimg-resizer/releases/latest) bölümünden son sürümü (`KimgResizer.exe`) indirin.
2. Bilgisayarınızda [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) yüklü olması gerekir.
3. Kurulum gerekmez; `KimgResizer.exe` doğrudan taşınabilir olarak çalışır.

## License / Lisans

Licensed under the **GNU General Public License v3.0 (GPLv3)**. See [LICENSE](LICENSE) for full details.

Bu proje **GNU General Public License v3.0 (GPLv3)** ile lisanslanmıştır. Ayrıntılar için [LICENSE](LICENSE) dosyasına bakın. Kodu incelemek ve değiştirmek serbesttir; ancak dağıtan herkes aynı açık kaynak lisansıyla kaynak kodunu paylaşmak zorundadır, kapalı kaynak olarak paketlenip satılamaz.
