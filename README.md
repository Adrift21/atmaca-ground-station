# ATMACA Ground Station – başlangıç paketi

Bu klasör, yer istasyonunun Claude Code ile geliştirilmesi için hazırlandı. Drone olmadan çalışmaya başlamak için gereken her şey burada.

## İçerik
- `CLAUDE.md` – Claude Code'un her oturumda okuyacağı proje özeti: mimari, varlıklar, kurallar, iş sırası
- `docs/RAD.pdf` (sürüm 2.0, kaynağı `docs/rad/`), `docs/UI_Mockups.pdf` – gereksinimler ve tıklanabilir ekran tasarımları;
  sürüm 1.0: `docs/RAD-v1.0.pdf`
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
- Yeni bir veritabanında DbMigrator'ın oluşturduğu `admin` de ilk girişte şifresini değiştirmek zorundadır (başlangıç
  şifresi: `GroundStation:InitialPassword`, yoksa `1q2w3E*`; demo hesapları aynı şifreyi alır).

## Docker ile kurulum (sunucu, NFR-K2)
Tüm sistem (PostgreSQL, migrator, uygulama + `blackbox_decode`, harita karo önbelleği, HTTPS proxy, günlük yedek) tek
komutla çalışır. Ayrıntılar, yedekten geri yükleme ve güvenlik notları: [docs/deployment.md](docs/deployment.md).

```sh
sh etc/docker/new-env.sh gs.example.com    # bir kez: rastgele parolalarla .env (Git'e girmez; güvenli bir yerde saklayın)
docker compose up -d --build               # başlat / güncelle
docker compose run --rm --no-deps backup restore-test   # yedeğin geri yüklenebildiğini canlı veriye dokunmadan dener
```

Yedekler bir yöneticinin bilgisayarına alınır ve orada geliştirme kurulumuyla açılabilir (aynı veriler, hesaplar ve
şifreler): `etc/scripts/pull-backups.ps1 -Server <kullanıcı@sunucu>` (SSH, SHA-256 kontrollü), ardından
`etc/scripts/restore-backup.ps1` (yereldeki veritabanı ve log klasörü silinmez, yeniden adlandırılır). Yedekler kişisel
veri içerir: yalnızca BitLocker'lı diskte, bulut klasörü dışında tutulur ve proje sonunda silinir (ayrıntılar
docs/deployment.md).

GitHub Actions (`.github/workflows/ci.yml`) her push'ta tüm testleri çalıştırır, ardından Docker kurulumunu derleyip
başlatır ve kontrol eder (health, giriş sayfası, HTTPS, decoder, yedek + geri yükleme testi, karo önbelleği).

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
- **Hangi set ile değerlendirilir?** Yüklemede varsayılan “Automatic”: her uçuş, o drone için uçuştan önce üretilen son
  script'in set sürümüyle değerlendirilir (drone'da o an yüklü olan; her yeniden analizde yeniden belirlenir). Başka bir
  set yüklüyse formda seçilebilir. Uçuş sayfası hangisinin kullanıldığını yazar. Set ve Pilotlar sayfaları, setin son
  sürümü drone'a henüz yüklenmemişse (script'i üretilmemişse) “not on ATMACA-1” uyarısı gösterir.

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

## Güvenlik parametre setleri ve INAV script'i (UC-23, UC-24)
- **Safety Parameters** → set aç / “+ New set” / “Copy”. Her kayıt yeni bir **sürüm** olur, eski sürümler salt
  okunurdur; yalnız son sürüm düzenlenir. Sete atanmış pilotlar yeni sürüme taşınır. Kopya, kaydedilene kadar
  saklanmaz (SCN-07).
- Doğrulama her değişiklikte ve kayıtta çalışır; ihlal edilen alan kırmızı olur, mesaj alanı, aralığı ve kuralı
  söyler (NFR-U6). Kurallar: `Domain/ParameterSets/SafetyParameterSetValidator.cs`, aralıklar:
  `Domain.Shared/ParameterSets/SafetyParameterLimits.cs`.
- **Suggest k**: aynı drone ve aynı nominal kapasiteli bataryayla uçulmuş, analizde RTH dönüş maliyeti (k) ölçülmüş
  uçuşların medyanı; 3'ten az uçuş varsa önerilmez (23.0.E2). Pencere mock-up'taki gibi uçuş başına RTH mesafesini,
  harcanan şarjı ve k'yı gösterir (analiz üçünü de metrik olarak saklar).
- Misafir setlerinde Easy dikey hız sınırı varsayılan 1 m/s'dir ve “landing speed low” değerini aşamaz (yerinde iniş
  bu hızla yapılır); sahip setinde varsayılan 2 m/s.
- **Generate script**: INAV sürümü + ilk boş logic slot seçilir, set yeniden doğrulanır, sürüme ait şablon
  uygulanır, script kaydedilir (kim/ne zaman), kopyalanır veya `.txt` indirilir; “Show differences” bir önceki
  script'le farkı gösterir. Aynı set sürümü + firmware + slot her zaman bayt bayt aynı script'i üretir (NFR-R9),
  bu yüzden başlıkta üretim zamanı değil, set sürümünün kaydedildiği zaman ve kişi yazar; aynı script ikinci kez
  kaydedilmez.
- Şablonlar sürüme özeldir (NFR-S2): şimdilik yalnız **INAV 9.1.x** (`Domain/ParameterSets/Scripts/Inav91ScriptTemplate.cs`).
  Ayar adları, birimleri, sınırları ve logic-condition kimlikleri INAV 9.1.0 kaynaklarından doğrulandı
  (`docs/inav-notes.md`). Yeni sürüm = yeni şablon sınıfı + golden-file testi.
  - Çit (UC-12): R aşımı 1 s sürerse RTH kanalı (CH8) 2000 µs'e zorlanır, R − m içinde bırakılır; H aşımında drone
    Easy modda çubuklar ortada, gaz düşük tutularak olduğu yerde alçalır ve H − m altında bırakılır.
  - Batarya (UC-11): mAh + k·d > C(1 − r) − L ise 2 s onay + 5 s uyarıdan sonra kilit; eve dönerken de sürer.
    Kritik hücre voltajı 5 s sürerse olduğu yerde iner (dönüşlerden ve RTH anahtarından önce gelir, NFR-R2).
  - İniş düğmesi SE (UC-08): INAV 9.1'de iniş modu olmadığı için script'te; otomatik dönüşü durdurur, iptal edilince
    dönüş devam eder. İnişler Easy modun tırmanma/alçalma sınırıyla yapılır; yere değince iniş algılayıcısı disarm eder.
  - Failsafe sırasında (RC bağlantısı koptuğunda) yerinde alçalmalar durur ve failsafe RTH uçar; bağlantı dönünce
    pilot roll, pitch veya yaw çubuğunu oynatarak kontrolü alır, kilitler hâlâ kuruluysa alçalma sonra devam eder.
  - Easy: ortadaki gaz çubuğu irtifayı tutar (`nav_mc_althold_throttle = MID_STICK`). INAV, NAV POSHOLD seçiliyken
    arm etmediği için script drone disarm iken SB'yi NORMAL'de tutar; pilot SB EASY'deyken arm eder.
  - Logic condition'lar RC kanallarını INAV sırasıyla numaralar: 1 roll, 2 pitch, 3 yaw, **4 throttle** (AETR'de
    alıcı CH3), 5+ = CH5+.
  - Misafir setinde SC anahtarı yok sayılır (çit ve batarya dönüşü kapatılamaz, NFR-R5); sahip setinde SC:
    FENCE ON / OFF / CANCEL (UC-13). Kanal haritası script'in başında ve sayfasında yazar.
  - INAV'da tek RTH irtifası var (`AT_LEAST`): misafir setinde her dönüş en az fence-return irtifasına çıkar, daha
    yüksekteyse irtifasını korur (yolda alçalmaz); sahip setinde RTH irtifası. **RAD'den sapmalar** (bu ve diğer
    adımlar): `docs/rad-deviations.md`.
- Testler: `Domain.Tests/ParameterSets` – kurallar, golden dosyalar (`Scripts/Golden/inav-9.1/*.txt`),
  CLI kısıtları (ASCII, satır ≤ 63 karakter: INAV CLI 64 karakterden sonrasını atar), INAV 9.1 ayar sınırları ve
  `InavLogicSimulator` ile çit, batarya, kritik voltaj, iniş düğmesi ve iptal senaryoları. Golden dosyayı bilerek değiştirmek için:
  `ATMACA_UPDATE_GOLDEN=1 dotnet test test/Atmaca.GroundStation.Domain.Tests` ve farkı inceleyin.
- **SITL kontrolü** (`tools/sitl_paste.py`): INAV Configurator paketindeki `inav_SITL.exe` çalıştırılır, script
  CLI'a yapıştırılır, `logic`/`get` ile geri okunur. Golden script'ler INAV 9.1.0 SITL'de hatasız kabul edildi
  (kaydet + yeniden başlat dahil).
- **SITL uçuş kontrolü** (`tools/sitl_hitl_check.py <script.txt> --sitl <klasör>`): SITL'i başlatır, script'i yükler ve
  sahte bir simülatörle (HITL arayüzü, fizik yok) arm, çit alçalması, RC kaybı/geri dönüşü ve çift ihlal senaryolarını
  gerçek INAV koduyla çalıştırıp kanal değerlerini ve modları yazdırır. Uçuş davranışı yine de pervanesiz tezgâh
  testinde doğrulanmalı (NFR-R7).

## Test oturumları ve başarı kriterleri (UC-22, Tablo 1)
- **Test Sessions** → “+ New session”: ad, tarih ve saat aralığı, saha, gözlemci, kayıtçı, rüzgâr/hamle, sıcaklık,
  kontrol listesi (geçen / kontrol edilen madde) ve hedefler. Hedef ya bir başarı kriteridir (SC-x, metni kriterin
  hedefiyle dolar) ya da serbest görevdir. Oturum “Planned” olarak kaydedilir.
- Oturum sayfası (`/test-sessions/{id}`): koşullar, kişiler (pilotlar bağlı uçuşlardan gelir), hedefler, bağlı uçuşlar,
  notlar. Uçuş bağlama başka oturumdaki uçuşu taşır; “Upload log” yükleme penceresini bu oturum seçili açar. Her hedef
  Passed/Failed işaretlenir, isteğe bağlı olarak oturumun bir uçuşu kanıt gösterilir.
- **Complete session** yalnız açık hedef kalmadıysa çalışır. Tamamlanınca hedef listesi sabitlenir; sonuçlar
  Passed ↔ Failed düzeltilebilir ama Open'a dönmez. **Cancel session** bir gerekçe ister; iptal edilen oturuma uçuş
  bağlanmaz, yüklenmez, sonuç girilmez.
- Ortalama rüzgâr 15 km/h'i geçerse (RAD 1.3) oturum işaretlenir ve uçuşları dashboard kriterlerine sayılmaz (22.0.E1).
- **Dashboard**: zorunlu kriterlerden kaçının geçtiği ve her kriterin son değeri. SC-2…SC-6, SC-8, SC-9 analiz edilmiş
  uçuşlardan hesaplanır: N deneme isteyen kriterde son N deneme sayılır (yeterince geçtiyse Pass, artık
  yetişemiyorsa Fail, yoksa Open). SC-1, SC-7, SC-10, SC-11 logda görünmez; tamamlanmış bir oturumda o kriteri
  adlandıran son hedefin sonucundan alınır. Satıra tıklamak kanıt uçuşunu veya oturumu açar (NFR-U5).
  Kurallar: `Domain/SuccessCriteria/SuccessCriterionEvaluator.cs`, katalog: `Domain.Shared/SuccessCriteria/SuccessCriterion.cs`.
- SC-9 için yükleme sonrası analiz süresi (decode + analiz) loga kaydedilir; bu adımdan önce analiz edilen loglarda
  süre yoktur ve log yeniden analiz edilince ölçülür.
- RAD'den sapmalar (pilotların uçuşlardan alınması, açık “Complete”, deneme tanımları vb.): `docs/rad-deviations.md`
  T1–T9, D1–D9.

## Hesaplar, roller, pilotlar
- İki rol: **Administrator** (ABP'nin `admin` rolü, tüm izinler) ve **Analyst** (uçuşlar, analiz, oturumlar, dışa aktarma;
  parametre setleri salt okunur). İzinler `Domain.Shared/Permissions/GroundStationPermissions.cs` içinde.
- Demo hesapları: `kaan`, `umut` (Administrator), `ali`, `supervisor` (Analyst), `test` (pasif); geçici şifre `1q2w3E*`
  (Docker'da `.env` içindeki `INITIAL_PASSWORD`).
  Geçici şifreyle giren kullanıcı, kendi şifresini “My account” sayfasında belirleyene kadar uygulamayı kullanamaz
  (UC-16 16.2). ABP'nin `ShouldChangePasswordOnNextLogin` bayrağı **kullanılmaz**: açık kaynak ABP bu bayrakta girişi
  reddediyor ve şifre değiştirme ekranı ticari modülde (bkz. `Identity/TemporaryPasswordExtensions.cs`).
- Son aktif Administrator pasifleştirilemez, rolü düşürülemez, silinemez (ABP'nin kendi kullanıcı API'si dahil);
  kimse kendi hesabını silemez.
- 5 hatalı girişte hesap 5 dakika kilitlenir; kendi kendine kayıt kapalı.
- **Forgot password?** Bir yönetici *Settings › Emailing* altında SMTP sunucusu girdiyse (host, gönderen adresi, kullanıcı
  adı/şifre ya da "Use default credentials") e-postayla tek kullanımlık, süreli sıfırlama bağlantısı gider; sayfa her
  adres için aynı yanıtı verir, pasif hesaplara bağlantı gitmez. Sunucu yoksa sayfa mock-up'taki gibi "Ask an
  administrator" der (`Identity/PasswordResetEmail.cs`, `Users/GroundStationAccountAppService.cs`,
  `Blazor/Pages/Account/ForgotPassword.cshtml`).
- Pilotlar numaralıdır (numara hiç tekrar verilmez); misafir pilota yalnızca misafir profili ve misafir seti atanabilir.
- **Silme** (kullanıcı ve pilot) yumuşak silmedir: kayıt listelerden ve seçimlerden kalkar, geçmiş kayıtlar (uçuşlar,
  yüklenen loglar, scriptler) kimin uçurduğunu/yüklediğini göstermeye devam eder. Silinen pilotlar Pilotlar sayfasında
  “Show deleted pilots” ile görülür; uçuş filtresinde “(deleted)” ekiyle kalır.
- **Erase personal data** ise KVKK silme talebi içindir (UC-17): ad, SHGM kaydı ve rıza silinir, uçuşlar “Pilot #n”
  olur; silinmiş pilotlar için de çalışır. Veri rızası olmayan pilotun uçuşları da “Pilot #n” olarak görünür.
- Üretimde (Development dışında) OpenIddict sertifikası ilk açılışta `AuthServer:CertificatePath` yoluna üretilir
  (parola `AuthServer:CertificatePassPhrase`); bu parola ve `StringEncryption:DefaultPassPhrase` yoksa ya da herkesçe
  bilinen bir değerse uygulama açılmaz. `appsettings.json` içinde parola yoktur.
