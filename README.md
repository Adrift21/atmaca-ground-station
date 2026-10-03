# ATMACA Ground Station – başlangıç paketi

Bu klasör, yer istasyonunun Claude Code ile geliştirilmesi için hazırlandı. Drone olmadan çalışmaya başlamak için gereken her şey burada.

## İçerik
- `CLAUDE.md` – Claude Code'un her oturumda okuyacağı proje özeti: mimari, varlıklar, kurallar, iş sırası
- `docs/RAD.pdf`, `docs/UI_Mockups.pdf` – gereksinimler ve tıklanabilir ekran tasarımları
- `docs/inav-notes.md` – şimdiye kadar doğrulanan INAV bilgileri (script üreteci için)
- `mockups/mockups.html` – arayüzün renk/düzen referansı (tarayıcıda açılır)
- `tools/synthlog.py` – değerleri bilinen sentetik uçuş logları üretir
- `tools/metrics_ref.py` – metriklerin referans (Python) uygulaması = C# motorunun şartnamesi
- `tools/check_truth.py` – referans metrikleri beklenen değerlerle karşılaştırır
- `samples/` – üretilmiş 5 sentetik uçuş + `*.truth.json` beklenen sonuçlar

## Başlarken
1. Bu klasörü yeni bir Git deposunun köküne kopyalayın.
2. Gerekenler: .NET SDK (ABP'nin istediği sürüm), ABP CLI, Docker, Python 3.
3. Kontrol: `cd tools && python synthlog.py ../samples && python check_truth.py ../samples` → `FAILURES: 0`
4. Claude Code'u klasörde başlatıp örneğin şunu yazın:
   „CLAUDE.md'yi oku ve iş sırasının 1. adımını yap: ABP çözüm iskeleti, varlıklar, migration ve mock-up'lardaki örnek veriler.“

## Çözüm (`Atmaca.GroundStation`)
ABP 10.4 katmanlı uygulama şablonu, Blazor Server, LeptonX Lite, EF Core + PostgreSQL, .NET 10.

| Proje | İçerik |
|---|---|
| `src/…Domain.Shared` | enum'lar, sabitler, metrik kataloğu (`Metrics/MetricDefinitions`), `en.json` metinleri |
| `src/…Domain` | varlıklar (`Pilots`, `Fleet`, `Flights`, `TestSessions`, `ParameterSets`), seed (`Data/`) |
| `src/…Application(.Contracts)` | izinler (`GroundStation.*`), liste servisleri, DTO'lar |
| `src/…EntityFrameworkCore` | `GroundStationDbContextModelCreatingExtensions`, migration'lar |
| `src/…Blazor` | `AtmacaLayout` (mock-up düzeni), sayfalar, `wwwroot/atmaca.css` |
| `test/…` | Domain birim testleri, SQLite üzerinde seed + servis testleri |

## Geliştirme ortamında çalıştırma
Gerekenler: .NET 10 SDK, ABP CLI (`dotnet tool install -g Volo.Abp.Studio.Cli`), Node.js, kurulu bir PostgreSQL.

```powershell
abp install-libs                              # istemci kütüphaneleri (wwwroot/libs, Git'te yok)
./etc/scripts/local-db.ps1 start              # özel PostgreSQL cluster: localhost:5433, kullanıcı "atmaca"
dotnet run --project src/Atmaca.GroundStation.DbMigrator   # migration + seed
dotnet run --project src/Atmaca.GroundStation.Blazor       # https://localhost:44307  (admin / 1q2w3E*)
dotnet test test/Atmaca.GroundStation.EntityFrameworkCore.Tests
```

- `local-db.ps1`, kurulu PostgreSQL'in programlarıyla `%LOCALAPPDATA%\AtmacaGroundStation\pgdata` içinde ayrı bir
  cluster açar (yönetici yetkisi gerekmez, kurulu sunucuya dokunmaz) ve bağlantı dizesini Git'e girmeyen
  `appsettings.secrets.json` dosyalarına yazar. Bilgisayar yeniden başlayınca `start` tekrar çalıştırılır.
  Kendi PostgreSQL'inizi kullanmak için bu iki dosyaya `ConnectionStrings:Default` yazmanız yeterli.
- Mock-up'lardaki örnek veriler (pilotlar, setler, oturumlar, uçuş #16–#23) `GroundStation:DemoData:IsEnabled`
  ile kapatılabilir (ortam değişkeni `GroundStation__DemoData__IsEnabled=false`). Demo loglarının orijinal dosyası
  ve telemetrisi yoktur; telemetri adım 3'teki içe aktarıcıyla gelecek.
- Tüm zamanlar veritabanında UTC; arayüz `Abp.Timing.TimeZone` ayarına göre gösterir (varsayılan Europe/Istanbul).

## Uçuş logu yükleme ve analiz (UC-18, UC-19)
- Flights sayfasında veya Dashboard'da “+ Upload log”; tüm yüklemeler “Uploaded logs” sayfasında (yeniden analiz,
  orijinal dosyayı indirme, yanlış yüklemeyi silme).
- **Normalize CSV** (`samples/*.csv` biçimi) bugün tam çalışır: örn. `samples/guest_fence.csv` yükleyin. Bu dosyalarda
  firmware sürümü ve başlangıç saati olmadığı için durum “Analyzed with warnings” olur ve yükleme zamanı kullanılır.
- **INAV blackbox logu** (`.TXT/.BBL/.BFL`) saklanır ama şimdilik “Failed” olur: `blackbox_decode` entegrasyonu ilk
  tezgâh logu gelince (gerçek CSV kolon adları görülünce) yapılacak. Dosya saklandığı için sonra “Analyse again” yeterli.
- Orijinal dosyalar değiştirilmeden BLOB deposunda durur (varsayılan `%LOCALAPPDATA%\AtmacaGroundStation\blobs`,
  ayar: `GroundStation:BlobStorage:BasePath`); SHA-256 ile aynı dosyanın ikinci kez yüklenmesi engellenir ve her yeniden
  analizden önce dosyanın değişmediği kontrol edilir. Başarısız analiz mevcut uçuşları değiştirmez (NFR-R8).
- Analiz katmanı ayrı projede: `src/Atmaca.GroundStation.Analysis` (ABP'siz, saf fonksiyonlar) ve testleri.

## Olaylar ve metrikler (UC-19, SC-2 … SC-6)
- `Analysis/Metrics/FlightMetrics` = `tools/metrics_ref.py`'nin birebir portu (aynı kurallar, aynı 1e-9 toleransı).
  `FlightEvaluator` bir uçuşta hangi kriterin gerçekten test edildiğine karar verir ve sonucu üretir:
  - SC-2 hover: en uzun EASY + ortalanmış çubuk bölümü (≥ 20 s).
  - SC-6 çit: uçuşa bağlı parametre setinin R/H/onay süresiyle. Misafir setlerinde çit hep açık sayılır: R aşılıp
    çit-RTH gelmezse uçuş **Fail**. Sahip setinde çit kapatılmış olabileceği için RTH yoksa değerlendirilmez.
  - SC-5 batarya: yalnız BATTERY-RTH olan uçuşlarda; kalan kapasite % her uçuşta (uçulan bataryanın nominal
    kapasitesiyle, yoksa setin C değeriyle).
  - SC-3 iniş hatası: yalnız RTH ile (ya da RTH → LAND) biten uçuşlarda. SC-4: link kaybı + FAILSAFE-RTH varsa.
  - Sonuç: herhangi bir eşik aşılırsa Fail; değerlendirilemeyen kısım (ör. çit-RTH var ama set yok) veya kayıp
    frame varsa Warnings; eşikli metrik varsa Pass; yoksa Not evaluated. Bulgular log durum mesajında “Flight #n: …”.
- Olay zamanları uçuşun başına (arming) göre saniyedir; telemetri zamanı log zamanıdır (`time_s`).
- Testler: `ReferenceTruthTests` (`check_truth.py` portu, aynı toleranslar), `ReferenceImplementationTests`
  (Python çıktılarıyla 1e-9), `FlightEvaluatorTests`. Kapsam ölçümü:
  `dotnet test test/Atmaca.GroundStation.Analysis.Tests --collect:"XPlat Code Coverage"` (analiz kütüphanesi ≈ %98 satır).

## Uçuş analizi sayfası (UC-20)
- `/flights/{n}`: harita (modlara göre renkli yol, H = home, ✕ = touchdown, çit R ve serbest bırakma R − m
  çemberleri, olay noktaları), 6 grafik (irtifa, eve uzaklık, yer hızı, gerilim, akım, harcanan mAh), metrik paneli,
  olay listesi, notlar/etiketler, kayıt bilgileri.
- Ortak imleç: grafiklerde gezinmek haritadaki imleci taşır; bir olaya ya da haritada yola tıklamak imleci sabitler
  (grafiklerde kırmızı kesikli çizgi). İmleç tamamen tarayıcıda çalışır, sunucuya gidip gelmez.
- Aralık seçimi (20.2): grafikte sürükleyin → tüm grafikler yakınlaşır, yol haritada vurgulanır, istatistikler
  sunucuda **tüm** örneklerden hesaplanır. Çift tık veya “Reset zoom” geri alır.
- Karo sunucusuna ulaşılamazsa (20.0.E1) yol metrik ızgara üzerinde çizilir ve uyarı gösterilir. Karo sağlayıcısı
  `GroundStation:Map` ayarından değiştirilir (`TileUrl`, `Attribution`, `MaxZoom`; örn. sahada kendi karo sunucunuz).
- Log yeniden analiz ediliyorsa (20.0.E2) sayfa uyarı gösterir ve analiz bitince kendini yeniler.
- Performans (NFR-P5): ekrana en fazla ~3000 nokta çizilir (mod değişimleri, olaylar, uç değerler hep korunur);
  metrikler ve aralık istatistikleri tüm örnekleri kullanır. 50.000 örneklik bir log: yükleme + analiz ≈ 1,3 s,
  sayfa < 1 s. Telemetri PostgreSQL'e `COPY` ile yazılır (`EfCoreTelemetrySampleWriter`), çünkü ABP'nin varlık başına
  yayınladığı olay 50.000 örnekte dakikalar sürüyordu.
- Kütüphaneler: Leaflet 1.9 (BSD-2-Clause) ve uPlot 1.6 (MIT), `abp install-libs` ile `wwwroot/libs` içine kopyalanır.
  ApexCharts kullanılmadı: artık açık kaynak değil (gelir/bütçe sınırlı topluluk lisansı, ürüne gömmek için ücretli
  OEM lisansı), bu da NFR-L6 ile çelişir.

## Hesaplar, roller, pilotlar
- İki rol: **Administrator** (ABP'nin `admin` rolü, tüm izinler) ve **Analyst** (uçuşlar, analiz, oturumlar, dışa aktarma;
  parametre setleri salt okunur). İzinler `Domain.Shared/Permissions/GroundStationPermissions.cs` içinde.
- Demo hesapları: `kaan`, `umut` (Administrator), `ali`, `supervisor` (Analyst), `test` (pasif); geçici şifre `1q2w3E*`.
  Geçici şifreyle giren kullanıcı, kendi şifresini “My account” sayfasında belirleyene kadar uygulamayı kullanamaz
  (UC-16 16.2). ABP'nin `ShouldChangePasswordOnNextLogin` bayrağı **kullanılmaz**: açık kaynak ABP bu bayrakta girişi
  reddediyor ve şifre değiştirme ekranı ticari modülde (bkz. `Identity/TemporaryPasswordExtensions.cs`).
- Son aktif Administrator pasifleştirilemez, rolü düşürülemez, silinemez (ABP'nin kendi kullanıcı API'si dahil);
  kimse kendi hesabını silemez.
- 5 hatalı girişte hesap 5 dakika kilitlenir; kendi kendine kayıt kapalı.
- Pilotlar numaralıdır (numara hiç tekrar verilmez); misafir pilota yalnızca misafir profili ve misafir seti atanabilir.
- **Silme** (kullanıcı ve pilot) yumuşak silmedir: kayıt listelerden ve seçimlerden kalkar, geçmiş kayıtlar (uçuşlar,
  yüklenen loglar, scriptler) kimin uçurduğunu/yüklediğini göstermeye devam eder. Silinen pilotlar Pilotlar sayfasında
  “Show deleted pilots” ile görülür; uçuş filtresinde “(deleted)” ekiyle kalır.
- **Erase personal data** ise KVKK silme talebi içindir (UC-17): ad, SHGM kaydı ve rıza silinir, uçuşlar “Pilot #n”
  olur; silinmiş pilotlar için de çalışır. Veri rızası olmayan pilotun uçuşları da “Pilot #n” olarak görünür.
- Üretim için OpenIddict sertifikası: `dotnet dev-certs https -v -ep openiddict.pfx -p <parola>` (bkz. ABP belgeleri).
