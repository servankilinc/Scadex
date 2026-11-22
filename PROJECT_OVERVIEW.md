# Scadex — Proje Tanıtımı

> Bu dosya, projeye ilk kez bakan bir insana **veya** bir AI agent'ına bağlamı tek seferde
> vermek için yazıldı: sistem ne yapar, hangi kararlar bilinçlidir, bugün ne çalışır,
> sırada ne var. Kod okumadan önce buradan başlayın.
>
> **Çalışma dili Türkçe'dir.** Yorumlar, XML doc'lar, hata mesajları ve dokümanlar Türkçe
> yazılır; sınıf/metot/DTO isimleri İngilizce kalır. Mevcut dosyaları düzenlerken bu ayrımı koruyun.

---

## 1. Scadex nedir?

Scadex, sahadaki bir **SCADA sisteminin üstünde** çalışan, sektörden bağımsız bir
süpervizyon platformudur. Kendisi Modbus/RS485 konuşmaz, seri porta inmez, PLC sürmez.
SCADA ile **HTTP üzerinden, iki yönlü olarak** yalnızca şu üçlüyü değiş tokuş eder:

```
{ otomasyon kimliği, pin adresi (IN7 / OUT5), değer }
```

Projenin kalbindeki fikir şudur:

> **Anlamın kaynağı pano bağlantı şemasıdır.**
> Operatör hangi pinin hangi sensöre gittiğini diyagram editöründe kendisi çizdiği için,
> ham "7 numaralı kanal 1 oldu" verisi ekranda "dış kapı hareket algıladı" olarak
> görüntülenebilir. Bu eşleşme koda gömülmez, veriden okunur — bu yüzden yeni bir cihaz
> tipi eklemek için deploy gerekmez.

Üç yönetici ilke:

1. **Hiçbir şey hard-code edilmez.** Cihaz tipleri, pin şemaları, kanal numaraları, portlar
   ve stream kanalları veri/ayardır; kod değildir.
2. **Her tablonun tek bir yazım yolu vardır.** İkinci bir yazım yolu, doğrulamayı atlatan
   bir arka kapı demektir.
3. **Sessiz başarısızlık yoktur, gereksiz gürültü de yoktur.** Tanımsız referans loglanır,
   isteği düşürmez; değişmeyen değer yazılmaz ve yayınlanmaz.

Bu depo, aynı ürünün önceki sürümünün (CabinetOS) **temize çekilmiş backend'idir**:
katmanlar yeniden kuruldu, ASP.NET Identity + refresh token akışı eklendi, DeviceStatus /
DeviceType / Permission birer lookup tablosuna dönüştürüldü, SCADA ingest tekil-okuma
sözleşmesine sadeleştirildi.

---

## 2. Depo yapısı

```
Scadex/
├─ Scadex.slnx              # .NET 10 çözümü (WebUI çözüme dahil DEĞİL)
├─ Scadex.Core/             # Altyapı — domain bilgisi yok
├─ Scadex.Model/            # Entity'ler, DTO'lar, enum'lar
├─ Scadex.DataAccess/       # AppDbContext, repository'ler, UoW, interceptor'lar
├─ Scadex.Business/         # Servisler, gateway'ler, mapping, ayar sınıfları
├─ Scadex.WebAPI/           # Controller'lar, SignalR hub, hosted service'ler, Program.cs
│  └─ MediaTools/           # ffmpeg/ + mediamtx/ (git'te yok; MediaMTX'i API başlatır ve gözetir)
├─ Modules/                 # Yetenek modülleri (yatay; birçok cihaz tipine / müşteriye uygulanır) — § 10
│  ├─ RemoteDesk/           # PC ekran izleme + uzaktan kontrol (sunucu modülü + sözleşme + Windows istemcisi)
│  └─ CameraManagement/     # Kamera izleme, kare/klip çekimi, çekim ayarları, saklama
├─ Solutions/               # Çözümler (dikey; müşteri / sektör iş akışı) — § 10
│  └─ Signalization/        # Sinyalizasyon operatör işlemi takibi — kendi context'i (signalization şeması),
│                           # uçları, arka plan işleri; CameraManagement'a bağımlı
└─ Scadex.WebUI/            # React 19 + Vite 8 + TS 6 — diyagram editörü, kamera izleme
                            # ve auth akışı yazıldı (çözüme dahil DEĞİL, ayrı çalıştırılır)
```

Katman yönü tek yönlüdür ve kırılmamalıdır:

```
Core → Model → DataAccess → Business → WebAPI
```

Her katmanın kendi `ServiceRegistration.AddXServices()` uzantısı vardır ve `Program.cs`
bunları sırayla çağırır.

| Katman | İçerdiği |
|---|---|
| **Core** | `Result` / `Result<T>` deseni, `IQueryable` üzerinde dinamik filtre/sıralama/sayfalama/datatable motoru, `ProjectJsonOptions`, cache, localization, `IHttpContextManager`, FluentValidation altyapısı, Serilog |
| **Model** | Entity'ler (`Entities/`), lifecycle arayüzleri (`Core/Model/IEntity.cs`), DTO'lar (`Dtos/<Aggregate>/{Commands,Queries}/`), `Enums/EntityEnums.cs` |
| **DataAccess** | `AppDbContext` (Identity tabanlı), generic `RepositoryBase`, entity başına repository, tüm repository'leri + transaction'ı taşıyan `IUnitOfWork`, üç `SaveChanges` interceptor'ı |
| **Business** | Aggregate başına bir servis (`Abstract/I*Service.cs` + `Concrete/*Service.cs`), `Result<T>` döner, `IValidationService` ile doğrular, AutoMapper `ProjectTo` ile projeksiyon yapar; dış dünyaya açılan gateway'ler `Utils/` altında |
| **WebAPI** | `BaseController`'dan türeyen ince controller'lar, `AutomationHub`, hosted service'ler, exception middleware |

**Büyük servisler partial sınıflara bölünür, `#region` ile değil — gruplama birimi dosyadır:**
`CameraMediaService.cs` + `.Streaming` + `.Snapshot` + `.Capture` (CameraManagement modülü),
`DeviceCommandService.cs` + `.Comunication`,
`DiagramService.cs` (okuma + ortak yardımcılar) + `.Devices` + `.Connections` + `.Annotations` +
`.Layout` + `.Delete`.

Diyagram servisi 2026-10-27'ye kadar tek bir toplu kaydetme boru hattıydı (8 dosya, ~1.600 satır).
Karmaşıklığın kaynağı, sunucuya gitmemiş kayıtların aynı gönderide birbirine referans vermesiydi
(kaydedilmemiş cihaza kablo). Editör her eylemi anında kendi ucuna gönderdiği için bu sorular kalktı.
Artık her dosya bir uç ailesidir ve dosyalar arasında paylaşılan bağlam yoktur.

---

## 3. Teknoloji ve sürümler

| | |
|---|---|
| Runtime | .NET 10 (`net10.0`) |
| Veritabanı | SQL Server + EF Core 10 |
| Kimlik | ASP.NET Core Identity (`IdentityDbContext<User, Role, Guid>`) + JWT + refresh token |
| Gerçek zaman | SignalR — `/hubs/automation` (çekirdek), `/hubs/signalization` (sinyalizasyon modülü, açıksa) |
| API dokümanı | OpenAPI + Scalar UI |
| Doğrulama | FluentValidation 12 |
| Mapping | AutoMapper 14 |
| Log | Serilog (dosya sink'i, async) |
| Medya | MediaMTX v1.20.1 (uygulamanın **dışında** çalışır) |
| Frontend | React 19 + Vite 8 + TypeScript 6 — React Flow (`@xyflow/react`), TanStack Query, Redux Toolkit, shadcn + Tailwind 4, react-hook-form + zod, SignalR istemcisi, MapLibre, Recharts |

---

## 4. Veri modeli — kısa tur

**Organizasyon:** `Company` → `Automation` → `Device` → `Pin` / `IoChannel`

- **`Automation`** — bir pano. Son SCADA teması (`LastSeen`) ve toplu durum (`DeviceStatusId`)
  burada durur. SCADA adresi (`ScadaBaseUrl`), açık/kapalı bayrağı (`ScadaIsEnabled`), komut zaman aşımı
  (`ScadaCommandTimeoutMs`) ve son ingest zamanı **kontrol kartındadır** (`ControlCard`, 2026-11-04);
  otomasyon başına en fazla bir aktif kontrol kartı vardır. Otomasyon durumu = aktif
  cihazların **en kötü** durumu (`DeviceStatusSeverityRank`) + izlenen bir kamera `Offline` ise
  **`Warning`** katkısı. Tek yazım yolu `IAutomationStatusService` (§ 5.3 "Canlılık").
- **`ComponentTemplate` + `ComponentTemplatePin`** — stencil kütüphanesi. Şablon, cihazın
  kutu boyutunu, zemin rengini ve pin şemasını taşır. Palet otomasyondan bağımsızdır.
  `IsMonitorable` (2026-09-24): bu şablondan türeyen cihazda ağ izlemesi açılabilir mi; seed RJ45
  pini olanları (kontrol modülü, POS, bilgisayar) işaretler. Şablonun güncelleme ucu yoktur —
  değer oluşturmada verilir.
- **`Device`** — diyagramdaki bir kutu. Şablondan üretilir. SCADA onu bir kodla tanımaz: otomasyon
  isteği gönderen kontrol modülünün MAC kimliğinden (`DeviceId` header'ı, 2026-10-28), kanal otomasyon içi adresten (`IN3`/`OUT1`) çözülür — eski `ExternalCode`
  adreslemede kullanılmadığı için 2026-09-27'de kaldırıldı (`RemoveDeviceExternalCode`).
  2026-09-24'ten beri `IMonitoredAsset`'tir: şablonu izlenebilirse
  IP + `MonitoringPort` ile TCP'den, port boşsa IP'ye ICMP ping ile yoklanabilir (SCADA kartı, POS, bilgisayar…).
- **`Pin`** — kutunun bir bacağı. `RelativeX/Y` şablonun genişlik/yüksekliğinin **0..1
  normalize kesridir** (veritabanında `CHECK` ile zorlanır), böylece şablon yeniden
  boyutlandığında pinler bozulmaz. `Device.CoordinateX/Y`, açıklama koordinatları ve kablo
  `waypoints[]` ise ortak **canvas piksel** uzayındadır.
- **`IoChannel`** — SCADA'nın konuştuğu kanal. Otomasyon + yön + kanal numarası tekildir.
  Anlık değer (`CurrentValue`) string tutulur; `null` = "kanal var, okunamadı" ve `"0"` ile
  aynı şey **değildir**.
- **`Connection`** — iki pin arasındaki kablo. Aynı pin kendisine bağlanamaz (DB `CHECK`),
  aynı pin çifti birden fazla kez bağlanamaz (filtreli unique index).
- **`DiagramAnnotation`**, **`CanvasSettings`** — diyagramın serbest notları ve tuval ayarı.
- **`ChannelEvent`** — kanal değer değişimlerinin kaydı: giriş/analog değişimleri, başarılı komutun değiştirdiği çıkış ve çıkışın komuttan sapması.
- **`DeviceCommand`** — bize giden değil, **bizden SCADA'ya giden** komutun geçmişi.
- **`Camera` + `CameraCapture`** — izleme tarafı; diyagramın parçası değildir.
- **`RefreshToken`**, **`Permission`**, **`RolePermission`** — kimlik/yetki tarafı.
- **`Log`**, **`Archive`** — `IProjectEntity`, interceptor'ların dışında kalır.

### Entity lifecycle işaretleri

`EntityLifecycleInterceptor` bunları `SaveChanges` anında zorlar ve **sessizce geçmez,
istisna atar**:

| Arayüz | Davranış |
|---|---|
| `IImmutableEntity` | Güncelleme **ve** silme istisna atar |
| `IActivatableEntity` | **Silme istisna atar** — `IsActive = false` ile pasifleştirilir |
| `ISoftDeletableEntity` | Fiziksel silme `IsDeleted = true`'ya çevrilir |
| `IAuditableEntity` | `CreatedBy` / `UpdatedBy` / tarih alanları interceptor'la doldurulur |
| `IProjectEntity` | Yukarıdakilerin hepsinden muaf |

`IsActive` üzerinde **global query filter yoktur** — aktif/pasif kontrolü okuma
çağrılarında yapılır, böylece pasif kayıtlar görünür ve geri alınabilir kalır.
Soft-delete'li tablolarda (`Pin`, `IoChannel`, `Connection`, `DeviceCommand`) `IsDeleted`
için query filter **vardır**.

### Seed verisi

`AppDbContext.SeedData` deterministik veri basar (ID'ler sabittir; rastgele üretim EF'in
her derlemede yeni migration istemesine yol açar):

- `System` şirketi, `Owner` / `Admin` / `Manager` / `User` rolleri
- 5 `DeviceStatus` (renk + ikon ile), 13 `DeviceType`, 13 `Permission` (`Pc`, `RemotePcView`, `RemotePcControl` ve `RemotePcAudit` RemoteDesk için, 2026-09-29/30, 2026-10-05)
- Admin'e tüm izinler
- **Admin kullanıcısı: `admin` / `Admin!2345` — ilk girişten sonra değiştirin.**
- 19 sistem şablonu + 190 pin — palet boş açılmasın diye. Kaynak `Docs/Example_Scada_Diagram.pdf`'teki
  gerçek pano: Gora kontrol / giriş (24 DI + 4 AI) / çıkış (15 röle) / LED modülleri, kaçak akım
  rölesi, otomatik sigorta, klemens, 12V ve 24V güç kaynağı ve PDF'te etiket olarak geçen saha
  cihazları (siren, kilit, kapı sensörü, makbuz yazıcı, POS, para kasaları, bilgisayar, lamba,
  yönlendirme LED'i). Görseller `Scadex.WebAPI/wwwroot/templates/system/` altındadır ve **pin
  konumları görsele göredir**: `Width/Height` oranı görselin oranıyla birebir kalmalı, görseli
  değiştiren seed'i de değiştirir. Kanallar aynı otomasyonda çakışmayacak şekilde seçildi: röle O1-15,
  LED O17-24, giriş I1-24, analog A1-4 (A1 sıcaklık, A2 nem); kontrol modülünün kart üstü I/O'su
  kanalsızdır.

---

## 5. Bugün ne çalışıyor?

### 5.1 Kimlik ve yetki

`POST /api/Account/Login | RefreshAuth | Logout | RevokeAll`

- **Anonim kayıt yoktur (2026-10-14).** `SignUp` ucu, servisi, DTO'ları ve `/signup` ekranı kaldırıldı. Kurulumda seed'le gelen
  yönetici (`admin`) — ve `ManageUsers` iznine sahip herkes — kullanıcıları `/admin/users`'tan açar, düzenler ve parolalarını
  değiştirir (`PUT /api/User/{id}/password`, eski parola sorulmaz; refresh token'lar iptal edilir, kilit sıfırlanır).
- **E-posta isteğe bağlıdır (2026-10-14).** Identity `RequireUniqueEmail = false` (true iken e-postasız kullanıcı 500 dönüyordu);
  doluysa biçimi validator'da, benzersizliği `UserService.CreateAsync`'te denetlenir (e-postayla giriş tekil eşleşmeye dayanır).
- Identity + JWT. Access token 24 saat, refresh token 7 gün (`TokenSettings`).
- `Logout` ve `RevokeAll` kullanıcı kimliğini **gövdeden değil, token'dan** okur.
- Login yanıtı ve token, kullanıcının rollerinden hesaplanan `permission` claim'lerini taşır.
- **İzinler zorlanır (2026-10-14).** `AddPermissionPolicies()` `Permission` enum'unun her değeri için aynı adlı bir policy
  kaydeder (çekirdek ve modüller ortak; modüller kendi `AddPolicy`'sini artık tanımlamaz). Uç `[RequirePermission(Permission.X)]`
  ile işaretlenir; izin yoksa 403. Claim'ler token'a girişte yazıldığı için rol izni değişince kullanıcı yeniden giriş yapmalı.

  | İzin | Uçlar |
  |---|---|
  | `ViewDiagram` ("Diyagramı izle") | `GET Diagram/automation/{id}`, `GET Device/{id}/commands` |
  | `ControlOutput` ("Diyagramdan komut gönder") | `POST Device/{id}/command` — `ViewDiagram` ile BİRLİKTE (VE) |
  | `EditDiagram` ("Diyagramı düzenle") | `Diagram/automation/{id}` altındaki yazma uçları (`devices`, `connections`, `annotations`, `layout`, `delete`), `PUT CanvasSettings/automation/{id}` |
  | `SignalVirtualCabinet` ("Sanal kabini aç ve komut gönder", 15) | `GET SignalCabinet/{id}/live`, `POST SignalCabinet/{id}/command`, `GET OperatorSession/cabinet/{id}/card-reads` |
  | `ViewCamera` | `Camera`: otomasyon listesi, `{id}`, `stream-ticket`, `snapshot`, `capture`, `captures` (DTO kamera parolasını taşır) |
  | `ConfigureSystem` | `Automation` POST/PUT/`{id}/update`, `Company` POST/PUT, `Camera` POST/PUT, `ComponentTemplate` POST/`image`, `CameraCaptureSetting` PUT, `PUT SignalCabinet/{id}`, `PUT SignalAuthority` |
  | `ManageUsers` | `User` `list/detail`/POST/PUT/`{id}/password`, `Role` POST/PUT, `RolePermission` sync, `UserRole` okuma + sync |
  | `ManageAccessCards` | `GET User/card-holders` (aktifler; yalnızca ad/kullanıcı adı/kart), `PUT User/{id}/identity-card`, `PUT SignalOperator/{id}/authority` |
  | `SignalSessionClose` / `RemotePc*` | modül uçları (§ 10, RemoteDesk.md) |

  Çekirdek diyagram komutu ile sanal kabin komutu **bilerek ayrı izinlerdir** (2026-10-14): sanal kabini yöneten operatör diyagrama
  komut gönderemez, diyagramdan komut gönderen sanal kabini açamaz. Diğer okuma/liste uçları yalnızca giriş ister. Ucu olmayan `AcknowledgeAlarm` (3), `ExportData` (7) ve `ManageWorkflow` (8)
  2026-10-31'de kaldırıldı (role verilebiliyor ama hiçbir şeyi açmıyordu); numaralar boş kalır, yeni izin kendi ucuyla birlikte eklenir. Ön yüz
  aynı izinlerle menü maddesini, rotayı (`requirePermission` loader) ve düğmeyi gizler; diyagram editörü `EditDiagram` yoksa
  salt okunurdur. Doğrulama (2026-10-14): izinsiz kullanıcıda korunan 23 uç 403, okuma uçları 200; admin'de iş kuralına ulaşır.

`TokenSettings:SecurityKey` yoksa uygulama açılışta istisna atar (dev anahtarı
`appsettings.json` içinde duruyor).

### 5.2 Diyagram editörü (çekirdek özellik)

Uçlar **ekran başına** tasarlanmıştır, entity başına değil; her uç, gerçekten yazdığı
aggregate'in controller'ında durur.

| Uç | Not |
|---|---|
| `GET /api/Diagram/automation/{id}` | Tüm aggregate: otomasyon, cihazlar (+şablon, pinler, kanallar), bağlantılar, notlar, tuval ayarı. **Palet yok, canlı değer yok.** |
| `POST /api/Diagram/automation/{id}/devices` | Cihaz oluştur (paletten bırakma / kopyalama). Pinler + kanallar + ek satır şablondan, tek `SaveChanges`. Yanıt tam `DiagramDeviceDto` |
| `PUT /api/Diagram/automation/{id}/devices/{deviceId}` | Cihaz formunun Kaydet'i: ad, IP, izleme, ek nesne (kamera / kart / PC) |
| `POST` · `PUT /api/Diagram/automation/{id}/connections[/{connectionId}]` | Kablo çiz / görünümünü yaz (uçlar değiştirilemez) |
| `POST` · `PUT /api/Diagram/automation/{id}/annotations[/{annotationId}]` | Not ekle / içeriğini yaz |
| `PUT /api/Diagram/automation/{id}/layout` | Konum, boyut, dönüş, z-sırası, kilit, görünürlük — cihaz ve not, toplu. Referans taşımaz |
| `POST /api/Diagram/automation/{id}/delete` | Seçimi sil: `{ deviceIds, connectionIds, annotationIds }`; cihazın pinleri ve kabloları birlikte kalkar |
| `GET /api/ComponentTemplate/palette` | Stencil kütüphanesi; otomasyondan bağımsız olduğu için ayrı cache anahtarı hak eder |
| `POST /api/ComponentTemplate` | Şablon + pin şeması tek transaction'da (pinsiz şablon kullanılamaz) |
| `POST /api/ComponentTemplate/image` | Multipart; dosya adı sunucuda üretilir, `wwwroot/uploads/templates` altına yazılır (png/jpg/webp/svg, ≤4 MB) |
| `PUT /api/CanvasSettings/automation/{automationId}` | Upsert; `automationId` **route'tan** gelir. Grid boyutu değiştirmek bir diyagram düzenlemesi değildir |

**Yazma sözleşmesi (2026-10-27, toplu `save` deltasının yerine):**

- **Editör her eylemi anında gönderir; "Kaydet" düğmesi yoktur.** Tek istisna cihazın özellik formudur: ad, IP, izleme
  ve ek nesne alanları birbirine bağlı olduğu için (izleme IP ister, kamera IP'siz olamaz) kendi Kaydet / Vazgeç'i vardır.
  Kablo ve not alanları blur'da anında yazılır. Tuval iyimser güncellenir. Başarısız istekte toast gösterilir, graf
  yeniden çekilir ve tuval sunucu gerçeğine döner. İstekler istemcide **tek kuyrukta sırayla** gider
  (`use-diagram-editor.ts`).
- Oluşturma ile güncelleme **ayrı uçlardır**. Oluşturmada Id'yi istemci üretir (`newId()`); Id zaten varsa (pasif ya da
  soft-delete'li satır dahil) 400. Güncelleme/silme hedefi `Id + AutomationId + canlı` ile bulunur, bulunamazsa 404.
- **Pin ve kanalları sunucu üretir** (şablonun `ComponentTemplatePin` satırlarından, Id'leri EF'in sıralı Guid üreteciyle) ve
  oluşturma yanıtında döndürür. İstemci pin kimliği göndermez. Kablo yalnızca **kalıcı** pinlere çizilebilir; cihaz tuvale
  sunucu onu oluşturduktan sonra eklendiği için "kaydedilmemiş pin" yoktur. Şablon değiştirmek yoktur ("silip yeniden ekleyin").
- Kamera zorunlu alanlarla oluşur: paletten bırakılınca önce IP + marka penceresi açılır (`create-device-dialog.tsx`).
  Kontrol kartı ve PC kimliksiz oluşur, sır sonradan formdan üretilir.
- **Kanal adresleri otomasyon genelinde benzersizdir**, cihaz genelinde değil
  (`IX_IoChannel_AutomationId_Direction_ChannelNumber`). Otomasyon *bir* kontrol kartıdır ve kartın
  adres uzayı düzdür. Aynı şablonu ikinci kez bırakmak bu yüzden `400` verir; hata mesajı
  adresi işgal eden cihazın **adını** da söyler.
- **Bir cihazı silmek kanallarını serbest bırakmaz.** Cihaz `IsActive = false` olur, pinleri
  ve kabloları düşer, ama `IoChannel` satırları yerinde kalır — dolayısıyla `IN1` işgal
  edilmeye devam eder.
- **Tipe özgü alanlar 1-1 ek tablolardadır (2026-10-22):** `Camera` (marka, model, açıklama, kullanıcı, parola),
  `ControlCard` (`MacAddress` + SCADA adresi/açık-kapalı/zaman aşımı/son ingest), `PcDevice` (`CredentialHash`); birincil anahtar ortaktır (`DeviceId`). Cihaz oluşturma ve
  güncelleme isteği şablon tipiyle eşleşen nesneyi **zorunlu** taşır (`camera` / `controlCard` / `pc`); yanlış tipe giden nesne
  400'dür (`DiagramService.Devices.cs > ValidateDeviceAsync`). Parola okuma DTO'suna yazılmaz (`hasPassword`); istekte `null` =
  dokunma, `""` = temizle. PC sırrı da aynı kuralla taşınır (`secret`; okuma `hasCredential`); kartın MAC'i her kayıtta olduğu gibi gider. Kalıtım (TPT/TPH) bilerek
  kullanılmadı: ek satır yalnızca `Include` edilince okunur.
- **`ipAddress`, izleme ayarları ve kart MAC'i / PC sırrı cihaz formuyla yazılır** (`PUT …/devices/{id}`). Kontrol kartının MAC'i
  SCADA ingest'inin kimliğidir (§ 5.3); operatör özellik panelinde girer. `deviceStatusId` / `lastSeen` /
  `lastConnectionError` istekte **yoktur** ve `WriteDevice`'ta dokunulmaz; onları yalnızca `IAutomationStatusService` yazar
  (§ 5.3 "Canlılık").
- **İzleme kuralları (2026-09-24):** `monitoringPort`, `pingIntervalSec`, `isMonitoringEnabled` (`Device : IMonitoredAsset`).
  Port 1..65535 (boşsa ICMP ping), periyot 5..86400 sn, izleme açıkken `ipAddress` zorunlu (FluentValidation). İzleme yalnızca
  şablonu **`ComponentTemplate.IsMonitorable`** olan cihazda açılabilir (400 anahtarı `IsMonitoringEnabled`). Editör izleme
  bölümünü yalnızca izlenebilir şablonda gösterir.
- **Saha cihazı kimliği (2026-10-28):** kontrol kartı her istekte `DeviceId: AA:BB:CC:DD:EE:FF` header'ı gönderir = kartın
  MAC adresi; Merkez onu `ControlCard.MacAddress` ile eşleştirir (`ControlCardMacAuthenticationHandler`, iki taraf da
  `MacAddressFormat` ile tek tipe çevrilir). MAC tekilliği bilerek denetlenmez (kod sade kalsın, kullanıcı kararı): aynı MAC iki
  aktif kartta varsa ilk eşleşen kazanır. RemoteDesk PC'si `Authorization: Basic` gönderir: kullanıcı adı = cihazın Id'si,
  parola = tarayıcının ürettiği 32 karakterlik onaltılık sır; sunucu yalnızca SHA-256'sını saklar
  (`Scadex.Core/Utils/DeviceCredential.cs`, `PcBasicAuthenticationHandler`). Kontrol kartı 2026-10-25 – 2026-10-28 arasında
  Basic Auth kullandı; SCADA sözleşmesi ([Docs/scada-http-api.md](Docs/scada-http-api.md)) MAC'e döndü. Basic Auth handler'ı ve
  `IDeviceCredentialService.AuthenticatePcAsync` bu yüzden yalnızca PC içindir (2026-10-29'da tipten bağımsız genellik kaldırıldı).
- **Kamera bir cihazdır (2026-10-22, `DeviceType.Camera`, şablon "IP Kamera").** Oluşturma ve kaldırma (pasife alma) her
  cihaz gibi yalnızca diyagram uçlarıyla yapılır (`EditDiagram`, 2026-10-25); diyagramda olmayan tanımlı cihaz yoktur. Kamera ekranı
  (`PUT /api/Camera`, `ConfigureSystem`) yalnızca aktif kameranın bilgisini günceller ve kameraya özel okumaları (izleme, kare,
  klip) yapar. IP'si zorunlu ve otomasyon içinde tekildir (iki yolda da doğrulanır); boş izleme portu markanın RTSP
  portuyla dolar. Cihaz güncelleme ve silme başarılı olunca `DiagramController` değişen/silinen kameraların MediaMTX yollarını
  düşürür: çekirdek `IDeviceChangeObserver`'ları çağırır, CameraManagement'ın gözlemcisi `ICameraMediaService.RefreshStreamPathsAsync` ile yolu siler (2026-10-29).
- Silme isteğinde bu otomasyonda karşılığı bulunamayan kimlikler **sessizce atlanır**: iki kez gönderilen silme hata değildir.
  Silme tek `SaveChanges`'tir: kablo ve pin soft-delete (UPDATE), cihaz `IsActive = false`, not hard delete.
- Kablo uçları salt-oluşturmadır ve çift kontrolü **yönsüzdür**: DB'deki unique index
  `(SourcePinId, TargetPinId)` sıralı olduğu için ters çizilmiş aynı kabloyu yakalamaz,
  servis daha katıdır. Ayrıca iki ucun gerilim seviyesi **ikisi de belirtilmişse** ve
  farklıysa bağlantı reddedilir; biri `null` ise susulur.
- Her işlem tek bir `SaveChangesAsync`'tir (EF kendi içinde atomik); açık transaction ve iki fazlı yazım **yoktur**.
  Eski toplu kaydetmedeki iki faz (önce silme, sonra yazma), kablo silinip aynı pinlere yeniden çizildiğinde UPDATE ile
  INSERT'in aynı batch'e düşmesi yüzündendi; artık silme ve oluşturma ayrı isteklerdir.

**Diyagram tablolarına tek yazım yolu:** `Device`, `Connection`, `DiagramAnnotation`,
`Pin`, `IoChannel` yalnızca `DiagramController`'ın yazma uçları üzerinden;
`ComponentTemplate` / `ComponentTemplatePin` yalnızca `POST /api/ComponentTemplate`; `CanvasSettings` yalnızca
`PUT /api/CanvasSettings/automation/{id}` üzerinden yazılır. Bu tabloların generic controller'ları 2026-10-14'te kaldırıldı;
geri eklemeyin, ihtiyaç varsa sahibinin controller'ına ekran bazlı bir uç ekleyin.

### 5.3 SCADA entegrasyonu

Kuyruk yok, retry yok — tekrarlanan bir röle darbesi, başarısız bir komuttan daha kötüdür.

**Ingest (SCADA → biz):** `POST /api/Scada/ingest`, kontrol kartının MAC kimliğiyle
(`DeviceAuthPolicies.ControlCard`), kendi rate-limit politikası ile.

```json
{ "type": "I", "channelNumber": 7, "value": "1", "timestampUtc": null }
```

- **Otomasyon isteği gönderen kartın kimliğinden çözülür, gövdede `automationId` YOKTUR.** Sahadaki SCADA
  otomasyon `Guid`'ini bilmek zorunda değildir: `DeviceId: <MAC>` header'ı gönderir, handler MAC'i aktif ve şablonu
  `DeviceType.ControlModule` olan bir kartla eşleştirip `AutomationId`'sini claim'e yazar, `ScadaController` onu servise verir.
  Header'sız / eşleşmeyen istek **401**'dir. MAC gizli değildir, bilen kart adına yazabilir; HTTPS de zorunlu değildir
  (kullanıcı kararları) — kabul edilen risk.
- **İstek başına tek okuma** taşınır (toplu gönderim yoktur).
- Adres bir **çifttir**: `type` + `channelNumber`. `ScadaPinAddress.TryParseType` yalnızca iki
  başlık tanır — `"I"` dijital giriş (`PinDirection.Input`), `"A"` analog giriş
  (`PinDirection.AnalogInput`). Büyük/küçük harf duyarsızdır.
- **Çıkış başlığı (`"O"`) bilerek yoktur**: çıkıştan telemetri gelmez, sürdüğümüz rölenin
  yankısı zaten `DeviceCommand`'da durur. Geçersiz başlık `400` döner.
- `IN<n>` / `OUT<n>` / `AI<n>` **metinsel** adresi yalnızca **giden** komut gövdesinde
  kullanılır (`ScadaPinAddress.Format`); ingest'te böyle bir string ayrıştırması yoktur.
  LED için ayrı önek yoktur — LED `OUT17..OUT24`'tür.
- Otomasyon pasifse, kontrol kartı yoksa veya kartın `ScadaIsEnabled`'ı kapalıysa istek reddedilir.
- Tanımsız/devre dışı kanal veya bulunamayan cihaz **isteği düşürmez**: bir `Warning`
  satırı yazılır ve boş **200** döner.
- Değişmeyen kanal değeri yazılmaz ve yayınlanmaz. Değer değiştiyse `IoChannel` güncellenir ve
  kanal **giriş yönündeyse** (`Input` ya da `AnalogInput`) bir `ChannelEvent` satırı eklenir.
- **Her ingest bir SCADA temasıdır (2026-09-24)** — kanal tanımsız ya da cihaz bulunamasa bile:
  `IAutomationStatusService.RecordScadaContactAsync` otomasyonun **kontrol modülünün** (SCADA kartı)
  `LastSeen`'ini ve `Automation.LastSeen`'i tazeler, kontrol modülünü Offline/`null`'dan Online'a
  çeker (Warning / Maintenance **korunur**). Canlılık artık kanalın sahibi modüle
  (giriş modülü) yazılmaz: kanıt kart başınadır, modül başına değil.
- Sonuç olarak SignalR'a `ChannelValuesChanged`, `DeviceStatusChanged` (durum değiştiyse) ve
  `AutomationStatusChanged` yayınlanır.

**Kart okuma (SCADA → biz, 2026-09-11):** `POST /api/Scada/card`, ingest ile aynı controller
(kontrol kartının MAC kimliği, `Scada` rate-limit politikası).

```json
{ "cardId": "04A2B9C1", "timestampUtc": null }
```

- Kart numarası bir **ölçüm değildir**: `IoChannel`'a yazılmaz, `ChannelEvent` üretmez. Okuyucu
  kimliği taşınmaz — kartın ne anlama geldiğine gözlemci karar verir. Çekirdeğin yazdığı tek şey
  (2026-09-24) SCADA temasıdır: kontrol modülü ve otomasyon `LastSeen`'i (`RecordScadaContactAsync`).
- Otomasyon ingest ile **aynı** yoldan, kartın kimliğinden gelir (`ICardReadService.IngestAsync(automationId, …)`).
  Kimliksiz istek 401, otomasyon pasif/SCADA kapalıysa red.
- Kart, **aktif** kullanıcının `User.IdentityCardId`'siyle ham string olarak eşlenir. Tanımsız kart
  SCADA için hata değildir (200) — kullanıcısız iletilir; güvenlik incelemesi ham kimliği ister.
- `User.IdentityCardId`: aktif kullanıcılar arasında tekil (`IX_User_IdentityCardId`, filtre
  `IdentityCardId IS NOT NULL AND IsActive = 1`), pasif kullanıcının kartı devredilebilir. Servis
  `""`'ı `null`'a çeker ve çakışmayı DB kısıtından önce 400 ile yakalar (`errors.IdentityCardId`).
  Kullanıcı ekranında (`/admin/users`) ya da Otomasyonlar → "Kart tanımlama" ile yazılır.
- **Kart tanımlama (2026-10-13, çekirdek).** Her okuma, gözlemcilerden bağımsız ve onlardan ÖNCE `AutomationHub` otomasyon grubuna
  `CardRead(automationId, { automationId, cardId, userId, userFullName, occurredAtUtc })` olarak yayınlanır (`IAutomationNotifier.CardReadAsync`).
  Otomasyonlar ekranındaki (`/automations`) "Kart tanımlama" penceresi bunu dinler: tanımlı kartta sahibini gösterir, tanımsız kartı aranabilir
  listeden aktif bir kullanıcıya atar. Atama `PUT /api/User/{id}/identity-card` `{ identityCardId, replaceExisting }` →
  `IUserService.AssignIdentityCardAsync`: yalnızca kart alanını yazar (`PUT /api/User` tüm alanları ezer), tekillik kontrolü aynı;
  kullanıcının FARKLI kartı varsa `replaceExisting` olmadan 400 (`errors.ReplaceExisting`) — ekran önce onay sorar. Pencere okumayı
  **engellemez**: modüller (sinyalizasyon motoru) okumayı her zamanki gibi işler (kullanıcı kararı). Kart numarası otomasyonu izleyen
  herkese gider (diyagram ekranı da aynı gruptadır).

**Gözlemci kancası — `IScadaEventObserver` (2026-09-11).** Çekirdek dışı modüllerin SCADA
olaylarını dinlediği tek nokta (Business/Utils/ScadaEvents). Ingest, değer **gerçekten
değişince** `OnChannelChangedAsync`, kart ucu `OnCardPresentedAsync` çağırır — ikisi de veri
yazıldıktan ve SignalR yayınından **sonra**. **Başarılı çıkış komutu da (2026-09-21)** kanalın değerini
değiştirdiyse aynı `OnChannelChangedAsync`'i `Direction = Output` ile çağırır; bildirim bu durumda
komutun mantıksal değerini (`TurnOn`, NO/NC çevrilmeden önce) de taşır. Komutu kimin gönderdiği fark
etmez — çekirdek diyagramından verilen komut da modüle ulaşır. **Her çıkış komutunun sonucu da (2026-10-13)**
— başarılı/başarısız, değer değişsin değişmesin — `OnOutputCommandCompletedAsync(OutputCommandNotification)` ile gönderenle
(`RequestedByUserId`) birlikte yayınlanır; gönderen HttpContext'ten okunur, arka plan işinin (motorun) komutunda `null`'dır. Kayıtlı gözlemci yoksa maliyet sıfırdır; bir
gözlemcinin istisnası loglanır ve isteği düşürmez. **Sözleşme:** gözlemci sıcak yoldadır, yalnızca
kendi kuyruğuna bırakıp döner. İçinde SCADA'ya komut göndermek yasaktır: SCADA kartı bizim
yanıtımızı beklerken aynı kartın web sunucusunu çağırmak tek iş parçacıklı firmware'de kilitlenmedir.

**Komut (biz → SCADA):** `POST /api/Device/{deviceId}/command`, geçmiş için
`GET /api/Device/{deviceId}/commands`.

- `ScadaCommandGateway`, `Timeout.InfiniteTimeSpan` ile tanımlı adlandırılmış bir
  `HttpClient` kullanır ve zaman aşımını kendi `CancellationTokenSource`'uyla uygular —
  `NoResponse`'u `Failed`'dan ayırt edilebilir kılan şey budur.
- Eşleme: 2xx → `Succeeded`, 4xx/5xx → `Failed` (gövde `ResultMessage`'a), zaman aşımı /
  bağlantı hatası → `NoResponse`. **Resilience/retry handler'ı bilerek kayıtlı değildir.**
- Komut, kartın kendi web sunucusuna JSON gövdeyle gider (2026-10-28, [Docs/scada-http-api.md](Docs/scada-http-api.md) § 3):
  `POST {ScadaBaseUrl}/command` + `{ "channelNumber": 5, "value": "1" }` (`ScadaCommandRequest`). Sözleşmedeki isteğe bağlı
  `delay` (kart çıkışı uygular, `delay` sn bekler, eski hâline döndürür — güç döngüsü) modelde durur ama gönderilmez. Önceki biçim `GET {ScadaBaseUrl}/updat?output=<kanal>&state=<0|1>` idi.
- Tele yalnızca **kanal numarası ve değer** çıkar. `ScadaCommandEnvelope`'un taşıdığı
  `automationId` (bir otomasyon = bir kart olduğu için adreste örtük), `commandId` ve
  `issuedAtUtc` karta gitmez; `DeviceCommand` satırında kayıt altında kalır. `commandId`'nin
  tekrar tespiti anlamı, araya böyle bir kontrol yapan bir SCADA katmanı girerse doğar —
  bugün ne o katman ne de retry vardır.
- Değerdeki NO/NC terslemesi çekirdekte `IOutputPolarityResolver` ile şemanın **şu anki**
  kablolamasından çözülür; geçit hiçbir tersleme yapmaz, gövdedeki `value`'ya geleni olduğu gibi
  yazar. Aynı çözücü okuma yolunda da kullanılır (`IIoChannelService.GetOutputStatesAsync` — fiziksel
  değer → "yük açık mı").
- **Başarılı komut kanalın son değerini yazar (2026-09-21).** `Succeeded` dönen komut, çıkış kanalının
  `CurrentValue`'suna karta giden **fiziksel** değeri (`"1"`/`"0"`, NC'de mantıksal isteğin tersi) ve
  `ValueUpdatedAt`'e cevap anını yazar; değer değiştiyse `ChannelEvent` satırı (`Source = Command`, 2026-10-31 — Olaylar
  ekranında kanalın zaman çizelgesi tam olsun diye), `ChannelValuesChanged` ve gözlemciler. Komutun kendisinin kaydı (kim, aç/kapat,
  NO/NC, başarısızlar) `DeviceCommand`'dadır; olay satırı onun kanal üzerindeki sonucudur.
  Yazım `SetCurrentValueIfChangedAsync` ile **koşullu tek UPDATE**'tir: komut SCADA'yı dakikalarca
  bekleyebildiği için baştaki okuma bayatlamış olabilir. Başarısız / zaman aşımı değeri değiştirmez.
  Bu bir **saha ölçümü değildir** — kartın yeniden başlaması ya da röleye elle müdahale ancak karttan okumayla görünür (aşağıda).
- **Karttan okuma (2026-10-28, [Docs/scada-http-api.md](Docs/scada-http-api.md) § 4).** `IScadaCommandGateway.ReadStatusAsync`:
  `GET /status` tüm kanalları, `POST /status` gövdedeki kanalları okur (yanıt `[{ type, channelNumber, value }]`, ≤ 64 KB; `O` rölenin
  o anki fiziksel durumu). `IChannelEventService.SyncFromScadaAsync(automationId)` tümünü okur, `I`/`A`/`O` + numara ile otomasyonun etkin
  kanallarına eşler ve **ingest'le aynı yazım yolundan** (`ApplyChannelValuesAsync`) yazar: değişen kanalda `CurrentValue`, giriş/analogda
  `ChannelEvent`, `ChannelValuesChanged`, gözlemciler (`Source = Sync`). Kartın bildirmediği kanala dokunulmaz. Canlılık komuttaki
  kuralla aynı (başarı = temas, `NoResponse` = Offline); retry yok. Zaman aşımı komutla ortak: `IScadaCommandGateway.RequestTimeout`
  (kontrol kartının `ScadaCommandTimeoutMs`'i, 5 sn – 3 dk).
  **Çağıranlar:** diyagram araç çubuğundaki **"Kartı oku"** (`POST /api/Automation/{id}/scada-sync`, `ViewDiagram` — sahaya komut gitmez;
  yanıt yalnızca özet `ScadaSyncResultDto`, değerler tuvale `AutomationHub`'dan gelir; SCADA'sı kapalı otomasyonda düğme yok) ve izleme turu
  (kontrol kartında izleme açıksa).
  **Çıkış sapması kalıcıdır:** okuma bir çıkışı kayıtlı değerden (son komut) farklı bulursa `ChannelEvent` satırı yazılır
  (`Source = Sync`, önceki değer = son komut, yeni değer = kartın bildirdiği) ve `Warning` günlüğe düşer; Olaylar ekranında
  "Komuttan sapma" rozetiyle görünür. Kayıtlı değeri `null` olan (hiç komut görmemiş) çıkışta değer ilk kez öğrenilir: yalnızca
  kanala yazılır, satır ve `Warning` yok. **Yarış koruması:** okuma
  başlamadan önceki an not alınır, `ValueUpdatedAt`'i o andan yeni kanala (okuma sürerken tamamlanan komut / gelen ingest) dokunulmaz —
  yoksa eski okuma başarılı komutu geri alır ve sahte sapma yazardı.
- **`delay` (güç döngüsü) — henüz gönderilmiyor; devreye alınınca izlenecek yol (kullanıcı kararı 2026-10-31).** Kart çıkışı uygular,
  `delay` sn bekler ve eski hâline döner, ama bunu Merkeze **bildirmez** (ingest `O` kabul etmez). Merkez başarılı komutta kanalı
  gönderdiği değere çeker (bugünkü gibi, `Command` satırıyla); süre dolunca bir **arka plan işi** kanalı eski değere geri çeker ve
  `Command` kaynaklı geri dönüş satırını yazar (`ChannelValuesChanged` + gözlemciler dahil). O gün gerekecekler: `DeviceCommand`'da
  geri dönüş zamanı / uygulandı bilgisi (yeniden başlatmada kaybolmasın), arada daha yeni komut ya da okuma geldiyse geri dönüşü
  atlamak, ve karttan okumanın geri dönüş bekleyen kanalı **sapma saymaması** (aksi halde planlı geri dönüş "Komuttan sapma" görünür).
- **Komutun sonucu SCADA kartının canlılık kanıtıdır (2026-09-24).** `Succeeded` → kontrol modülü
  temas (`RecordScadaContactAsync`), `NoResponse` → kontrol modülü **anında** Offline
  (`RecordScadaUnreachableAsync`), `Failed` → dokunulmaz. Retry eklenmedi.
- Tek komut türü vardır (çıkışı aç/kapat); ayırt edici `CommandType` kolonu ve enum'u 2026-10-31'de kaldırıldı.

**Canlılık — durum makinesi (2026-09-24).** Kart **olay güdümlüdür**, kalp atışı yoktur
(`Docs/scada_communication_guide.md` § 1.3): sessizlik "kart öldü" ile "giriş değişmedi"yi ayırt
edemez. Cihaz, kamera ve otomasyon durumunun **tek yazım yolu `IAutomationStatusService`'tir**
(`AutomationStatusService` + `.Sweep`); kamera yoklamasını `CameraService.RecordProbeResultAsync` yazar ve
otomasyonu aynı servise yeniden hesaplatır.

*Durum değerleri*

| Değer | Arayüz | Anlamı |
|---|---|---|
| `null` | Bilinmiyor | Canlılık kanıtı yok (tek etiket kaynağı `models/enums > deviceStatusLabel`; sunucuda karşılık gelen enum değeri bilerek yok) |
| `Online` (1) | Çevrimiçi | Ulaşıldı |
| `Offline` (0) | Çevrimdışı | Denendi, ulaşılamadı — en kötü durum, **kırmızı** |
| `Warning` (2) | Uyarı | Otomasyonda bir kamera ya da kontrol kartı dışı bir cihaz ulaşılamıyor |
| `Maintenance` (4) | Bakımda | Otomasyonda elle verilen yapışkan karar; canlılık kuralları korur |

**`Critical` (3) 2026-10-12'de kaldırıldı:** hiçbir kod üretmiyordu (yalnızca rozet/filtre olarak vardı). Seed satırı
`RemoveCriticalDeviceStatus` migration'ıyla silindi, Çevrimdışı'nın rengi kırmızıya çekildi; **3 numarası boş bırakıldı,
yeniden kullanmayın**. Sahadaki bir olay (yangın, su baskını…) için ayrı bir seviye gerekirse tetikleyicisiyle birlikte yeniden
tasarlanmalı.

Otomasyondaki öncelik: Offline > Warning > Maintenance > Online; hiç katkı yoksa `null`.

*Bağlantı kontrolü — izlenen cihaz* ("izleniyor" = `IsMonitoringEnabled` ve şablon `IsMonitorable`). Kamera 2026-10-22'den
beri bir cihazdır ve aynı tabloya girer (`CameraProbeSource` kalktı); kamerada boş port kayıtta markanın RTSP portuyla dolar.

| | Cihaz (`DeviceProbeSource`, kameralar dahil, kontrol kartı hariç) | Kontrol kartı (`ControlCardProbeSource`, 2026-10-28) |
|---|---|---|
| Yoklanma şartı | Aktif, izleme açık, şablon izlenebilir, IP dolu, otomasyon aktif | Aynı + kartın SCADA'sı açık ve adresi dolu |
| Port / periyot | `MonitoringPort` (isteğe bağlı; boşsa ping), `PingIntervalSec` (varsayılan 300) | Port kullanılmaz; `PingIntervalSec` |
| Yöntem | Port varsa TCP connect, yoksa ICMP ping (2026-10-12); 3 sn zaman aşımı, `MonitoredAssetProbeWorker` 30 sn'de bir tur | Kartın SCADA adresine `GET /status` (`SyncFromScadaAsync`): canlılık + kanal senkronu; zaman aşımı `Monitoring:ProbeTimeoutMs` (3 sn) |
| Başarılı | `LastSeen`, hata temizlenir; `null`/Offline → **Online** (Warning/Maintenance korunur) | Aynı. Kartın **hata yanıtı** da (4xx/5xx) başarılı sayılır — kart ayaktadır |
| Başarısız | Hata yazılır; **ilk** denemede `null`/Online → **Offline** | Yalnızca yanıt yok / bağlantı hatası |
| Başka kanıt | — | Ingest (tanımsız kanal dahil), kart okuma, başarılı komut, "Kartı oku" → Online; komut/okuma `NoResponse` → **anında** Offline (`Failed` dokunmaz) |
| Yayın | `DeviceStatusChanged` (otomasyon grubu) + otomasyon yeniden hesabı | Aynı + değişen kanallar `ChannelValuesChanged` |

*İzleme kapalıyken*

| Varlık | Durumu ne değiştirir |
|---|---|
| Kontrol kartı | Yalnızca SCADA teması (Online) ve `NoResponse` (Offline). **Zamanla Offline olmaz.** |
| Diğer cihazlar | Hiçbir şey (giriş/çıkış kartı, siren, klemens normalde hep `null`). |
| Kamera | Hiçbir şey; son durumunda kalır, **otomasyon hesabına girmez**. |
| Tarama (`StatusCleanupWorker` — eski adı `OfflineDeviceChecker`; `Scada:SweepIntervalSeconds` 5 dk) | `LastSeen` **dolu ve 23 saatten eski**, durum Online/Offline → `null` (Offline değil). Boş `LastSeen` eski sayılmaz: hiç görülmemiş kartın `NoResponse` Offline'ı silinmesin (bedeli: hiç görülmemiş ama Online/Offline kalmış kayıt temizlenmez). 23 saat bilerek sabittir. |

**`LastSeen`'e bakıp Offline yargısına varılmaz.** İzlenenler taramanın bilerek dışındadır: dahil
edilseydi 23 saattir ulaşılamayan izlenen cihaz her turda Bilinmiyor ↔ Offline salınırdı (ölçüldü).

*Otomasyona katkı (`AutomationContribution`) — otomasyonun tabanı kontrol kartıdır*

| Kaynak | Durumu | Otomasyona katkısı |
|---|---|---|
| Kontrol kartı | Online / Offline / `null` | Aynen — **otomasyonu Online'a yalnızca kontrol kartı çeker** |
| Diğer cihaz | Offline | **Warning** |
| Diğer cihaz | Online | **Yok** (otomasyonu iyileştiremez) |
| Kamera (izleme açık) | Offline | **Warning** |
| Kamera (izleme açık) | Online / `null` | Yok |
| Kamera (izleme kapalı) | Herhangi | Yok |

Otomasyon her durum değişikliğinde tüm cihaz ve kameraların **o anki** durumundan sıfırdan hesaplanır;
"başarılı yoklama" için ayrı kural yoktur, Warning son düşük varlık düzelince kendiliğinden kalkar.
Kontrol kartı olmayan otomasyonun tabanı `null`'dır (en iyi hâli Bilinmiyor).

**Durum dökümü — "otomasyon neden bu renkte" (2026-10-12).** `GET /api/Automation/{id}/status-breakdown`
(`IAutomationStatusService.GetBreakdownAsync`, `AutomationStatusService.Breakdown.cs`) hesaplamanın gördüğü her kaydı
(kontrol kartı, izlemesi açık ya da durumu dolu aktif cihaz — kameralar dahil) kendi durumu, son görülme, son hata
ve **otomasyona yansıyan katkısıyla** döner. Katkı yukarıdaki tablonun AYNI kodudur (`AutomationContribution`; ayrı kamera kuralı
2026-10-22'de kalktı); ön yüz kuralı kopyalamaz, yalnızca `contribution`'ı okur. Ana sayfa haritasındaki otomasyon
panelinde "Durum nedeni" bölümü olarak görünür; panel açıkken otomasyonun hub grubuna abone olur, 30 sn yedek yoklama yapar. Salt okunurdur; durum geçmişi tutulmaz (yalnızca şu anki neden).

| Olay | Kontrol kartı | POS | Kamera | Otomasyon |
|---|---|---|---|---|
| Başlangıç | Online | Online | Online | **Online** |
| POS yoklaması başarısız | Online | Offline | Online | **Warning** |
| Kontrol kartı yoklaması başarısız | Offline | Offline | Online | **Offline** |
| Kontrol kartı yoklaması başarılı | Online | Offline | Online | **Warning** |
| POS yoklaması başarılı | Online | Online | Online | **Online** |
| Kontrol kartı bilinmiyor, POS Online | `null` | Online | — | **Bilinmiyor** |
| Kontrol kartı bilinmiyor, kamera Offline | `null` | — | Offline | **Warning** |

*Otomasyon ne zaman yeniden hesaplanır*

| Tetik | Zaman |
|---|---|
| Cihazın durumu yoklama, SCADA teması ya da `NoResponse` ile değişti | Anında |
| Kameranın durumu yoklamayla değişti | Anında |
| Diyagramda cihaz silme, cihaz/kamera izlemesini kapatma, kamerayı pasife alma | Tarama turunda (≤ 5 dk) |
| Pasif otomasyon | Hiç — durumu donar, cihaz ve kameraları yoklanmaz |
| Kartın `ScadaIsEnabled = false` | SCADA kanıtı gelmez (ingest / kart / komut reddedilir); yoklama çalışır |

**Zamanlama:** Worker son sonda anı olarak sondanın **bitişini** yazar, `IsDue` ise turun başlangıcıyla
karşılaştırır (bilinçli olarak böyle bırakıldı). Sonuç: `PingIntervalSec` tur aralığının
(`Monitoring:SweepIntervalSeconds`, 30 sn) tam katıysa hedef bir tur daha bekler (60 sn → fiilen 90 sn,
300 sn → 330 sn), değilse tur aralığının katına yukarı yuvarlanır.

**SignalR:** `/hubs/automation`, grup `automation:{automationId}`, istemci `Subscribe(automationId)` /
`Unsubscribe(automationId)` çağırır. Olaylar: `ChannelValuesChanged`, `DeviceStatusChanged`,
`AutomationStatusChanged`, `CommandCompleted`. **Özet grubu `automations` (2026-09-24):**
`SubscribeAutomations()` / `UnsubscribeAutomations()`; bu gruba yalnızca `AutomationStatusChanged` gider, o da
yalnızca otomasyon durumu **değişince** (`IAutomationNotifier.AutomationStatusChangedForAllAsync`; otomasyon grubu ise
`AutomationStatusChangedAsync` ile her ingest'te `LastSeen` için alır). Ana sayfa
haritası ve otomasyon listesi (`useAutomationOverviewLive`) olay gelince otomasyon listesini tazeler. Hub, REST ile **aynı** JSON ayarlarını kullanır
(`ProjectJsonOptions`) ki tip aynaları tutsun. İş katmanı `IAutomationNotifier` üzerinden
yayınlar; SignalR implementasyonu WebAPI'dedir.

Canlı yayın **hub başına tipli sözleşme** kalıbıyla yapılır: `Hub<IXHubClientContract>` + iş katmanında
`IXNotifier` + frontend'de kendi istemcisi (`automation-hub.ts`). Merkezî, konu/olay adı string'iyle çalışan genel
bir yayın altyapısı **bilinçli olarak yoktur** (2026-09-17 kararı — bir kez eklendi ve geri alındı). Müşteri
modülü yayın gerekiyorsa kendi hub'ını aynı kalıpla taşır (bkz. §10, `/hubs/signalization`).

**Kanal olayları (`ChannelEvent`):** Okuma yolu `POST /api/ChannelEvent/list` (sayfalı;
otomasyon + kanal + tarih aralığı, `OccurredAtUtc`'ye göre). HTTP yazım ucu **yoktur** — satırları
üç kaynak üretir (`Source`): ingest (`Ingest`), karttan okuma (`Sync`) ve başarılı çıkış komutu (`Command`, 2026-10-31).

Giriş/analog kanalda bir satır **üç koşul birden sağlanınca** yazılır: değer gerçekten değişti **ve** kanal giriş
yönlü (`Input` ya da `AnalogInput`) **ve** yeni değer `null` değil. Çıkış kanalında satır yalnızca başarılı komut değeri
değiştirince (`Command`) ve okuma son komuttan sapma bulunca (`Sync`, bkz. Komut) yazılır. Satır `Value`,
`PreviousValue`, `OccurredAtUtc` (sahada gerçekleştiği an) ve `ReceivedAtUtc` (bize ulaştığı
an) taşır; çıkışta değer fizikseldir (NC'de "aç" = `0`).

Yazılmayan üç durum ve gerekçeleri:

- **Aynı değerin tekrarı.** SCADA saniyede bir `IN7 = 1` gönderirse bir saat sonra tabloda
  3600 değil **1** satır olur.
- **Ingest'ten çıkış değeri.** Ingest `"O"` başlığını tanımaz; çıkışın satırları yalnızca komuttan (`Command`)
  ve okumadan (`Sync`) doğar. Komutun kendisinin kaydı (kim, aç/kapat, başarısızlar) `DeviceCommand`'dadır;
  son başarılı komutun değeri `IoChannel.CurrentValue`'da durur (bkz. Komut).
- **`null`'a düşen okuma.** "Kanal var ama okunamadı" durumunda `IoChannel.CurrentValue`
  null'a çekilir, ama `ChannelEvent.Value` non-nullable olduğu için olay satırı yazılmaz —
  yani okuma kesintisi olay geçmişinde görünmez, yalnızca anlık değerde.

Anlık değer bu tabloda değil, `IoChannel.CurrentValue` + `ValueUpdatedAt` alanlarında durur
ve üzerine yazılır.

**Dijital kanalda bu bir değişim günlüğüdür; analog kanalda fiilen telemetri tablosudur.**
0/1 kanalda satır yalnızca durum değişince doğar — durum değişimi zaten olayın kendisidir ve
tablo yavaş büyür. Analog bir kanalda (sıcaklık, akım) ise değer neredeyse her ingest'te
değişir, dolayısıyla **her ingest bir satır üretir**.

Bu bilinçli bir karardır (2026-09-10): analog geçmişi ayrı bir `TelemetryRecord` tablosu
yerine aynı tabloda tutuluyor. **Bedeli:** `ChannelEvent`'in büyümesini sınırlayan tek şey
artık saklama/temizlik işidir ve o iş **bilinçli olarak ertelenmiştir** — bkz. § 7.
Analog kanal kullanan bir kurulumda bu iş yazılana kadar tablo sınırsız büyür.

### 5.4 İzleme — kameralar

Kameralar `Device` **değildir**: pinleri yoktur, diyagramda durmazlar, verileri SCADA'dan
gelmez — bu platform onları kendisi yoklar.

- **Tek bir `MonitoredDevice` tablosu bilerek yoktur.** Her izlenen tip kendi tablosunu alır;
  bugün yalnızca `Camera`. Ortak alanları `IMonitoredAsset` *arayüzü* garanti eder.
  TPH kalıtımı, EF'in her şeyi tek tabloya toplaması yüzünden reddedildi. SNMP kapsam dışıdır.
- **Marka ayrıntıları tabloda değil, protokol profilindedir (2026-09-25).** `Camera` yalnızca
  kameranın kendi bilgisini tutar: IP, kimlik bilgileri, `Brand` (`CameraBrand` enum'u, int)
  ve izleme ayarları. RTSP portu (554), akım kanalları (Hikvision'da 101/102) ve tali akım
  desteği `Brand`'e karşılık gelen `ICameraProtocolProfile`'dadır. Bunlar
  bir tur kolon olarak tutuldu, ancak başka bir markada boş ya da anlamsız kalacakları için
  kaldırıldı; geri eklemeyin. Yeni marka eklemek için enum'a bir değer, yeni bir profil ve tek
  satırlık DI kaydı gerekir. Profili eksik marka varsa resolver ilk kullanımda hata fırlatır;
  sessiz geri düşüş yoktur. RTSP URL'i **asla kolon değildir**.
- **Kameraya yalnızca MediaMTX bağlanır, yalnızca RTSP ile; marka API'si kullanılmaz
  (2026-09-25).** Profilde markaya özgü tek iş `BuildRtspUrl`'dir ve o adresi yalnızca MediaMTX
  yolunun kaynağı kullanır (`EnsureLivePathAsync`). Üç tüketici de aynı yoldan (`cam_{id}_main`) okur:
  - **Canlı izleme:** `Kamera → MediaMTX → Tarayıcı` (WHEP); medya ASP.NET'ten geçmez.
  - **Anlık görüntü:** `Kamera → MediaMTX → FFmpeg → JPEG (stdout)`. Tek kare, JPEG proxy'si
    olarak sunucudan geçer. Hikvision ISAPI ve elle yazılmış Digest kodu kaldırıldı.
  - **Klip:** `Kamera → MediaMTX → FFmpeg → MP4`. Yeniden kodlama yok (`-c:v copy`), ses
    yok (`-an`; kameraların G.711 sesi MP4'te tarayıcıda çalmaz).

  **Neden arada MediaMTX var (kullanıcı kararı, 2026-09-25):**
  - Operatör canlı izlerken kayıt alırsa FFmpeg görüntüyü MediaMTX'ten yerel olarak okur. Kameraya
    ikinci bir ana akım bağlantısı açılmaz; otomasyon hattı (4G/VPN) aynı görüntüyü iki kez taşımaz ve
    kameranın oturum sınırı zorlanmaz.
  - Kimse izlemiyorsa MediaMTX kameraya bağlanır ve oturumu `sourceOnDemandCloseAfter` (10 sn)
    boyunca açık tutar. Giriş serisinin sonraki kareleri bu yüzden kameraya yeniden bağlanmaz.
  - Kazanç yalnızca kameraya bağlanma süresidir ve ancak gerçek bir hatta görünür; yerel testte iki
    yol aynı süreyi verdi (1,8–3 sn). Canlı izleme açıkken süreyi anahtar kare beklemesi belirler ve
    MediaMTX GOP tutmadığı için bu değişmez. O durumda en etkili hızlandırma kamerada
    "I Frame Interval"ı kare hızına eşitlemektir. Anlık görüntüdeki analiz kısaltması için aşağıya
    bakın.
  - **Bedeller:**
    - MediaMTX kapalıysa çekim de düşer.
    - FFmpeg kamerayı görmediği için kamera parolası yanlış, marka yanlış ve kamera kapalı
      durumları tek bir genel mesaja düşer: "Kamera görüntü vermiyor…". Ayrıntı MediaMTX'in
      logundadır.

  **Okuma izni:** `CameraMediaService.PrepareCaptureSourceAsync` (CameraManagement) önce yolu kurar (`EnsureSourcePathAsync`),
  sonra tarayıcıyla **aynı** bilet mekanizmasından bir bilet alır (`IssueStreamTokenAsync`). Adres
  `rtsp://scadex:{bilet}@127.0.0.1:{RtspPort}/cam_{id}_main` olur (`IMediaGateway.LiveRtspUrl`); bilet
  parola alanındadır ve auth kancası onu tarayıcınınki gibi doğrular. Host `127.0.0.1` sabittir
  (MediaMTX ile API aynı sunucudadır); port `MediaGateway:RtspPort` ayarıdır ve yml'deki
  `rtspAddress` ile eşleşmelidir (2026-09-27). MediaMTX RTSP okumasında auth'u yalnızca oturum kurulurken
  sorar. Ölçüldü: 60 sn ömürlü biletle 65 sn'lik klip kopmadan tamamlandı, kanca yalnızca başta
  çağrıldı. Her FFmpeg oturumu kancayı 3 kez çağırır (ilki kimliksiz, 401); bu, auth ucunun hız
  sınırının (5 sn'de 300) çok altındadır.

  FFmpeg tarafı `ICameraCaptureGateway` → `CameraCaptureGateway` (WebAPI/Utils) üzerinden gider. Geçit
  kaynak adresini dışarıdan alır; kamerayı da markayı da bilmez. Ayrıntılar:
  - **FFmpeg'in yeri:** `MediaGateway:FfmpegPath` ayarı (varsayılan
    `MediaTools/ffmpeg/ffmpeg.exe`; göreliyse `ContentRootPath` altından, mutlak da olur). Klasör **git'te yoktur**
    (exe GitHub'ın 100 MiB sınırını aşıyor) ve her kuruluma elle konur. Eksikse çekimler
    "FFmpeg bulunamadı" ile düşer.
  - **Klip iki adımdır.** FFmpeg `-t` süresini kaynaktan gelen *ilk paketten* sayar, ama kopyalama
    *ilk anahtar kareden* başlar. Tek adımda I-kare aralığı 2 sn olan kamerada 5 sn'lik klip
    ~4,5 sn çıkıyordu. Bu yüzden önce süre + `SnapshotTimeoutMs` kadar ham kayıt (Matroska)
    alınır, sonra ham dosya anahtar kareyle başladığı için tam süreye kırpılıp MP4'e (faststart)
    paketlenir. **Bedeli:** klip yola süre + bağlantı payı kadar (varsayılan +5 sn) bağlı kalır.
  - **Zaman aşımları.**
    - Anlık görüntüde süreç `SnapshotTimeoutMs` + 1 sn ile sınırlıdır. Payın sebebi, FFmpeg'in
      kendi RTSP `-timeout`'unun önce düşmesi ve "ulaşılamadı" ile "görüntü vermedi"nin ayırt
      edilebilmesidir.
    - Klipte sınır `SnapshotTimeoutMs` + ham süre + `ClipFinalizeGraceMs` + 1 sn'dir.
    - FFmpeg → MediaMTX bağlantısı yereldir ve her zaman `tcp`'dir. Kamera → MediaMTX taşımasını
      `RtspTransport` ayarı belirler ve bu ayar çekimler için de geçerlidir.
  - **Bilet ve parola sızmaz.** FFmpeg hata satırlarında kaynak adresini (içinde bilet) tekrarlar.
    Bu yüzden `FailureReason` (veritabanı ve istemci) yalnızca sabit Türkçe mesaj alır. Mesajlar
    şunlardır:
    - "Medya geçidi çekim biletini reddetti" (401);
    - "Medya geçidine ulaşılamıyor";
    - "Kamera görüntü vermiyor…" (kamera tarafındaki her şey);
    - zaman aşımı;
    - FFmpeg yok.

    Ham stderr yalnızca `rtsp://***@` ile maskelenip loglanır. Kamera parolası artık FFmpeg'in komut
    satırında da görünmez; orada yalnızca kısa ömürlü bilet vardır.
  - **Anlık görüntüde akış analizi kapalıdır** (`-analyzeduration 0 -probesize 32`,
    `InputArguments(skipProbe: true)`). FFmpeg akışın başını okuyup codec parametrelerini
    doğrulamaz, SDP'deki SPS/PPS'e (`sprop-parameter-sets`) güvenir.
    - **Ölçüm (2026-09-25):** gerçek kamera, 1920x1080 H.264, 25 fps, I-kare aralığı 2 sn; aynı
      MediaMTX sürümü.

      | Durum | Analiz açık | Analiz kapalı |
      |---|---|---|
      | Kimse izlemiyor (soğuk) | ort. 1,8 sn | ort. 0,64 sn |
      | Seri, 2.–5. kareler | 2,4–2,6 sn | ort. 0,97 sn |
      | Canlı izleme açık | ort. 2,1 sn | ort. 1,33 sn |

    - **Farkın nedeni:** Soğukta kamera yeni oturuma anahtar kareyle başlar ve tek bekleme
      analizdir. Yol açıkken FFmpeg sıradaki anahtar kareyi bekler (0–2 sn) ve analiz bu beklemeyle
      örtüşür.
    - **Dayandığı koşul:** kamera SPS/PPS'i SDP'de göndermelidir. İki Hikvision kamera gönderiyor;
      yeni marka için şart `ICameraProtocolProfile` doc'undadır. Göndermeyen kamerada kimse
      izlemiyorken alınan ilk kare düşebilir.
    - **Klipte analiz açıktır (bilinçli).** Analiz kapalıyken kare hızı çıkarılamaz (25 fps
      kamerada "50 tbr"); `-c copy` klibe yanlış kare hızı yazılabilir. Klipte kazanç da yalnızca
      kaydın ~1 sn erken başlamasıdır.

    ISAPI ile anlık görüntü ~0,2 sn sürüyordu. `CameraCapture.CapturedAtUtc` bu yüzden **karenin
    geldiği anda** yazılır.
- **MediaMTX ayrı bir süreçtir ve kameraya bağlanan tek bileşendir**; API onu başlatır ve kapanırsa
  yeniden başlatır (`MediaMtxSupervisorWorker`), yapılandırmasına dokunmaz, yalnızca Control API ile konuşur
  (`MediaGateway:ApiBaseUrl`, varsayılan `127.0.0.1:9997`). Kayıt özelliği kullanılmaz.
- **Yayın biletleri yola bağlıdır**, kısa ömürlüdür (60 sn) ve TTL içinde çok kullanımlıktır —
  MediaMTX oturum ortasında hook'u yeniden çağırabilir. Aynı bilet mekanizmasını sunucu içi çekim
  (FFmpeg) de kullanır. `POST /api/MediaGateway/auth`
  yalnızca `read` eylemini kabul eder, gövdesiz `200`/`401` döner (MediaMTX yalnızca duruma bakar).
- **Tali akım desteği markaya aittir, kamera başına bayrak yoktur (2026-09-25).** Hangi
  ekranın hangi profili isteyeceği bir **istemci kararıdır**: ızgara kutucuğu
  `StreamProfile.Sub` (`components/camera/camera-tile.tsx`), detay ekranı `StreamProfile.Main`
  (`views/app/cameras/detail.tsx`) ister. Profil `stream-ticket` çağrısında query string'den
  gider. Markanın profilinde `HasSubStream = false` ise `CreateStreamTokenAsync`, `Sub`
  isteğini **ana akım yoluna** (`cam_{id}_main`) düşürür. Ayrı bir `_sub` yolu açılmaz, böylece
  kameraya aynı akım için ikinci bir RTSP bağlantısı kurulmaz. İstemci farkı görmez, çünkü
  doğru yol WHEP adresinde gelir. Eski `MainStreamEnabled` / `SubStreamEnabled` bayrakları ve
  "kapalı profil 400 döner" kuralı kaldırıldı.
- **`SnapshotLocks` `static`'tir ve öyle kalmalıdır.** Servis scoped'dur; alan örnek bazlı
  olsaydı her istek kendi kilidini alır ve sürü koruması hiçbir işe yaramazdı. Snapshot'lar
  ayrıca `IDistributedCache` üzerinde birkaç saniye tutulur.
- **Klipler yalnızca ileriye dönüktür**; olay öncesi görüntü kapsanmaz — bu, sürekli kayıt
  tamponu isterdi ve "7/24 kayıt değiliz" gerekçesiyle çelişirdi. `ClipCaptureWorker` hosted
  service'i HTTP isteğini klip süresi kadar bekletmemek için vardır. **Paralel çalışır**
  (2026-09-10): kuyruktan alınan her çekim kendi görevinde başlar, eşzamanlılık sınırı yoktur.
  Bkz. § 7 yol haritası (g).
- **MediaMTX yolları düzenli olarak temizlenmez.** Klip yolu artık yoktur (2026-09-25; klip
  FFmpeg ile alınır). Canlı izleme yolları (`cam_{id}_{profile}`) yalnızca
  **kameranın kendisi değiştiğinde** silinir (`IDeviceChangeObserver` → CameraManagement): `CameraService.UpdateAsync`, bağlantıyı etkileyen
  bir alan (IP, marka, kullanıcı adı, parola) değiştiğinde ya da kamera
  pasife alındığında iki profilin yolunu da düşürür — aksi halde MediaMTX eski bilgilerle
  bağlanmaya çalışıp zaman aşımına düşerdi. Hiç dokunulmayan bir kameranın yolunu ise artık
  **`MediaPathCleanupWorker` gün sonunda düşürür**; izleyicisi olan ve kayıt yapan yollara
  dokunmaz (bkz. § 7 (f)).
- Çekim dosyaları `wwwroot/uploads/captures/…` altına düşer ve bu yüzden **kimlik doğrulaması
  olmadan** servis edilir; tek koruma tahmin edilemez `Guid` dosya adıdır. Süresi dolan
  dosyaları `CaptureRetentionWorker` siler; `CameraCapture` satırı kalır (§ 7).
- **Kamera parolası düz metin saklanır ve okuma DTO'sunda düz metin döner** (kapalı ağ; bu
  aşamada gizlenmesi istenmedi). Bilinçli olarak bir koruyucu/şifreleme katmanı yoktur.
  `PUT`'ta parola üç durumludur: `null` = dokunma, `""` = temizle, dolu = değiştir.
- **`VideoCodec` yoktur.** Sahada yalnızca H.264 kullanılıyor ve transcoding yok; codec bir
  veri değil, bir kurulum varsayımıdır.

Uçlar: `GET|POST|PUT /api/Camera`, `GET /api/Camera/automation/{automationId}`,
`POST /{id}/stream-ticket`, `GET /{id}/snapshot`, `POST /{id}/capture`, `GET /{id}/captures`.

**Yoklamanın HTTP yüzeyi yoktur.** Kameranın ayakta olup olmadığını `MonitoredAssetProbeWorker`
yazar (§ 7 (d)); istemci durumu `CameraDto.deviceStatusId` üzerinden okur. İzlenen bir kameranın
`Offline`'ı **otomasyona `Warning` olarak yansır** (2026-09-24; § 5.3 "Canlılık") — kamera arızası SCADA
arızasıyla aynı renge boyanmasın diye `Offline` değil.

### 5.5 Yönetim uçları (eski "generic CRUD")

**2026-10-14'te istemcinin çağırmadığı bütün uçlar kaldırıldı:** `{id}`, `{id}/base`, `list/base`, `selectlist`,
`pagination`, `datatable/{client,server}` ve `DeviceCommand`, `DeviceStatus`, `DeviceType`, `Pin`, `IoChannel`,
`Connection`, `DiagramAnnotation`, `ComponentTemplatePin` controller'ları; yalnızca onlara hizmet eden servis
metotları, 7 servis (`Device`, `DeviceStatus`, `DeviceType`, `Pin`, `Connection`, `DiagramAnnotation`,
`ComponentTemplatePin`), 18 DTO ve AutoMapper eşlemeleri de gitti. Ölçüt: ön yüz, SCADA (`Scada`), MediaMTX
(`MediaGateway/auth`) ve WPF istemcisi dışında HTTP istemcisi yok. `Account` uçları (kimlik protokolü) olduğu gibi kaldı.
Kalanlar ekranların kullandıklarıdır — `Automation` (`list`, `{id}/status-breakdown`, `{id}/update`, POST, PUT), `Company`/`Role`
(`list`, POST, PUT), `User` (`list/detail`, POST, PUT, `{id}/identity-card`), `Permission/list`, `RolePermission`
(`role/{id}`, sync), `UserRole` (`user/{id}`, sync), `Device` (`{id}/command`, `{id}/commands`). Repository'ler ve Core'un
dinamik filtre/sayfalama motoru genel altyapı olarak durur.

**Kullanıcı / rol / izin yönetimi (2026-09-11).** Ekranlar `/admin/users` ve `/admin/roles`.
Silme yoktur (`IActivatableEntity`); pasife alma tek yoldur.

- Kullanıcının rolleri tek istekte eşitlenir: `PUT /api/UserRole/user/{userId}/sync` (gövde rol
  **adları**; `RolePermission` sync'inin aynası, tek transaction). Tanımsız ad ya da **yeni**
  eklenen pasif rol `400`'dür (`errors.roleNames`); zaten atanmış pasif rol listede kalabilir.
  Tekil `Assign` / `Remove` uçları duruyor.
- Kendi hesabını pasife almak `400`'dür (`errors.IsActive`) — login `IsActive`'e baktığı için
  yönetici kendini kilitlerdi. Pasife alınan kullanıcının refresh token'ları iptal edilir ve
  `RefreshAuth` pasif kullanıcıyı `403` ile reddeder.
- Pasif rol izin türetmez (`AuthService.GetPermissionCodesAsync` `IsActive` filtreler); rol
  claim'i yine yazılır.
- Sistem rolleri (`IsImmutable` — seed'deki dördünün hepsi) yeniden adlandırılamaz ve pasife
  alınamaz (`403`), ama **izinleri düzenlenebilir**; kilitlenseydi izin ekranı seed rolleri için
  işe yaramazdı.
- `UserDetailDto` artık `UserName`, `RoleDto` artık `IsImmutable` taşır. ~~Parola sıfırlama ucu bilinçli olarak yoktur~~ —
  **2026-10-14:** yönetici parolayı Kullanıcılar tablosundaki "Parola değiştir" ile değiştirir (`PUT /api/User/{id}/password`,
  `ManageUsers`; sıfırlama token'ıyla, eski parola sorulmaz). Kullanıcının kendi parolasını değiştirdiği bir ekran yoktur.

---

## 6. API sözleşmesi kuralları

- **Yanıt zarfı yoktur.** `Result<T>.Success(data)` → `200` + çıplak DTO;
  `Result.Success()` → boş `200`. Create uçları `{ "id": "…" }` döner.
- **Hatalar RFC 7807 `ProblemDetails`'tir.** `ErrorType` → HTTP: `Failure` → 500,
  `NotFound` → 404, `Validation` → 400, `Forbidden` → 403. Gövdedeki `code` uzantısı **HTTP
  kodu değildir**; istemci `status`'a bakmalıdır.
- **Enum'lar sayı olarak serileştirilir** ve boşlukludur: `PinFunction.General = 99`,
  `DeviceType` 1..12 (0 yok), `CommandStatus` 1..4 (0 yok),
  `StreamProfile` {1,2}, `CaptureType` {1,2}, `CaptureStatus` 1..3. (`JsonStringEnumConverter`
  bilerek kayıtlı değil.)
- **Alan adları camelCase, ama sözlük anahtarları dönüştürülmez** — `DictionaryKeyPolicy`
  bilinçli olarak `null`, bu yüzden `ProblemDetails.errors`'ın anahtarları FluentValidation'dan
  geldiği gibi **PascalCase** kalır (`"Camera.Brand"`, `"Devices[0].Id"`). İstemci tarafında
  telafi edilir; iki taraftan birini "düzeltmeyin".
- **`null` alanlar gövdede kalır** (`DefaultIgnoreCondition = Never`), yani bir alanın yokluğu
  ile `null` olması istemci için ayırt edilebilir.
- Gelen gövde PascalCase de olsa bağlanır (`PropertyNameCaseInsensitive`), sayılar string'ten
  de okunabilir (`"1"` → `1`).
- **409 / optimistic concurrency / `rowVersion` yoktur** — tek operatörlü sistem, son yazan kazanır.
- **Hiçbir servis metodu `companyId` almaz ve hiçbir yerde `IgnoreQueryFilters` çağrılmaz** —
  çok kiracılılık sonradan tek bir global query filter olarak, imza değiştirmeden gelebilsin diye.
- Rate limit politikaları controller'lara **açıkça** `[EnableRateLimiting]` ile takılır:
  `Default` (50/10 sn, kullanıcı ya da IP bazlı), `Scada` (300/5 sn, IP bazlı — tüm otomasyonlar
  SCADA'nın tek IP'sini paylaştığı için varsayılan sınır boğardı), `MediaGateway` (300/5 sn).
  **Bir attribute'ta adı geçen politika `Program.cs`'te tanımlı değilse middleware istisna
  atar ve o uç HER istekte 500 döner** — politika adı silmeden/yeniden adlandırmadan önce
  `RateLimiterKey`'e bakın (`Scadex.Business/Utils/RateLimiting`). **Modüller (§ 10) de aynı
  politikadadır (2026-10-26, 2026-09-11'deki "modül uçları sınırsız" kararının yerine):** modül
  controller tabanı `Default`'u taşır; adlar bu yüzden Business'tadır (modül WebAPI'ye referans
  veremez). SignalR hub'ları bilerek dışarıdadır — uzun yoklamaya düşen bağlantıda her mesaj bir
  istek olur; yalnızca RemoteDesk'in `PcHub` negotiate'i kendi IP politikasındadır.
- `AddJwtBearer`'ın `OnMessageReceived`'ı token'ı query string'den okur, ama **yalnızca
  `/hubs` yolları için** (WebSocket el sıkışması Authorization header taşıyamaz). Bunu
  normal uçlara genişletmeyin.

---

## 7. Şu anki durum — dürüst envanter

### Kapatılanlar

Bu blokta duran dört acil madde **kapandı** (bkz. aşağıdaki "kabul edilmiş risk" istisnası):

1. ~~Çözüm derlenmiyor~~ — `Program.cs`'e eksik iki `using` eklendi
   (`Scadex.WebAPI.BackgroundServices`, `Scadex.WebAPI.Hubs`); `dotnet build` yeşil.
2. ~~`Migrations/` klasörü yok~~ — `InitialCreate` üretildi ve uygulandı. Doğrulandı: `Pin` ve
   `ComponentTemplatePin` için `RelativeX/Y` 0..1 `CHECK`'leri, `CK_Connection_DistinctPins`,
   `IX_IoChannel_AutomationId_Direction_ChannelNumber` ve `IX_Connection_SourcePinId_TargetPinId`
   (`WHERE IsDeleted = 0`) migration'da yerinde (`IX_Device_AutomationId_ExternalCode` de oradaydı;
   kolonla birlikte 2026-09-27'de kaldırıldı). Seed indi:
   5 DeviceStatus, 12 DeviceType, 10 Permission, **19 şablon + 190 pin**, 4 rol, admin, 1 şirket.
3. ~~Port tutarsızlıkları~~ — **kanonik adres `http://localhost:5208`**. `mediamtx.yml`
   (`authHTTPAddress`), `Scadex.WebUI/.env.development`, `.env.production` ve
   `axios-helper.ts`'teki yedek değer bu adreste birleştirildi. (`src/lib/diagram/template-image.ts`
   içindeki yorum hâlâ eski `:7042`'yi anıyor — yalnızca yorum, davranış etkilenmiyor.)

**Kabul edilmiş risk — AutoMapper 14.0.0.** NuGet `NU1903` (yüksek önem, GHSA-rvv3-g6hj-g44x)
uyarısı veriyor. **Yükseltilmeyecek:** AutoMapper 15 ticari lisans istiyor. Bu bir yapılacak iş
değil, bilinçli bir karardır; `dotnet build` çıktısındaki 5 uyarı bu yüzden beklenen gürültüdür.

### Bilinçli boşluklar (unutulmadı, sıraya alındı)

- ~~**Yetki zorlanmıyor.**~~ **Kapandı (2026-10-14)** — § 5.1. Denetim **controller/policy katmanındadır**,
  `DeviceCommandService.SendAsync` içinde değil: Sinyalizasyon motoru (§ 10) kilit ve siren komutlarını HTTP kullanıcısı
  olmadan bu servisten gönderir; servis içi bir izin kontrolü onu bloke ederdi. Hâlâ açık: **cihaz/otomasyon bazlı izin yok**
  (`ControlOutput` olan her otomasyona komut gönderir) — fiziksel geçiş yetkisinden (operatör hangi kapıyı açabilir) farklı bir
  sorudur ve çakışmaz.
- **Pasife alınan kullanıcının access token'ı süresi dolana kadar (24 sa) geçerlidir.** İstek
  başına `IsActive` kontrolü yok; pasife alma yalnızca yeni girişi ve `RefreshAuth`'u keser.
  Rol / izin değişikliği de aynı sebeple kullanıcının **bir sonraki** giriş ya da yenilemesinde
  token'a yansır (§ 5.5).
- ~~Yoklama servisi yok~~ — **yazıldı (2026-09-10)**, bkz. (d).
- ~~MediaMTX yolları birikiyor~~ — **günlük temizlik yazıldı (2026-09-10)**, bkz. (f).
  Klip kaydı FFmpeg'e taşındığı için (2026-09-25) artık klip yolu da oluşmuyor.
- ~~Ayarlar uzaktan düzenlenemiyor~~ — **veritabanına taşındı ve ekranı yazıldı (2026-09-10)**,
  bkz. (e). `/cameras/settings` (2026-10-29'a kadar `/admin/settings`); kaydedilen değer yeniden başlatma olmadan etkili.
- **Kiracı izolasyonu yok** (§ 6'daki gerekçeyle sonradan tek noktadan gelecek).
- **Kontrol kartı yalnızca MAC ile "kimlik doğrular" (2026-10-28, kullanıcı kararı).** `DeviceId` header'ı gizli bir değer
  taşımaz; MAC'i bilen (ağı dinleyen) kart adına giriş değeri ve kart okuması gönderebilir. HTTPS de zorunlu değil. MAC tekilliği
  denetlenmez. 2026-10-25 – 2026-10-28 arasındaki Basic Auth sırrı SCADA sözleşmesine uyum için kaldırıldı.
- **Ayrı bir `TelemetryRecord` tablosu yok — bilinçli.** 2026-09-10'da analog kanalların
  geçmişinin de `ChannelEvent`'te tutulmasına karar verildi (`ChannelEventService`'teki koşul
  `Input` **ve** `AnalogInput`'u kapsıyor). Analog kanalda tablo artık bir zaman serisi gibi
  davranır; dijital kanalda değişim günlüğü olmayı sürdürür. "Örnekleme kesintisiz miydi"
  sorusu hâlâ cevaplanamaz — `null`'a düşen okuma satır üretmez (§ 5.3).
- **`ChannelEvent` için saklama/temizlik işi YOK — bilinçli olarak ertelendi (2026-09-10).**
  Yazan tek yol ingest, silen hiçbir yol yok. Dijital kanallarda tablo yavaş büyür, ama aynı
  gün **analog kanallar da olay üretmeye başladı**: analogda değer neredeyse her ingest'te
  değiştiği için her ingest bir satır demek. Yani analog kart kullanan bir kurulumda tablonun
  büyümesini sınırlayan hiçbir şey yok ve **bu bilinerek kabul edildi** — saklama politikasını
  proje sahibi sonra kendisi ekleyecek. Sormadan bir silme işi yazmayın.
- **ÖLÇÜLDÜ (2026-09-10) — silinmiş kanalın olay satırları listeden tamamen düşüyor.**
  Repository yorumunun iddia ettiği gibi "türev alanlar null gelir" **değil**: satır hiç
  gelmiyor. `ChannelEvent.IoChannelId` non-nullable olduğu için `ProjectTo` INNER JOIN üretiyor
  ve `IoChannel`'ın soft-delete filtresi satırı boşa düşürüyor. **Yan bulgu:** sayfalama sayacı
  join'siz hesaplandığından `dataCount` dolu kalıyor — istemci "3 kayıt" görüp **boş tablo**
  çiziyor. Yorum ölçüm sonucuyla düzeltildi (`ChannelEventRepository.cs`).
  **Bugün ulaşılamaz durumdur:** hiçbir yazım yolu `IoChannel` silmiyor — cihaz silmek
  kanalları yerinde bırakıyor (§ 5.2). Bu yüzden kod yeniden yapılandırılmadı; kanal silen bir
  yol eklenirse olay geçmişi sessizce kaybolacağı için o gün birlikte ele alınmalı.
- ~~Çekim saklama temizliği yok~~ — **yazıldı (2026-09-10)**. `CaptureRetentionWorker` her gün
  `Jobs:CaptureRetentionSweepHour` saatinde (varsayılan 04:00) süresi dolmuş çekimlerin
  **dosyasını** siler. **Satır silinmez:** `RelativePath` null'lanır, çekimin yapıldığı bilgisi
  geçmişte kalır. Dosya silinemezse `RelativePath` korunur — kolonu null'lamak, diskte duran
  dosyayı bir daha bulunamaz hâle getirip kalıcı çöp bırakırdı.
  **Açık uç:** `Status` `Available` olarak kalıyor; süresi dolmuş bir çekim ancak
  `RelativePath == null` **ve** `ExpiresAt` geçmişte olmasından anlaşılıyor. Ayrı bir
  `CaptureStatus.Expired` değeri eklenmedi (sözleşme değişikliği olurdu).
- ~~`DeviceCommandController` generic Create/Update/Delete/Restore uçlarını taşıyor~~ — **kaldırıldı (2026-10-14)**, § 5.5.
- ~~E-postasız kullanıcı oluşturmak 500 dönüyor~~ — **düzeltildi (2026-10-14)**, § 5.1.
- **Test paketi yok.** Otomatik kontroller yalnızca `dotnet build` ve frontend tarafında
  `typecheck` / `lint` / `build`. Davranış, uygulamayı çalıştırarak doğrulanır.
- **`docs/api-contract/` karşılığı bu depoda henüz yok.** Sözleşme dokümanı taşınana kadar
  tek doğruluk kaynağı DTO'ların kendisidir.

> **Ölçüm nasıl yapıldı.** Cihaz + giriş kanalı oluşturuldu, `POST /api/Scada/ingest` ile
> `IN7` üç kez değiştirilerek 3 olay satırı üretildi ve listelendi. Ardından cihaz diyagram
> deltasıyla silindi: `Device.IsActive = 0`, 10 pin `IsDeleted = 1`, **ama `IoChannel.IsDeleted`
> hâlâ 0** — yani "cihazı silmek kanalı silmez" (§ 5.2) kuralı yüzünden liste hiç bozulmadı.
> Senaryoyu gerçekten kurmak için kanal doğrudan SQL ile `IsDeleted = 1` yapıldı; ancak o zaman
> liste boş döndü. Kanal geri alındı.

### Yol haritası — sırada ne var

**(a)** ~~Derleme hatalarını kapat, ilk migration'ı üret, veritabanını ayağa kaldır.~~
**TAMAMLANDI (2026-09-10).** Duman testi geçti: login → `permission` claim'leri, palet (10
şablon), otomasyon oluşturma, diyagram delta kaydı (10 pin + 8 kanal şablondan türetildi) ve
`POST /api/Scada/ingest` → `ChannelEvent` üretimi uçtan uca çalışıyor.

**(b)** ~~İzin zorlaması~~ **TAMAMLANDI (2026-10-14)** — § 5.1: merkezi policy kaydı + `[RequirePermission]`, ön yüzde
menü/rota/düğme gizleme, diyagramda salt okunur kip; aynı iş kapsamında istemcinin kullanmadığı uçlar kaldırıldı (§ 5.5).
Açık kalan: cihaz/otomasyon bazlı izin.

**(c) `Scadex.WebUI` — büyük kısmı yazıldı.** Diyagram editörü (React Flow; palet, ortogonal
kablo, hizalama, özellik paneli, kaydedilmemiş değişiklik koruması), SignalR üzerinden canlı
değer katmanı (`lib/diagram/live-store.ts` + `hooks/use-diagram-live.ts`), kamera ızgarası ve
WHEP oynatıcı (`lib/media/whep.ts`; kamera oturumu `modules/cameramanagement/`), auth akışı ve admin ekranları (şirket, kamera, şablon) ayakta.

~~Olay listesi ekranı~~ — **yazıldı (2026-09-10)**: `views/app/events/`, rota `/events`.
Otomasyon zorunlu (sunucu otomasyonsuz isteği 400'lüyor), kanal ve tarih aralığı isteğe bağlı, sayfa
boyutu 25'te sabit. Yazarken **iki mevcut hata** çıktı ve düzeltildi:

- `PaginationResponse.HasNext` bir eksik sayıyordu (`Page + 1 < PageCount`). 36 satır / 25 =
  2 sayfa kurulumunda 1. sayfada `false` dönüp **son sayfayı erişilemez** kılıyordu; artık
  `Page < PageCount`. Bugüne kadar hiçbir istemci bu alanı okumadığı için görünür etkisi yoktu.
- Damgalar `datetime2` sütunundan `DateTimeKind.Unspecified` olarak dönüyor, dolayısıyla JSON'da
  **`Z` soneki yok** (`"2026-09-10T09:06:56.4089716"`). Çıplak `new Date(...)` bunu yerel saat
  sayıp damgayı kaydırır; ekran eksikse `Z`'yi ekleyen bir yardımcı kullanıyor.

~~Ayar ekranı~~ — **yazıldı (2026-09-10)**: `views/admin/settings/`, rota `/admin/settings` (2026-10-29'dan beri CameraManagement modülünde: `/cameras/settings`).
İki ayrı form (medya geçidi, kamera çekimi) tek ekranda; sekme değil kart, çünkü uçlar,
tablolar ve önbellek anahtarları da ayrı ve bir grubu kaydetmek diğerine dokunmuyor.
Formlar sunucu verisiyle `useForm({ values, resetOptions: { keepDirtyValues: true } })` ile
eşitleniyor — `useEffect` + `reset` kalıbı bilerek kullanılmadı. Zod şemaları sunucudaki
`FluentValidation` kurallarının **elle tutulan kopyasıdır**; codegen yok, sunucudaki kural
değişirse şema da elle değişmeli.

~~Kullanıcı/rol/izin yönetimi ekranları~~ — **yazıldı (2026-09-11)**: `views/admin/users/`
(`/admin/users`) ve `views/admin/roles/` (`/admin/roles`); kurallar § 5.5'te. Kart ızgarası +
dialog kalıbı firma ekranıyla aynı, tek fark dialogların `useEffect` + `reset` yerine koşullu
mount + `key` ile tazelenmesi.

**(d)** ~~`IMonitoredAsset` yoklama background servisi.~~ **TAMAMLANDI (2026-09-10).**

`MonitoredAssetProbeWorker` (WebAPI/BackgroundServices) `StatusCleanupWorker` (eski adı `OfflineDeviceChecker`) kalıbını izler.
**Tipe özel değildir:** kayıtlı her `IMonitoredAssetProbeSource` üzerinden döner, tipleri hiç
bilmez. Yeni bir izlenen tip eklemek = yeni bir kaynak implementasyonu + tek satırlık DI kaydı;
worker değişmez. Kaynaklar: `DeviceProbeSource` (2026-09-24) — izlemesi açık ve şablonu `IsMonitorable` olan diyagram
cihazları (kameralar dahil; `CameraProbeSource` 2026-10-22'de kalktı), kontrol kartı hariç; `ControlCardProbeSource` (2026-10-28) —
kontrol kartı, kendi sondasıyla (`TryProbeAsync`: kartın `/status` okuması, `null` dönen kaynakta worker TCP/ICMP yapar). Sonucu
`IAutomationStatusService` yazar.

Alınan kararlar:

- ~~**ICMP dalı yok**~~ — **2026-10-12'de değişti:** `MonitoringPort` doluysa TCP connect, boşsa ICMP
  ping (`System.Net.NetworkInformation.Ping`, aynı `ProbeTimeoutMs`); port artık zorunlu değil
  (`DeviceUpdateRequestValidator`). Ping yalnızca "makine ağda" der, hizmetin ayakta olduğunu kanıtlamaz; ICMP'si
  güvenlik duvarında kapalı hedef sağlamken Çevrimdışı görünür — öyle bir cihaza port girilir. Eskiden
  portsuz varlık atlanıp `Warning` loglanırdı. Kamerada boş bırakılan izleme portunu `CameraService` (Create/Update) markanın
  RTSP portuyla doldurur (`ICameraProtocolProfile.RtspPort`, 2026-09-25), dolayısıyla API
  üzerinden oluşturulan kamerada alan hiç null olmuyor.
- **Periyot varlık başınadır** (`PingIntervalSec`); worker `Monitoring:SweepIntervalSeconds`
  (30 sn) aralıklarla tur atar ve yalnızca periyodu dolanları yoklar. Son yoklama anı
  **bellekte** tutulur — bunun için kolon yok ve `LastSeen` uygun değil, çünkü o yalnızca
  ulaşıldığında yazılıyor; ona bakılsaydı erişilemeyen varlık her turda yeniden yoklanırdı.
- Sonuç `CameraService.RecordProbeResultAsync`'in bugünkü politikasıyla yazılır: durum
  değişmedikçe yazma, `LastSeen` bilinçli istisna.
- **`POST /api/Camera/{id}/probe-result` kaldırıldı** — yoklama frontend'in tetiklediği bir
  akış değildir. Servis metodu kaldı, HTTP yüzeyi gitti; `CameraProbeResultDto` yerine
  tip-bağımsız `MonitoredAssetProbeResultDto` geçti. Frontend'deki `recordCameraProbeResult`
  ve TS aynası da silindi.
- **Yol boyunca bulunan hata:** eski `CameraProbeResultDtoValidator`, `Error` alanına koşulsuz
  bir `NotEmpty()` koyuyordu — yani **başarılı** bir yoklama (`Reachable = true`, `Error = null`)
  doğrulamadan hiçbir zaman geçemezdi. Yeni DTO'da kural `.When(v => !v.Reachable)` ile
  koşullandırıldı.

Doğrulandı: ulaşılabilir hedef → `DeviceStatusId = 1 (Online)`, `LastSeen` dolu,
`LastConnectionError` null; kapalı port → `DeviceStatusId = 0 (Offline)`,
`LastConnectionError = "Baglanti hatasi (ConnectionRefused): …"`.

**(e)** ~~`MediaGatewaySettings` ve `CameraCaptureSettings` veritabanına taşınır.~~
**TAMAMLANDI (2026-09-10).**

Tip başına **tek satırlık tablo** (`MediaGatewaySetting`, `CameraCaptureSetting`; `Id = 1`),
migration ile tohumlanır. Okuma yolu ayar nesnesi başına **ayrı bir servistir** —
`IMediaGatewaySettingService` ve `ICameraCaptureSettingService` — ve `ICacheService` ile
önbeleklenir; her yazma kendi anahtarını düşürür.

- **`appsettings.json` bu ayarları ARTIK HİÇ TAŞIMAZ.** `MediaGateway` ve `Cameras` bölümleri
  kaldırıldı; geri düşüş de okunmuyor. Satır bulunamazsa sınıf varsayılanlarına (seed ile aynı
  değerler) düşülür ve `Warning` loglanır. Buraya bölüm geri eklemek sessizce yok sayılır.
- **Adlandırılmış `HttpClient` yine `Program.cs`'te kurulur**, ama `BaseAddress` ve `Timeout`
  orada **verilmez**: `MediaMtxGateway` her `CreateClient` çağrısından sonra ikisini de
  ayardan uygular (`CreateConfiguredClient`). `CreateClient` her çağrıda yeni bir `HttpClient`
  döndürdüğü için bu güvenlidir — kullanılmış bir client'ın `Timeout`'unu değiştirmek istisna
  atardı. Böylece **açılışta pişen adres** ve **5 sn hard-code `Timeout`** (ki
  `ApiTimeoutMs` hiç okunmuyordu) tuzaklarının ikisi de kapandı.
- `ServiceRegistration.cs`'teki `.Get<T>()` **singleton anlık görüntü** kayıtları kaldırıldı.
  `ICaptureFileStore` singleton'dan **scoped**'a çekildi (çekim kökü artık scoped bir
  servisten geliyor).
- **Süre alanı sözleşmesi:** istemci `sourceOnDemandCloseAfterSec` olarak **saniye** gönderir;
  MediaMTX'in istediği `"10s"` biçimine çeviri yalnızca servis içinde yapılır.
- Uçlar: `GET|PUT /api/MediaGatewaySetting`, `GET|PUT /api/CameraCaptureSetting`. Tablo tek
  satırlık olduğu için kimlik taşıyan uç yoktur.

**Doğrulandı (yeniden başlatma olmadan):** `MaxClipDurationSec` 600 → 5 yapıldıktan hemen sonra
10 sn'lik klip isteği `400` ile reddedildi; `ApiBaseUrl` boş bir porta çevrildiğinde
`stream-ticket` yeni adrese gidip başarısız oldu, eski adrese düşmedi.

Ekranı da yazıldı — bkz. (c).

> **2026-09-27 — medya geçidi için geri alındı.** `MediaGatewaySettings` yeniden
> `appsettings.json > MediaGateway`'dedir (`IOptions`);
> `MediaGatewaySetting` tablosu (`RemoveMediaGatewaySetting` migration'ı), servisi, `GET|PUT
> /api/MediaGatewaySetting` ucu ve ekran kartı kaldırıldı. Gerekçe: MediaMTX kendi
> `mediamtx.yml`'siyle çalışıyor ve port/adres alanları o dosyayla
> **elle** eşleşmek zorunda; ekrandan tek tarafı değiştirmek sistemi sessizce bozuyordu. Eşleşme
> listesi yml'nin başındadır. Yeni alanlar: `RtspPort` (eski `InternalRtspBaseUrl` sabiti) ve
> `FfmpegPath` (eski `FfmpegRelativePath` sabiti); süre `SourceOnDemandCloseAfterSec` (saniye).
> Değişiklik yeniden başlatma ister. Kamera çekim ayarları DB'de kalmaya devam eder.
> Aynı gün: `mediamtx.exe` Windows servis protokolünü uygulamadığı için (`sc create` → 1053) ayrı
> servis yerine **API başlatır ve gözetir** (`MediaMtxSupervisorWorker`, `MediaGateway:MediaMtxPath`).

**(f)** ~~Günlük MediaMTX yol temizliği background servisi.~~ **TAMAMLANDI (2026-09-10).**

`MediaPathCleanupWorker` her gün `Jobs:MediaPathCleanupHour` saatinde (varsayılan 03:00,
yerel saat) çalışır. `IMediaGateway.ListPathsAsync` eklendi: `v3/config/paths/list` (kayıt
bayrağı) ile `v3/paths/list` (izleyici sayısı) **birleştirilerek** okunur — yalnızca birine
bakmak ya kayıttaki ya da izlenen yolu kaçırırdı. İki uç da sayfalı olduğu için liste sonuna
kadar okunur.

**Üç koruma kuralı** (şüpheli her durumda korur — yanlış silmenin bedeli, beklemenin
bedelinden büyüktür):

1. **Bizim üretmediğimiz yollara hiç dokunulmaz.** Yalnızca `cam_` önekli adlar aday olur
   (`IMediaGateway.IsManagedPathName`). 2026-09-25'ten önce `clip_` da adaydı; klip FFmpeg'e
   taşınınca çıkarıldı. Bu kural şart: `mediamtx.yml` içinde **`all_others`** adında bir girdi
   var ve silinseydi geçit komple yapılandırmasız kalırdı.
2. **`record: true` olan yol asla silinmez** — yolu düşürmek yazılmakta olan segmenti yarıda
   keserdi. Klip kaydı artık MediaMTX'te yapılmıyor (2026-09-25), ama elle kayıt açılmış bir yol
   için kural **korundu**.
3. **İzleyicisi olan (`readers > 0`) yol silinmez** — birinin ekranındaki yayın kesilirdi.

Doğrulandı (gerçek MediaMTX v1.20.1 üzerinde): izleyicisiz `cam_…_sub` **silindi**,
`record: true` olan `clip_999` **korundu**, `all_others` **hiç dokunulmadı**.

**(g)** ~~Klip çekiminin paralelleştirilmesi.~~ **TAMAMLANDI (2026-09-10).**

`ClipCaptureWorker` kuyruktan aldığı her çekimi kendi görevinde başlatır; öncekinin
`Task.Delay(klip süresi)`'sini beklemez. **Sınırsız paralel**, eşzamanlılık sınırı yok.

> **2026-09-25:** Klip MediaMTX'ten FFmpeg'e taşındı (§ 5.4). Aşağıdaki `clip_` yolu,
> `RecordRoot`, `FindNewestClip` ve `DeletePathAsync` anlatımı tarihçedir. Bugün her çekimin
> kendi FFmpeg süreci ve kendi geçici klasörü (`%TEMP%/scadex-clips/{captureId}`) var; paralellik
> kuralı ve kapanışta bekleme aynen geçerli.

- **Çakışma yok**, çünkü akıştaki her şey çekim bazlıdır: yol adı `clip_{captureId}`, geçici
  klasör `RecordRoot/clip_{captureId}`, `FindNewestClip` taraması, `TryDeleteTempDirectory` ve
  `finally`'deki `DeletePathAsync`. Her çekim ayrıca **kendi DI scope'unu** açar — `DbContext`
  paylaşılamaz.
- **`SingleReader = true` KALDI.** Kaldırılması "çok tüketiciye geçilirse" şartına bağlıydı;
  geçilmedi: kanalı okuyan hâlâ tek bir döngü, paralellik okumada değil **işlemede**. Bayrağın
  yorumu bunu açıklayacak şekilde güncellendi.
- Kapanışta devam eden çekimler beklenir (`Task.WhenAll`) — yarıda kesilen çekim, düşürülmemiş
  bir MediaMTX yolu ve silinmemiş bir geçici klasör bırakırdı.
- Görevler beklenmediği için istisnalar görev **içinde** yakalanır; aksi halde gözlenmemiş
  istisna olarak kaybolurdu.

**Ölçüldü:** iki klip çekimi arka arkaya kuyruğa alındı; `CapturedAtUtc` (yol kurulduktan hemen
sonra yazılır) damgaları **5,8 ms** arayla düştü. Seri çalışsaydı ikincisi ~12 sn sonra
başlayacaktı. Her iki çekimin `finally` bloğu da kendi yolunu düşürdü.

**Eski risk (2026-09-25'te kapandı):** aynı kameradan eşzamanlı çekimler kameraya ayrı ayrı RTSP
oturumu açıyordu. Bugün her çekimin kendi FFmpeg süreci var, ama hepsi MediaMTX'in tek canlı
yolundan okur. Kameraya ana akım için tek oturum açılır; eşzamanlı çekim ve izleyici sayısı
kameranın oturum sınırını zorlamaz.

**(h)** ~~Kart okuyucu ingest'i.~~ **TAMAMLANDI (2026-09-11)** — `POST /api/Scada/card`, § 5.3.
Okuyucu kimliği gövdede yok: kartın hangi kapıyı açacağına gözlemci (modül) karar veriyor.

**(i)** Geçiş kontrolü — **müşteriye özel modül olarak yazıldı (2026-09-11)**, bkz. § 10.
Genel otomasyon / iş akışı motoru (`Docs/data-structor.md` § 4.1) hâlâ yazılmadı; gelirse
modülün yayınladığı olayları tetikleyici olarak tüketebilir.

**(j)** ~~Saklama ve temizlik işleri.~~ **KISMEN TAMAMLANDI (2026-09-10).** Çekim dosyaları için
`CaptureRetentionWorker` yazıldı. **Kanal olayları için hâlâ hiçbir temizlik yok ve bu bilinçli**
— proje sahibi saklama politikasını kendisi ekleyecek; yukarıdaki "bilinçli boşluklar"a bakın ve
sormadan bir silme işi yazmayın.

**(k)** CI / dağıtım.

---

## 8. Çalıştırma

### Backend (`Scadex/` içinden)

```bash
dotnet build                                        # tüm çözüm
dotnet run --project Scadex.WebAPI                  # https://localhost:7167 (+ http://localhost:5208)
                                                    # OpenAPI: /openapi/v1.json, Scalar UI: /scalar

dotnet ef migrations add InitialCreate --project Scadex.DataAccess --startup-project Scadex.WebAPI
dotnet ef database update            --project Scadex.DataAccess --startup-project Scadex.WebAPI
```

Bağlantı dizesi `ConnectionStrings:Database` (varsayılan: `localhost` / `Scadex` /
Windows kimlik doğrulaması). JWT imza anahtarı yoksa uygulama açılışta durur:

```bash
dotnet user-secrets set "TokenSettings:SecurityKey" "<64+ karakter>" --project Scadex.WebAPI
```

MediaMTX'i API kendisi başlatır (`MediaMtxSupervisorWorker`): `MediaGateway:MediaMtxPath`
(`Scadex.WebAPI/MediaTools/mediamtx/mediamtx.exe`) ve yanındaki `mediamtx.yml`. Kapanırsa 5 sn
sonra yeniden başlatır (açılır açılmaz ölürse bekleme 60 sn'ye kadar katlanır); API kapanırken
öldürmez, sonraki açılışta aynı yoldan çalışanı sahiplenir. Çıktısı Serilog'a `[MediaMTX]` önekiyle
düşer. yml değişince `mediamtx.exe`'yi sonlandırmak yeterlidir. `mediamtx.yml` ile
`appsettings.json > MediaGateway` elle senkron tutulur; liste yml'nin başındadır. Scadex'in
kullanmadığı protokoller (rtmp, hls, srt, moq, RTSP udp/multicast) port açmasın diye kapalıdır;
açık kalan portlar yalnızca RTSP (`:8554`), WebRTC (`:8889` + UDP `:8189`) ve Control API
(`127.0.0.1:9997`). Depodaki `mediamtx.yml` ayrıca: `authMethod: http` ve `authHTTPExclude` altında
`api` / `metrics` / `pprof` eylemleri tanımlı. Bu muafiyet kaldırılırsa MediaMTX kendi Control
API'sini kilitler — yol açmaya çalışan her istek kimlik doğrulamaya, o da Control API'ye düşer.

> **`authHTTPAddress` artık doğru portu gösteriyor** (`http://127.0.0.1:5208/...`). Bu satır
> uzun süre CabinetOS'un `5263`'ünde kalmıştı ve MediaMTX auth hook'una hiç ulaşamadığı için
> canlı izleme çalışmıyordu. API'nin dinlediği portu değiştirirseniz **bu satırı da**
> güncelleyin — sessizce bozulan tek yer burasıdır.

### Frontend (`Scadex.WebUI/` içinden)

```bash
npm install
npm run dev      # :5173 — appsettings'teki Cors:Origins ile eşleşmeli
npm run build    # tsc -b && vite build — tip kontrolü bunun içindedir
npm run lint
```

> **Kanonik API adresi `http://localhost:5208`'dir.** `.env.development`, `.env.production` ve
> `src/lib/axios-helper.ts`'teki yedek değer bu adreste birleştirildi; bir zamanlar üçü ayrı
> yerlere (`5263`, `7042`) bakıyordu. Adresi değiştirirken üçünü birden güncelleyin —
> `.env` dosyaları git'te izlendiği için tek makineye özel değişiklik yapmayın.

---

## 9. AI agent'ları için notlar

- **Önce bu dosyayı, sonra dokunacağınız aggregate'in entity XML doc'larını okuyun.** Alan
  gerekçeleri oraya yazılmıştır; bir kolonu değiştirmeden önce neden var olduğunu okuyun.
- **Türkçe yazın.** Yorum, XML doc, hata mesajı, doküman — hepsi Türkçe.
- **`#region` ile bölmeyin, dosyaya bölün.** Mevcut partial sınıf düzenini izleyin.
  (Not: `Program.cs` ve bazı controller'lar bu kuralın dışında kalmış durumda.)
- **Bir tabloya ikinci yazım yolu açmayın.** İhtiyaç varsa sahibinin controller'ına ekran
  bazlı bir uç ekleyin.
- **Sözleşme DTO'sunu değiştirdiğinizde** hem C# DTO'sunu hem (varsa) TS aynasını hem de
  sözleşme dokümanını elle güncelleyin — hiçbir codegen ya da test bunu sizin için yakalamaz.
- **§ 7'deki "bilinçli boşluklar"ı sormadan "düzeltmeyin".** Bunlar unutulmuş değil,
  sıraya alınmış maddelerdir.
- Değişikliğin sonunda `dotnet build` yeşil olmalı; frontend'e dokunduysanız
  `npm run lint && npm run build` de yeşil olmalı. (`typecheck` diye ayrı bir script **yoktur**;
  tip kontrolünü `build` içindeki `tsc -b` yapar.)

---

## 10. Modüller ve çözümler

### 10.0 Sınıflandırma (2026-10-29)

Çekirdeğin dışındaki eklentiler iki türdür; **paketleme mekanizması ikisinde de aynıdır** (`Modules:<Ad>:Enabled` + `.Add<Ad>Module(...)`,
kendi DbContext/şeması, kapalıyken ApplicationPart çıkarma, ön yüzde `VITE_MODULES`). Fark, ne tür bir iş taşıdıklarıdır:

| Tür | Klasör | Ne | Bugün |
|---|---|---|---|
| **Yetenek modülü** (yatay) | `Modules/` | Müşteriye bağlı olmayan, birçok cihaza uygulanabilen özellik; çoğu zaman kendi ajanını / protokolünü getirir | `CameraManagement`, `RemoteDesk` |
| **Çözüm** (dikey) | `Solutions/` | Bir müşterinin / sektörün iş akışı; çekirdeğin olaylarını ve komutlarını (gerekirse yetenekleri) birleştirir, oturum / durum makinesi taşır | `Signalization` (yarın ATM, kiosk, sıramatik iş akışları) |

```
Core → Model → DataAccess → Business → WebAPI
   ↑                                    │
   ├── Modules/CameraManagement/…  ←────┤
   ├── Modules/RemoteDesk/…        ←────┤
   └── Solutions/Signalization/…   ←────┘  ──→ Modules/CameraManagement
```

- **Bağımlılık yönü:** modül → yalnızca çekirdek; çözüm → çekirdek + ihtiyaç duyduğu modüller. Modül → çözüm, modül ↔ modül ve
  çözüm ↔ çözüm referansı yoktur; ortak ihtiyaç çekirdeğe genel bir arayüz olarak iner (`IScadaEventObserver`, `IMediaPathAuthorizer`,
  `IDeviceChangeObserver`). Çözümün bağımlı olduğu modül kapalıysa API açılmaz (Signalization → CameraManagement denetimi).
- **Bir modülün tablosu başka bir context'e eşlenmez:** tablonun iki sahibi ve iki migration geçmişi olurdu. Çözüm sahibinin servisini
  çağırır (Signalization oturum kareleri → `ICameraMediaService.GetCapturesByIdsAsync`; bugünkü rapor zaten iki sorgudur, JOIN kaybı yok).
- **Yeni bir saha cihazı (ATM, kiosk, sıramatik) önce cihaz tipidir** — çekirdek: `DeviceType` + sistem şablonu + gerekirse ek tablo.
  Cihaza özel telemetri ajanı gerekirse `Modules/`'a, sektörün iş akışı `Solutions/`'a gider; ikisi de ancak gerektiğinde yazılır.
- **Kameranın ayrımı RemoteDesk'in PC kalıbıyla aynıdır:** cihaz kısmı (tip, şablon, `Camera` ek tablosu, diyagram, kamera bilgisi ekranının
  liste/detay/güncelleme uçları, `ICameraProtocolProfile`) çekirdekte; izleme, kare/klip çekimi, çekim ayarları, saklama, `cam_` yolları ve
  onların auth'u CameraManagement'ta. **Medya geçidi (MediaMTX gözetimi, `IMediaGateway`, auth kancası) çekirdektedir ve kaynağı bilmez**:
  kamera ile RemoteDesk ortak kullanır. Çekim tabloları `dbo`'dan `cameramanagement` şemasına veriyle birlikte taşındı (README § 2.1).

### 10.1 Sinyalizasyon — `Solutions/Signalization/Scadex.Signalization` (2026-09-11)

Bir sinyalizasyon müşterisi için **operatör işlemi takibi**: dış kapı açılır → kamera 1 sn arayla
5 kare çeker, sayaç başlar → operatör kart okutur, kurumunun iç kapı kilidi açılır → iç kapı
anahtarı (switch) açılışı/kapanışı doğrular → iç kapı kapalıyken kart tekrar okutulunca kapı
kilitlenir ve kabin sireni çalar → dış kapı kapanınca siren susar; ardındaki tüm iç kapılar
kilitliyse işlem biter ve raporlanır (değilse oturum açık kalır, bkz. Kararlar).

### Neden ayrı bir modül (genel workflow motoru değil)

Senaryo durum tutan bir oturum makinesidir (korelasyon, kimlik, kapı bazlı yetki, anahtar
doğrulaması, zamanlı çekim). Genel bir düğüm grafiği motoru bunu ancak BPM motoruna dönüşerek
taşıyabilirdi; `Docs/data-structor.md` § 4.3 de geçiş kontrolünü workflow'dan ayrı bir modül
olarak tasarlamıştı. Firmaya özel iş çekirdeğe **girmez**:

```
Core → Model → DataAccess → Business → WebAPI
                                ↑          │
                    Scadex.Signalization ←─┘   (WebAPI referans alır; Modules:Signalization:Enabled ile yüklenir;
                                                kareler için Modules/CameraManagement'a bağımlı — § 10.0)
```

Çekirdeğe eklenen üç şey de **genel amaçlıdır**: `User.IdentityCardId`, `POST /api/Scada/card`,
`IScadaEventObserver` (§ 5.3).

### Modül açma/kapama — `Modules:Signalization:Enabled`

Modül **kurulum başına** açılır; firma kimliği kodda sorulmaz. Tanımsız = kapalı:
`appsettings.json`'da `false`, `appsettings.Development.json`'da `true`. Modülü kullanan müşteri
kurulumu kendi ortam dosyasında ya da `Modules__Signalization__Enabled=true` ile açar.

Kayıt `Program.cs`'te `AddControllers()` zincirindedir: `.AddSignalizationModule(configuration)`.
MVC builder'a bağlanmasının sebebi, kapalıyken iki şeyin birden yapılması gerekmesidir:

- Context, servisler, dört arka plan işi ve `IScadaEventObserver`
  **kaydedilmez**. Modülün migration'ı uygulanmamış bir kurulumda zamanlayıcı 2 sn'de bir hata
  loglamaz; ingest kuyruğa olay bırakmaz; kart okuması "kayıtlı gözlemci yok" uyarısıyla loglanır.
- Modülün controller'ları **ApplicationPart listesinden çıkarılır**. Assembly WebAPI'nin referansı
  olduğu için controller'lar otomatik keşfedilir; yalnızca servisler koşullansaydı uçlar her
  istekte DI hatasıyla 500 dönerdi. Çıkarılınca 404 döner ve OpenAPI'de görünmezler. Açıkken
  assembly açıkça eklenir (iki kez eklenmez — uçlar belirsiz eşleşirdi).

**Yeni modül aynı kalıbı izler:** `Modules:<Ad>:Enabled` + zincire `.Add<Ad>Module(...)` satırı.
Reflection ile modül keşfi bilinçli olarak yok — kompozisyon kökündeki açık liste, neyin
yüklendiğini okunur tutar. Frontend'deki `VITE_MODULES` bunun aynasıdır ve ayrıca ayarlanır.
`dotnet ef` tasarım zamanında `Development` ortamını kullanır; modül orada açık olduğu için
modülün migration komutları çalışır.

**Doğrulandı (2026-09-11):** Production ortamında (kapalı) modül uçları 404, OpenAPI'de yok,
modül işleri başlamadı, çekirdek uçlar/ingest/kart 200. Development'ta (açık) uçlar 200, üç iş
başladı, dış kapı açılıp kapanınca oturum açılıp kapandı.

### Arayüz — `Scadex.WebUI/src/modules/signalization/`

Çekirdek arayüz modülü tanımaz; tek birleştirme noktası `src/modules/index.ts`'teki `REGISTRY` ve
`VITE_MODULES` (virgülle ayrılmış adlar, `.env.*`). Açık modülün manifestosu (`AppModule`:
rotalar, menü maddeleri, `LayoutExtension`) üç yerden okunur: `main.tsx` (AppLayout altına
rotalar), `app-sidebar.tsx` (kendi menü grubu), `layouts/app.tsx` (ekransız eklenti). Manifesto
ana pakete girer ama ekran içermez — bütün ekranlar ve uyarı yoklayıcısı `lazy`; kapalı kurulum
modül kodunu indirmez. Backend'de kapalı modülü burada açmak ekranların 404 almasıdır; canlı
yoklama 404'te kendini durdurur.

| Rota | Ekran |
|---|---|
| `/signalization/sessions` | Canlı panel (açık oturumlar, 5 sn yoklama, geçen süre sayacı) + filtreli sayfalı geçmiş (kabin, durum, bayrak, kurum, operatör, tarih) |
| `/signalization/sessions/:id` | Özet, operatörler, iç kapı özeti, büyütülebilir giriş kareleri, zaman çizelgesi; açık oturumda 3 sn yoklama |
| `/signalization/report` | Dönem özeti (KPI + operatör / kurum / kabin kırılımı, Recharts; kabin / operatör / kurum / tarih filtresi, CSV) |
| `/signalization/cabinets` | **Kabin tablosu** (2026-10-12): çekirdekteki HER otomasyon — modülde satırı olmayan "Yapılandırılmamış"; yapılandırma özeti, canlı işlem/alarm (açık oturum sorgusundan), siren, zamanlama ayarları, son 30 gün işlem/bayraklı; filtre + CSV. Çekirdeğin `/cabinets` ekranından ayrıdır (künye ve diyagram orada) |
| `/signalization/cabinets/:cabinetId` | Kabin → dış kapı → iç kapı ağaç editörü (tam ağaç kaydı). Menüde YOK, kabin seçicisi yok: giriş yalnızca tablodaki "Yapılandır"dan (ilk kurulum dahil) |
| `/signalization/authorities` | Kurum ↔ rol listesi (tam liste kaydı; çıkarılan pasife alınır, geri alınabilir) |
| `/signalization/operators` | Aktif kullanıcılar, kart no, tek kurum seçimi (seçim anında kaydedilir) |
| `/signalization/virtual-cabinet/:cabinetId` | Sanal kabin ara adımı: dış kapı kartları (ad, görsel, ardındaki iç kapılar) |
| `/signalization/virtual-cabinet/:cabinetId/:outerDoorId` | **Sanal kabin** — kabinin içi SVG olarak çizilir; cihaza tıklanınca onaylı komut (siren çal/sustur, LED yak/söndür, iç kapı kilitle/aç), kamera canlı izlemeye gider. Menüde YOK: giriş yalnızca ana sayfa haritasının kabin panelindeki butondan |

- **Canlı uyarı** `session-alert-watcher` ile: layout'a bir kez takılır, `/open`'ı 10 sn'de bir
  (sekme arka plandayken de) yoklar ve `hasAlert` taşıyan her açık oturum için **oturum başına bir
  kez** kalıcı bir bildirim çıkarır ("Detay" eylemiyle). Onay yok; bildirimi kapatmak bayrağa
  dokunmaz.
- **Canlı yayın (2026-09-17): `/hubs/signalization`** — çekirdeğin `AutomationHub` / `IAutomationNotifier`
  kalıbının modüldeki karşılığı: `SignalizationHub : Hub<ISignalizationHubClientContract>`,
  `ISignalizationNotifier` / `SignalizationNotifier` (singleton). Grup `sessions`; istemci
  `SubscribeSessions()` / `UnsubscribeSessions()` çağırır, olay `OperatorSessionChanged { sessionId,
  cabinetId, status, isOpen }`. Hub **yalnızca modül açıkken** eşlenir: `Program.cs` →
  `app.MapSignalizationModule(configuration)` (kapalıyken negotiate 404).
  - Yayını `OperatorSessionRealtimeInterceptor` (`SignalizationDbContext`'e takılı) `OperatorSession`
    eklenen/güncellenen her kayıttan **sonra** yapar. Motorun ~15 kayıt noktasına tek tek satır eklemek
    yerine interceptor seçildi — yeni kayıt noktası yayını unutamaz.
  - Olay bir **bildirimdir**: istemci veriyi HTTP'den yeniden okur. Frontend istemcisi
    `modules/signalization/signalr/signalization-hub.ts` (`automation-hub.ts` kalıbı + ilk bağlantı için
    artan aralıklı yeniden deneme + negotiate 404'te durma; sanal kabin için kabin bazlı abonelik de aynı istemcidedir).
    `use-session-realtime` (layout eklentisi)
    olayları 250 ms'lik pencerede toplayıp açık oturum, geçmiş ve değişen oturum detayı sorgularını
    invalidate eder, yeniden bağlanınca özet hariç tüm oturum sorgularını tazeler; özet rapor bilerek
    tazelenmez. Ana sayfa haritası (`AppModule.busyAutomationsQuery`) bu sayede anlık güncellenir. 10 sn
    yoklama soket kopukken geri dönüş olarak kalır.
- **Kabin olayları — `SignalCabinetStateChanged` + `SignalDoorSwitchChanged` (sanal kabin için; 2026-09-20,
  tek kaynağa 2026-09-21'de geçti):** aynı hub, **kabin bazlı** ikinci bir grup (`cabinet:{id}`, istemci
  `SubscribeCabinet(cabinetId)` / `UnsubscribeCabinet(cabinetId)` çağırır).
  - `SignalCabinetStateChanged { cabinetId, target (Siren | OuterDoorLight | InnerDoorLock), targetId, isOn,
    changedAtUtc }` — çıkışlar. `SignalDoorSwitchChanged { cabinetId, doorKind (Outer | Inner), doorId,
    isOpen, changedAtUtc }` — kapı anahtarları; "açık" yorumu sunucuda `SwitchOpenValue` ile yapılır.
  - **Kaynak tektir: çekirdeğin `IScadaEventObserver.OnChannelChangedAsync`'i.** `SignalizationScadaObserver`
    girişleri hem motora hem `SignalRealtimeQueue`'ya, çıkışları yalnızca `SignalRealtimeQueue`'ya bırakır;
    `SignalRealtimeWorker` kanalı kapı/siren/aydınlatma/kilide eşleyip yayınlar (eşleşmeyen kanal atlanır).
    Kuyruk motorunkinden **ayrıdır**: motor bir SCADA komutunu 5-180 sn beklerken ekran onun arkasında beklemez.
    Sanal kabin çekirdeğin `/hubs/automation`'ına **bağlanmaz** ve **hiç yoklamaz**.
  - Olaylar **veriyi taşır**: istemci `live` sorgusunu yeniden okumaz, önbelleği `setQueryData` ile yamalar
    (oturum olayının "bildirim, HTTP'den oku" kuralından farklı). Yeniden bağlanmada bir kez tazeler.
  - Eski `SignalStateRealtimeInterceptor` kaldırıldı: yayınladığı `Signal*State` satırları artık yok.
- **Ağaç formunun hata yolları:** sunucu anahtarı `OuterDoors[0].InnerDoors[1].LockIoChannelId`
  biçimindedir; çekirdeğin `handleFormApiError`'ı yalnızca ilk harfi küçülttüğü için modül kendi
  çeviricisini kullanır (`lib.ts > toFormPath` → `outerDoors.0.innerDoors.1.lockIoChannelId`).
- Form kimlik alanları `doorId` / `authorityId` adını taşır: `useFieldArray` kendi `id`
  anahtarını üretir. Zod şemaları sunucu validator'larının elle tutulan kopyasıdır; editör ayrıca
  sunucunun gövde içi iki referans kuralını (kanal tek kapıda, kurum kabinde tek iç kapıda) erken
  gösterir.
- Kapı editörü kaydedilmemiş değişiklikle çıkışı engeller (uygulama içi gezinme + kabin
  değiştirme `useBlocker`, sekme kapatma `beforeunload`).
- Galeri, satırı `Available` görünen ama dosyası diskte olmayan kareyi kırık resim yerine
  "Dosya sunucuda bulunamadı" olarak gösterir.

**Doğrulandı (2026-09-11):** headless Edge + CDP ile altı ekran, filtreler, galeri, kayıt
(sunucudan geri okunarak), istemci doğrulamaları, çıkış engeli ve kartsız giriş bildirimi
(başka bir sayfadayken) uçtan uca çalıştırıldı; konsol hatası yok. `npm run build` modül
ekranlarını ayrı parçalara böler.

### Kararlar

- **Kimlik = mevcut `User`**, ayrı Operator tablosu yok. **Kurum = rol**: Belediye / Emniyet /
  Sinyalizasyon çekirdekte *veri* olarak açılan rollerdir; modül hangi rolün "kurum rolü"
  olduğunu `signalization.Authority` tablosunda bilir. Böylece ikinci bir yetki yapısı doğmaz.
  **Bir personelin tek kurumu vardır** → kabin başına tek iç kapısı. Modülün operatör ekranı
  (`PUT /api/SignalOperator/{userId}/authority`) diğer kurum rollerini çıkarıp seçileni ekler ve
  bunu çekirdeğin rol sync'i ile yazar; `/admin/users`'tan elle iki kurum rolü verilmişse kart
  `MultipleAuthorities` ile reddedilir.
- **Kapı sanaldır; ilişki kanala (`IoChannel`) kurulur, `Device`'a değil.** `Device` bir kartın
  tamamıdır — üç kurumun anahtarları aynı giriş kartında, kilitleri aynı röle kartında durabilir;
  yetki karta bağlansaydı belediye operatörü emniyet kilidine de yetkili olurdu.
  `SignalInnerDoor` = anahtar kanalı + kilit kanalı + ad + kurum; `SignalOuterDoor` = anahtar
  kanalı + kamera. Diyagramdaki saha cihazı yalnızca **etiket** olarak kullanılır (tek adımlık
  kablo; klemens üzerinden izleme yok).
- **Hiyerarşi:** kabin (ortak siren) → dış kapılar (anahtar, kamera) → iç kapılar (kurum, anahtar,
  kilit). Kabinde her kurumun en fazla bir aktif iç kapısı olur — kart okuma bu sayede tek kapıya
  çözülür. Okuyucu kimliği gövdede yoktur.
- **Oturum dış kapı başınadır**; iki dış kapı aynı anda bağımsız oturum taşır
  (`IX_OperatorSession_OuterDoorId`, unique, `WHERE EndedAtUtc IS NULL`).
- **Kilit tipi sürekli (aç / kilitle).** Darbeli kilit kapsam dışı. `UnlockTurnsOn` kilidin
  kendi mantığıdır (fail-secure/fail-safe); NO/NC terslemesi ayrıca çekirdekte çözülür.
  ⚠ Rölenin hem NO hem NC pini olan bir şablonda kilit/siren kanalının pini diyagramda
  **kablolu olmalıdır**, yoksa çekirdek komutu reddeder ("Output pini çözülemedi") ve olay
  `CommandFailed` olarak görünür.
- **Siren kabin başına tektir ve ortaktır.** Oturumlar yalnızca **talep** açar/kapatır; fiziksel
  siren "en az bir açık talep var mı" sorusuna **uzlaştırılır** (sirenin son durumu siren kanalından
  okunur; bilinmiyorsa komutla netleştirilir, çekirdek diyagramından açılmış siren de burada susturulur). Talep:
  kartla kilitleme başarılı **ve** o dış kapının ardındaki tüm iç kapılar kilitliyse açılır;
  `SirenDurationSec` dolunca, ilgili dış kapı kapanınca ya da aynı dış kapının ardında kilit
  yeniden açılınca kapanır. İki talep aynı anda açıkken siren ikisi de kapanana kadar çalar ve
  SCADA'ya tek "aç", tek "kapat" gider.
- **Modül durum TUTMAZ; tek kaynak kanaldır (2026-09-21 kararı).** Eski `SignalCabinetState`,
  `SignalOuterDoorState`, `SignalInnerDoorState` tabloları kaldırıldı (`RemoveOutputStateTables`): modül
  dışından verilen komutla ayrışıyor, senkronize tutmak iki yazarlı bir satır demekti. Bütün sorular
  `ISignalChannelStateService` üzerinden çekirdekteki kanalın son değerinden okunur (`GetSirenStateAsync`,
  `GetOuterDoorSwitchStateAsync`, `GetInnerDoorLockStateAsync`, `AreAllInnerDoorsLockedAsync`, toplu
  `ReadCabinetAsync` …). Anahtar: ham değer `SwitchOpenValue` ile; çıkış: fiziksel değer NO/NC ile
  (çekirdekte), kilitte ayrıca `UnlockTurnsOn` ile yorumlanır. Cevap `ChannelReading(IsOn, ChangedAtUtc)`;
  **`IsOn = null` "bilinmiyor"dur** (kanal pasif, hiç değer okunmamış ya da çıkış hiç başarılı komut
  görmemiş) ve motor bilinmeyen çıkışı istenen duruma **komutla netleştirir**.
- **Modül otomasyon durumuna (`Automation.DeviceStatusId`) YANSIMAZ (2026-09-24 kararı).** Otomasyon durumu ağ /
  donanım sağlığıdır (SCADA kartı, izlenen cihazlar, kameralar); güvenlik alarmı (`ForcedOpen`,
  `UnauthorizedEntry` → `hasAlert`) modülün kendi kavramıdır ve oturumda bayrak olarak kalır. Ana sayfa
  haritasında ayrı çizilir: manifestodaki `alertAutomationsQuery` (açık oturumlar sorgusuyla **aynı anahtar**,
  yalnızca `select` farklı) alarmlı kabini kırmızı rozetli ikonla, alarmlı kümeyi kırmızı kenarla gösterir
  (öncelik alarm > işlem > boşta). Kabin DURUMU ise ikonun sol üstündeki renkli noktadır (kümede en kötüsü,
  dairenin sağ üst kenarında); ikon tabanı ve küme kenarı ona karışmaz. Modül `busyAutomationsQuery` /
  `alertAutomationsQuery` verdiğinde haritanın rozet satırında durum rozetlerinin yanında "İşlemde" / "Alarm"
  sayacı ve filtresi çıkar; modül kapalıyken çıkmaz. **Dış kapının açık kalması için ayrı bir zamanlayıcı bilerek yok** —
  bugün yalnızca `SessionMaxDurationMin` (240 dk) sonunda `TimedOut` ile yakalanır.
- **"Tüm iç kapılar kilitli" iki kaynağa sorulur** (`AreAllInnerDoorsLockedAsync`): kilit kanalı "açık"
  olan kapı varsa hayır; hepsi kilitli (ya da bilinmiyor) dese bile anahtarı **"açık" okunan** bir kapı
  varsa yine hayır. Siren ve oturum kapanışı sahaya sormadan tetiklenmez.
- **Saha verisi ile kilit kanalı arasındaki güven dengesi (2026-09-16, 2026-09-21'de güncellendi).**
  Kilit kanalının değeri bir ölçüm değil, **son başarılı komuttur** — çıkıştan telemetri gelmez, komutun
  2xx dönmesi rölenin çektiği anlamına gelmez. Anahtar (switch) birincil kaynaktır:
  - **Anahtar "açık" + kilit kanalı "kilitli" = zorlanmış açılış.** İç kapı açılışında `ForcedOpen`
    yazılır; kilit kanalına **dokunulmaz** (eskiden kayıt komutsuz "kilitsiz"e çekiliyordu). Ekran bunu
    olduğu gibi gösterir: kapı açık, kilit kilitli. Kilitli kapının her açılışı ayrı bir `ForcedOpen`
    üretir. Açık kapıya kilit komutu gönderilmez (mandal zorlanır).
  - **Anahtar "kapalı"/"bilinmiyor" kilit hakkında bir şey söylemez**; orada kilit kanalı tek kaynaktır.
    Devre dışı (`IsEnabled = false`) anahtar kanalı "bilinmiyor" sayılır.
  - **Kart okutmada karar:** kilit "kilitli" ya da bilinmiyor → kilidi aç. Kilit "açık", anahtar kapalı
    ama kapı kilit kanalının değere geçtiği andan (`ValueUpdatedAt`) beri **hiç açılmamış** → komut fiilen
    uygulanmamış sayılır, kilit **yeniden açılır** (`Unlocked`, `Detail = UnlockNotEffective`); aksi
    hâlde operatörün "açılmadı, bir daha okutayım" refleksi kapıyı kilitleyip sireni çaldırırdı. Kilit
    "açık", kapı bu arada açılmış ve anahtar kapalı → kilitle (+ hepsi kilitliyse siren). Anahtar açık
    ya da bilinmiyor → `LockSkippedDoorOpen`. "Açılmış mı" kanıtı **o oturumun** `InnerOpened`/`ForcedOpen`
    olaylarında aranır (bkz. Bilinen sonuçlar).
  - **Davranış değişikliği (2026-09-21):** zorlanmış açılıştan sonra kapı kapanır ve operatör kart okutursa
    motor artık kilidi **açar** (kilit kanalı "kilitli" diyor). Eskiden kayıt "kilitsiz"e düzeltildiği için
    kilitleyip siren çalıyordu.
  - **Örtük oturum:** açık oturum yokken kart okutulur ya da iç kapı açılırsa oturum
    `OuterOpenMissing` ile açılır. Dış kapı anahtarı o anda "kapalı" okunuyorsa bu kaçırılmış bir olay
    değil gerçek bir anomalidir: uyarı loglanır, kart yolunda `CardPresented` olayının `Detail`'i
    `OuterSwitchClosed` olur.
- **Otomatik kilitleme** (`AutoLockInnerDoorsAsync`) oturum sonunda — dış kapı kapanışında ve azami
  süre dolduğunda — dış kapının ardındaki her aktif iç kapı için **önce anahtarı** okur:
  açıksa ve kilit kanalı "kilitli" diyorsa — oturumda henüz yazılmadıysa — `ForcedOpen`,
  ardından `InnerDoorLeftOpen` + `LockSkippedDoorOpen` (`SessionEnd`) yazılır; kapalıysa ve kilit
  açık ya da bilinmiyorsa `AutoLocked`; anahtar bilinmiyorsa ve kilit açıksa kilitlemeye kalkışılmaz,
  `InnerDoorLeftOpen` + `LockSkippedDoorOpen` (`SwitchUnknown`).
- **Oturumu bitiren şey dış kapının kapanması DEĞİL, işin bitmesidir (2026-09-16 kararı).**
  Dış kapı kapanınca sıra: `OuterClosed` olayı → siren talebi bırakılır → otomatik kilitleme →
  **yazma** → `AreAllInnerDoorsLockedAsync`. Hepsi kilitliyse oturum kapanır; değilse **açık kalır**
  ve `OuterClosed` olayının `Detail`'i `Unfinished` olur. Böylece operatör içerideyken kapı bir kez
  kapanıp açılırsa tek ziyaret tek oturumda kalır (eskiden ikinci oturum doğuyor, kart okutulmadığı
  için sahte `UnauthorizedEntry` + `NoCardPresented` üretiyordu). ⚠ Soru otomatik kilitlemeden ve
  yazmadan **sonra** sorulur: önce sorulsa az önce kilitlenen kapı hesaba katılmaz ve fiilen güvende
  olan kabin için oturum boşuna açık kalırdı; yazmadan sorulsa sorgu izlenen değişiklikleri görmezdi.
  Operatör dönmezse oturumu `SessionMaxDurationMin` zamanlayıcısı kapatır: son bir otomatik kilitleme
  dener, sonra oturumu **koşulsuz** `TimedOut` kapatır. Ayrı bir bekleme süresi bilinçli olarak
  eklenmedi; bedeli, açık bırakılmış bir iç kapının ya da başarısız kilit komutunun oturumu bu süre
  boyunca açık tutmasıdır. Bir oturum birden fazla aç/kapa çifti içerebilir; `DurationSec` aradaki
  kapalı süreyi de sayar.
- **Elle kapatma (2026-10-13).** `SignalSessionClose` (14) iznine sahip kullanıcı açık işlemi zorunlu bir gerekçeyle
  kapatabilir (`POST /api/OperatorSession/{id}/close`; policy `SignalizationModule.SessionClosePolicy`, çekirdekteki merkezi
  kayıttan gelir — § 5.1). Servis yalnızca doğrular ve `ManualCloseWork`'ü **kabin şeridine** bırakır, sonucu bekler; kapatmayı motor
  yazar (`OperatorSessionEngine.ManualClose.cs`) — SCADA olaylarıyla yarış olmaz. Akış zaman aşımının aynasıdır:
  `ManuallyClosed` (23) olayı (`UserId` = kapatan, `Detail` = gerekçe, serbest metin) → siren talebi bırakılır
  (`SirenReleased`, `ManuallyClosed`) → otomatik kilitleme → durum `ManuallyClosed` (5). Bayrak eklenmez; mevcut
  bayraklar korunur. Kabin `IsEnabled = false` olsa da çalışır. Otomatik kilitleme SCADA'yı beklediği için uç, elle komut
  ucu gibi bloklar.
- **Kartsız giriş:** `AwaitingCardTimeoutSec` içinde yetkili kart okutulmazsa `UnauthorizedEntry`
  bayrağı; oturum kapanmaz. `UnauthorizedEntry` ve `ForcedOpen` **güvenlik uyarısıdır**
  (`AlertFlags`, DTO'da `hasAlert`): canlı panelde vurgulanır. **Onay akışı yoktur**
  (2026-09-11 kararı) — bayrak oturum kaydında kalıcıdır, rapordan `flags` filtresiyle bulunur.
  Uyarılı bir oturum iki yoklama arasında açılıp kapanırsa canlı panelde görünmeyebilir; kayıt kalır.
  `SessionEventType` 16 boştur (eski `AlertAcknowledged`) — numara başka bir tipe verilmez.
- **Elle komut için ayrı bir "manuel talep" alanı YOKTUR (2026-09-20).** Sanal kabin ekranından gönderilen
  komut, başarılı olursa motorun okuduğu **aynı** kanal değerini değiştirir (çekirdek yazar; modül durum
  yazmaz). Sonuç gövdesindeki `isOn` komuttan sonra kanaldan okunur. Bilinçli sonucu: manuel açılan siren
  bir sonraki uzlaştırmada (açık oturum talebi yoksa) susabilir, manuel yakılan LED dış kapı kapanınca söner.
  Manuel komut "şu an sahaya git" demektir, kalıcı bir talep değil. Motorun "istenen durum zaten sağlanmış,
  komut gönderme" kısayolu manuel yolda **uygulanmaz** (röle tutmamış olabilir; yeniden denemek operatörün
  elindeki tek araç). Komutun izi çekirdeğin `DeviceCommand` tablosundadır; **o kanalı kullanan kapının açık işlemi varsa
  (2026-10-13) işlemin zaman çizelgesine de yazılır:** `ManualCommand` (21) / `ManualCommandFailed` (22), `Detail` = eylem
  (`ManualUnlock|ManualLock|ManualSirenOn|ManualSirenOff|ManualLightOn|ManualLightOff`; başarısızda `"eylem: durum: mesaj"`), `UserId` =
  gönderen, `DeviceCommandId` = komut. Sanal kabin ve çekirdek diyagramı yolları dahildir (`OnOutputCommandCompletedAsync` → kabin şeridi →
  `OperatorSessionEngine.ManualCommand.cs`). Siren kabindeki tüm açık işlemlere, aydınlatma dış kapının, kilit iç kapının dış kapısının
  işlemine yazılır; modülü ilgilendirmeyen çıkış yok sayılır. Motorun kendi komutları (gönderen `null`) buraya girmez — onlar kendi
  `Unlocked/Locked/Siren*/Light*/CommandFailed` olaylarını yazar. Yalnızca kayıttır: bayrak eklemez, motor durumunu değiştirmez.
  Motorun "açık kapıya kilit komutu gönderme" kuralı da manuel yolda **engel değildir**; onay diyaloğu yalnızca
  uyarır.

### Çalışma zamanı

- `SignalizationScadaObserver` yalnızca kuyruğa bırakır. `SignalEventWorker` **kabin bazında
  sıralı, kabinler arasında paralel** işler (kabin başına bir şerit): durum makinesinde yarış
  olmaz, bir kabinde SCADA'nın 180 sn'lik zaman aşımı diğerlerini bekletmez.
- `EntrySnapshotWorker` kareleri şeridin **dışında**, başlangıçtan başlangıca `T0 + i × aralık`
  zamanlamasıyla çeker (`ICameraMediaService.CreateCaptureAsync`, CameraManagement — snapshot önbelleğini atlar).
  2026-09-25'ten beri her kare, MediaMTX'in canlı yolundan ayrı bir FFmpeg çalıştırmasıdır
  (§ 5.4). Akış analizi kapalı olduğu için gerçek kamerada kare başına ~0,35–2,3 sn ölçüldü
  (duruma göre ortalama 0,64–1,33 sn); üst sınırı anahtar kare beklemesi belirler. İlk kare MediaMTX'i
  kameraya bağlar; oturum 10 sn açık kaldığı için sonraki kareler kameraya yeniden bağlanmaz.
  Kareler sırayla alındığı için bir kare aralıktan uzun sürerse seri kayar; 1 sn aralıklı 5 karelik
  serinin ~5–8 sn'ye yayılması beklenir (tahmin; seri uçtan uca ölçülmedi). Olay zamanı
  (`CapturedAtUtc`) karenin geldiği an olduğu için yine doğrudur (kullanıcı kararı: tek
  FFmpeg'le seri çekme eklenmedi). Seri
  **her `OuterOpened` olayında** kuyruğa girer, yalnızca oturumun ilk açılışında değil: iş bitmeden
  kapanan kapı oturumu açık bıraktığı için aksi hâlde ikinci giriş tanıksız kalırdı (kare yok, kart
  bekleme sayacı ilk kartta zaten `null`'lanmış). Bu yüzden tek oturumda birden çok kare serisi olabilir.
- `SignalTimerWorker` 2 sn'de bir tarar (siren süresi, kart bekleme, azami oturum süresi) ve
  kararları **aynı kabin şeridine** bırakır. Süreler veritabanında (`*DueAtUtc`) — yeniden
  başlatmada kaybolmaz; hassasiyet ±2 sn.
- Komutlar `IDeviceCommandService.SendAsync`'ten geçer, **retry yoktur**; başarısız komutta kanal
  değeri değişmez, `CommandFailed` olayı ve bayrağı yazılır. Çıkış durumu komutsuz **hiçbir yoldan**
  değişmez.
- `SignalRealtimeWorker` sanal kabin yayınını şeridin **dışında** yapar (bkz. Arayüz > Kabin olayları).

### Uçlar

| Uç | Not |
|---|---|
| `GET` · `PUT /api/SignalAuthority` | Kurum ↔ rol; PUT tam liste, aktif iç kapıda kullanılan kurum pasife alınamaz |
| `GET /api/SignalOperator` · `PUT /api/SignalOperator/{userId}/authority` | Tek kurum seçimi, çekirdeğin rol sync'iyle yazılır |
| `GET /api/SignalCabinet/overview` | Kabin tablosu: çekirdekteki her kabin (pasif dahil) + `isConfigured`, aktif kapı/kamera sayıları, kurumlar, siren (toplu `ReadOutputsAsync`), zamanlama ayarları (yapılandırılmamışta `null`), son işlem ve son 30 gün sayıları. Açık işlem/alarm taşımaz — ekran `/open`'dan türetir |
| `GET` · `PUT /api/SignalCabinet/{cabinetId}` · `GET …/options` | Yapılandırma ağacı (tam ağaç, Guid'i istemci üretir, çıkan kapı pasife); seçenekler kanalları kullanım bilgisi ve kablo etiketiyle verir |
| `GET /api/SignalCabinet/{cabinetId}/live` | Sanal kabinin tek okuması: kapı açık mı + siren / aydınlatma / kilit durumu ve `ChangedAtUtc`'leri — hepsi çekirdeğin `IoChannel.CurrentValue`'sundan (`ISignalChannelStateService`); durum alanlarında `null` = bilinmiyor |
| `POST /api/SignalCabinet/{cabinetId}/command` | Elle komut: `{ target, targetId, turnOn }`. **200 ≠ başarı** — sonuç gövdedeki `status`'tedir (çekirdeğin komut ucuyla aynı); SCADA cevaplayana kadar bloklar |
| `GET /api/OperatorSession/open` | Canlı panel: yalnızca açık oturumlar; aşama türetilir, `hasAlert` güvenlik uyarısını gösterir |
| `POST /api/OperatorSession/list` · `GET /{id}` · `POST /summary` | Rapor: sayfalı liste, detay (zaman çizelgesi, kapı özeti, kareler), operatör/kurum/kabin özeti |
| `POST /api/OperatorSession/{id}/close` | Elle kapatma: `{ reason }` (zorunlu, ≤ 500). `SignalSessionClose` izni yoksa 403; kapalı işlem 400. Motor bitirene kadar bloklar |

### Bilinen sonuçlar

- Kare dosyaları global `CaptureRetentionDays`'e tabidir; süresi dolunca rapordaki görüntü gider
  (satır kalır). Kanıt kalıcı olsun isteniyorsa ayar 0 yapılmalı.
- Aynı kurumdan iki operatör aynı kapıda çalışırsa, kapı kapalıyken okutulan ikinci kart kilitler
  (kapı ilk açılıştan sonra hiç açılmadıysa kilidi yeniden açar — `UnlockNotEffective`).
- **Zaman aşımıyla ya da elle kapanan oturumdan sonra gelen olaylar o oturumu bulamaz** (bütün aramalar
  `EndedAtUtc == null` ile yapılır). Sonuçları: iç kapı kapanışı düşer; dış kapı kapanışı yalnızca
  loglanır ve **otomatik kilitleme çalışmaz**; kart okutma örtük yeni oturum açar ve "kapı açılmış mı"
  kanıtı oturum olaylarında arandığı için yeni oturumun geçmişi boş görünür — kilidi açık, fiilen
  açılmış ve kapanmış bir kapıda kart, **kilitlemek yerine kilidi yeniden açar**
  (`UnlockNotEffective`). Operatörün kapıyı bir kez açıp kapatıp tekrar okutması gerekir.
- Kurum yetkisi tüm kabinlerde geçerlidir; kabin bazlı kısıt gelecekteki izin sistemine kalır.
- Bellek içi kuyruk: yeniden başlatmada işlenmemiş SCADA olayı kaybolabilir (zamanlayıcı işleri
  kaybolmaz).

### Doğrulandı (2026-09-11, sahte SCADA + sahte kamera ile)

Tek operatör akışı (5 kare ~1 sn arayla, aç → doğrula → kilitle → siren → dış kapı kapanınca
sus), iki operatör (siren yalnızca hepsi kilitliyken, yeniden açılışta susar), paralel dış kapılar
ve ortak siren (tek aç / tek kapat), siren zaman aşımı, kartsız giriş (kalıcı uyarı bayrağı), red gerekçeleri
(`UnknownCard`, `NoAuthority`, `MultipleAuthorities`), `ForcedOpen`, kapı açıkken kilitleme
reddi, SCADA 500'de `CommandFailed` ve tek deneme, `InnerDoorLeftOpen`, yapılandırma doğrulama
400'leri ve yapılandırmasız kabinde çekirdeğin değişmeden çalışması.
