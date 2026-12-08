<div align="center">

# Egehan

**Bir projenin soğuk `git log` geçmişini yaşayan bir kroniğe dönüştürür — çevrimdışı, deterministik, API anahtarı yok.**

[![Lisans: MIT](https://img.shields.io/badge/License-MIT-black.svg)](LICENSE)
[![Node](https://img.shields.io/badge/node-%3E%3D20.12-black.svg)](package.json)
[![.NET](https://img.shields.io/badge/.NET-8%20%7C%2010-black.svg)](packages/dotnet-tool)

[English](README.md) · [Mimari](docs/ARCHITECTURE.md) · [Katkı](CONTRIBUTING.md)

</div>

---

Her deponun içinde zaten bir hikaye vardır: bir yarış koşulunun sabaha karşı nihayet köşeye sıkıştırıldığı
gece, her şeyin aynı hafta bozulduğu dönem, bin satır silip projeyi daha iyi hâle getiren commit. `git log`
bunların hepsini kaydeder ve hiçbirini anlatmaz.

Egehan bu geçmişi okur ve hikayeyi yazar: commit'leyebileceğiniz bir Markdown kroniği ve her yerde
açılabilen, tek dosyalık interaktif bir HTML zaman tüneli. Tamamen sizin makinenizde çalışır — **yapay
zeka yok, API anahtarı yok, ağ erişimi yok** — ve aynı commit her zaman aynı cümleyi üretir.

## Kurulum

| Nerede çalışıyorsunuz               | Nasıl kurulur                                                                                                                                                                                      |
| ----------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **VS Code**                         | [VS Code Marketplace'te Egehan](https://marketplace.visualstudio.com/items?itemName=bedirhangurler.egehan-vscode), ya da Extensions panelinde "Egehan" diye aratın                                 |
| **Visual Studio 2022 / 2026**       | [Visual Studio Marketplace'te Egehan](https://marketplace.visualstudio.com/items?itemName=bedirhangurler.EgehanVisualStudio), ya da **Extensions → Manage Extensions** içinde "Egehan" diye aratın |
| **Herhangi bir terminal, Node ile** | `npx egehan` — [npm](https://www.npmjs.com/package/egehan)                                                                                                                                         |
| **Herhangi bir terminal, .NET ile** | `dotnet tool install -g Egehan.Cli` — [NuGet](https://www.nuget.org/packages/Egehan.Cli)                                                                                                           |

Editörlerde projenin yaşı ve commit sayısı durum çubuğunda görünür; üzerine tıklayınca zaman tüneli
açılır.

## Neden yapay zeka yok

Bir hatıra on yıl sonra da, uçakta da, hiçbir yere yüklenmesine izin verilmeyen bir depoda da çalışmalı.
Bu yüzden anlatım bir model değil, commit verisi üzerinde çalışan bir kural motorudur:

- **Deterministik.** Seçilen cümle `parseInt(sha[0..8], 16) % kalıpSayısı` ile belirlenir. Aracı tekrar
  çalıştırmak geçmişi yeniden yazmaz; üretilen dosyalar temiz ve gözden geçirilebilir diff verir.
- **Çevrimdışı.** Hiçbir istek atılmaz. Deponuza dair hiçbir şey makinenizden çıkmaz.
- **Varsayılan olarak gizli.** Yazar e-posta adresleri, kimse kazara yayınlayamadan önce üretilen
  dosyalardan maskelenir.
- **Denetlenebilir.** Tüm eşik değerleri kodun içine dağılmış hâlde değil, tek bir okunabilir JSON
  dosyasında durur.

## Ne üretir

**Sınıflandırılmış ve anlatılmış bir geçmiş.** Her commit altı bölümden birine yerleşir — `Doğuş`,
`İlk Adımlar`, `Büyüme Sancıları`, `Gece Mesaisi`, `Dönüm Noktası`, `Olgunlaşma` — ve üç tondan biriyle
(`poetic`, `minimalist`, `humorous`) Türkçe veya İngilizce anlatılır.

```text
Ham:     fix: token refresh race condition   (2026-03-14 03:18, 4 dosya, +85/-42)

Poetik:  14 Mart gecesi saat 03:18 sularında, herkes uyurken 4 dosyada titiz bir
         çalışma yapıldı; «token refresh race condition» ile sistemin nefesi düzeltildi.
```

**Geliştirici Nabzı.** Kodlama kronotipi (Gece Kuşu, Sabah Mimarı, …), en verimli gün ve saat, üretilen
koda karşı iyileştirilen kod oranı ve en uzun kesintisiz commit seriniz.

**Tek dosyada iki dil.** HTML zaman tüneli hikayeyi hem Türkçe hem İngilizce taşır; başlığındaki
`TR | EN` düğmesiyle dil değişir. Olgular bir kez saklanır, yalnızca anlatım iki kez yazılır — okuyan
dilini seçer, kimsenin dosyayı yeniden üretmesi gerekmez.

**Yaşayan bir kronik.** Bir kez `egehan hook install` dersiniz; sonraki her commit hikayeyi sessizce
günceller. VS Code ve Visual Studio'da durum çubuğu nabzı görünür tutar, dönüm noktaları kendini duyurur.

Üretilmiş bir örnek [docs/example-chronicle.md](docs/example-chronicle.md) dosyasında duruyor — uyum
fixture'ından aracın kendisi tarafından üretiliyor, yani her zaman güncel motorun gerçek çıktısıdır.

## Nasıl görünüyor

<p align="center">
  <img src="docs/media/chronicle-dark.jpg" alt="Kroniğin Geliştirici Nabzı: istatistik kutucukları, saat ve gün histogramları, aylık etkinlik ve kategori dağılımı." width="820">
</p>

Zaman tüneli her commit'i projenin kendi dilinde ve tonunda anlatıyor, bölümlere ayırarak:

<p align="center">
  <img src="docs/media/timeline-dark.jpg" alt="Zaman tüneli: «Temeller Atılırken» ve «Taşın Yerine Oturduğu An» başlıklı bölümler; her commit bir cümleyle, tarihi, sha'sı, yazarı ve satır sayılarıyla." width="820">
</p>

Sayfanın altında mühürlü zaman kapsülü geri sayıyor — ve geri sayımın bir ritüel, parolanın ise
kilidin kendisi olduğunu açıkça söylüyor:

<p align="center">
  <img src="docs/media/capsule-dark.jpg" alt="Zaman kapsülü bölümü: 6280 günlük geri sayım ve mesajı koruyan şeyin parola olduğunu anlatan not." width="820">
</p>

Açık ve koyu tema birlikte geliyor; sayfa, okuyucu aksini seçmedikçe sistem ayarını izliyor:

<p align="center">
  <img src="docs/media/chronicle-light.jpg" alt="Aynı sayfanın açık temalı hâli." width="820">
</p>

## Projenin durumu

Egehan fazlar hâlinde geliştiriliyor. Bu tablo her fazın dürüst durumudur; hiçbir şey testleri yazılmadan
"bitti" olarak işaretlenmez.

| Faz | Teslim                                                                             | Durum                       |
| --- | ---------------------------------------------------------------------------------- | --------------------------- |
| 1   | `core-spec` — rapor şeması, motor kuralları, anlatı sözlükleri, uyum fixture'ları  | **bitti**                   |
| 1   | `egehan` npm CLI — git okuyucu, hikaye motoru, Markdown üreteci, Geliştirici Nabzı | **bitti**                   |
| 1   | `egehan-book.html` — tek dosyalık interaktif zaman tüneli, saf SVG, çevrimdışı     | **bitti**                   |
| 1   | `egehan capsule` — parolayla mühürlenen, tarayıcıda Web Crypto ile açılan mesaj    | **bitti**                   |
| 1   | `egehan hook install` — kendini güncel tutan kronik                                | **bitti**                   |
| 2   | VS Code eklentisi — durum çubuğu, zaman tüneli paneli, dönüm noktası bildirimleri  | **bitti**                   |
| 3   | `Egehan.Core` — .NET motoru, Node motorunun fixture'larına karşı kanıtlandı        | **bitti**                   |
| 3   | `Egehan.Cli` — NuGet global tool (`net8.0` + `net10.0`)                            | **bitti**                   |
| 4   | Visual Studio 2022+ eklentisi — aynı üç davranış, `Egehan.Core` üzerinde           | **yazıldı** — aşağıya bakın |

### Visual Studio eklentisi ve "yazıldı" ne demek

`extensions/visual-studio`, VS Code eklentisinin davranışının öteki motor üzerindeki hâli: durum
çubuğu girdisi, belge sekmesinde zaman tüneli, dönüm noktası bildirimleri ve **Uzantılar → Egehan**
altında aynı komutlar. `Egehan.Core`'u — motorun `netstandard2.0` derlemesini — süreç içinde yükler;
böylece IDE'nin gösterdiği ile git kancasının yazdığı birbirinden ayrışamaz.

Tabloda bilerek **bitti** değil **yazıldı** yazıyor. Eklentinin karar veren her parçası test edildi,
yüklediği motor da .NET Framework'ün kendisinde Node motorunun fixture'larına karşı sınanıyor. Ama bir
VSIX yalnızca Windows'ta paketlenebilir ve yalnızca Visual Studio'nun içinde _çalıştırılabilir_; bu
proje ise ikisi de olmayan bir makineden yürütülüyor. CI `.vsix` dosyasını derliyor ve içinde ne
taşıdığını denetliyor; onu ilk kuran kişi, çalışırken gören ilk kişi olacak. Bu yüzden dosya her
GitHub sürümüne ekleniyor ve Marketplace'e, bir kez açılıp denendikten sonra elle yükleniyor —
bkz. [docs/YAYINLAMA.md](docs/YAYINLAMA.md).

## Komut sözleşmesi

Node CLI ve .NET aracı aynı yüzeyi sunar; React önyüzü ve .NET arka ucu olan bir ekip iki ayrı araç
öğrenmek zorunda kalmamalı:

```bash
egehan init                                  # etkileşimli kurulum, .egehanrc.json yazar
egehan generate --format both                # EGEHAN.md + egehan-chronicle.html
egehan generate --since v1.0.0 --output docs # kendine ait bir bölüm
egehan hook install                          # kroniği her commit'te güncel tut
egehan hook status                           # kancalar nerede, sahibi kim
egehan hook uninstall                        # kaldır, diğer kancalarına dokunma
egehan stats                                 # Geliştirici Nabzı, terminalde
egehan capsule --unlock-date 2044-02-01      # parolayla mühürlenmiş, geleceğe mektup
```

## Depo yapısı

```text
packages/core-spec     # yalnızca veri: şema, kurallar, sözlükler, HTML şablonu, fixture'lar
packages/node-cli      # `egehan` npm paketi
packages/dotnet-tool   # Egehan.Core + Egehan.Cli (NuGet global tool)
extensions/            # VS Code eklentisi ve Visual Studio VSIX
docs/ARCHITECTURE.md   # yukarıdakilerin ardındaki kararlar ve gerekçeleri
```

Kurallar ve anlatı kalıpları `core-spec` içinde **kod değil, veri** olarak durur; böylece iki motordan
biri sessizce spesifikasyona dönüşüp diğeri geride kalamaz. Gerekçesi:
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Kendi dilinizi ekleme

`core-spec/dictionary/` her dil için bir JSON dosyası tutar. `narratives.en.json` dosyasını kopyalayın,
çevirin, `npm run spec:validate` komutunu çalıştırın; her iki motor da hiçbir kod değişikliği olmadan
dilinizi tanır. Doğrulayıcı, yapısı referanstan sapan ya da motorun sağlamadığı bir değişkeni kullanan
dosyaları reddeder.

## Zaman kapsülü hakkında

`egehan capsule` bir mesajı parolayla şifreler (PBKDF2-SHA-256, 600.000 iterasyon → AES-256-GCM) ve HTML
zaman tüneli açılma tarihine geri sayar. Bunun ne anlama geldiği konusunda net olalım: **geri sayım bir
ritüel, parola ise kilidin kendisidir.** Şifreli metin, yayınlayabileceğiniz bir dosyanın içinde seyahat
eder; dolayısıyla dosyanın kendi başına çözebildiği her şeyi, onu okuyan herkes de çözebilir. Parolasız
bir kapsül modunun hiç var olmamasının sebebi tam olarak budur. Kapsül dosyaları varsayılan olarak git
tarafından izlenmez.

## Yayınlama

Üç paketi de tek etiketle yayınlama adımları: [docs/YAYINLAMA.md](docs/YAYINLAMA.md)

## Lisans

MIT — [LICENSE](LICENSE) dosyasına bakın.
