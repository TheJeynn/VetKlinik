# Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci No:** B241210084
- **Ad Soyad:** Burak Kahveci
- **Ders Grubu:** 1-A
- **GitHub:** https://github.com/TheJeynn/VetKlinik

ASP.NET Core MVC (.NET 10) ile geliştirilen; randevu, hasta (evcil hayvan) ve aşı takibi yapan, REST API ve MCP sunucusu içeren bir veteriner kliniği sistemidir.

> VetKlinik, veteriner kliniklerinin randevu, hasta (evcil hayvan) ve aşı takibini tek yerden yönetmesini sağlar. Hizmet süresi, hekim müsaitliği ve klinik çalışma saatlerine göre çakışmasız randevu verilir; hekim randevuyu onaylar ya da reddeder, tamamlanan randevuya muayene notu girer. Üyeler yalnızca kendi hayvanlarını ve randevularını görür. Admin paneli doktor, kullanıcı ve rol yönetimini, ciro ve performans raporlarını sunar. Aynı iş kuralları web arayüzünden, REST API'den ve token korumalı MCP sunucusundan kullanılabilir.

## Teknolojiler
.NET 10, ASP.NET Core MVC, Entity Framework Core (Code First, Migration), SQLite, ASP.NET Core Identity, Bootstrap 5, jQuery, Model Context Protocol C# SDK.

## Çalıştırma
    dotnet run
Veritabanı (`vet.db`) migration ile otomatik oluşur ve örnek veri yüklenir. Adres: `https://localhost:7053`

| Rol | E-posta | Parola |
|---|---|---|
| Admin | b241210084@sakarya.edu.tr | sau |
| Veteriner | veteriner@vet.com | sau |
| Üye | uye@vet.com | sau |

Yeni kullanıcılar **Kayıt Ol** ile `Uye` rolüyle oluşur. Admin, **Yönetim → Kullanıcılar** ekranından rol değiştirir.

## Veri Modeli (ER Diyagramı)
```mermaid
erDiagram
  ApplicationUser ||--o{ Pet : sahip
  ApplicationUser ||--o{ McpToken : uretir
  ApplicationUser |o--o| Vet : hesap
  Clinic ||--o{ ClinicService : sunar
  Clinic ||--o{ Vet : calistirir
  Vet }o--o{ ClinicService : verebilir
  Vet ||--o{ VetAvailability : musaitlik
  Pet ||--o{ Vaccination : asi
  Pet ||--o{ Appointment : randevu
  Vet ||--o{ Appointment : hekim
  ClinicService ||--o{ Appointment : hizmet
```

## İş Kuralları
- **Randevu çakışması:** Hizmet süresi dahil, aynı hekimin başka randevusuyla kesişen saatlere randevu verilmez (`BookingService.CheckAsync`).
- Randevu klinik çalışma saati ve hekimin müsaitlik aralığı içinde olmalıdır, geçmiş tarihe alınamaz.
- Hekimin verdiği hizmet dışında randevu alınamaz.
- Randevu "Bekliyor" olarak açılır; Admin/Veteriner onaylar veya neden belirterek reddeder. Süre ve ücret randevu anında kaydedilir.
- Tüm doğrulama kuralları tek serviste (`BookingService`) toplanmıştır; MVC, REST API ve MCP aynı servisi kullanır.

- **Randevu ekranı:** hizmet ve tarih seçilince jQuery (AJAX) ile `/api/slots` çağrılır, hekim bazlı boş saatler buton olarak listelenir; sunucu yine de çakışmayı tekrar doğrular.

- **Veteriner yönetimi:** Admin her hekim için uzmanlık alanı, verebildiği hizmetler (çoktan çoğa) ve haftalık müsaitlik aralıklarını tanımlar; randevu yalnızca bu aralıklara ve hekimin verdiği hizmetlere alınabilir.

- **Hayvan fotoğrafı:** jpg/png/webp, en fazla 2 MB; tür ve boyut sunucuda doğrulanır, dosyalar `wwwroot/uploads/pets` altında rastgele adla saklanır.

- **Admin paneli:** istatistik kartları, hizmet bazlı gelir, doktor performansı; **Doktor yönetimi** (tek formda hesap + rol + hizmet + müsaitlik ile doktor ekleme, pasif yapma/yeniden aktifleştirme, silme), kullanıcı rol yönetimi ve parola sıfırlama. Pasif doktor randevu alamaz, hesabı kilitlenir, bekleyen gelecek randevuları reddedilir.

- **Dolu saat gösterilmez:** Örneğin 18.12.2026 14:30 için randevu alındığında, aynı hekim ve gün için randevu ekranındaki saat seçeneklerinden 14:30 (ve hizmet süresiyle kesişen saatler) listeden kaldırılır. Böylece kullanıcı çakışan saati hiç seçemez; sunucu ayrıca kaydetmeden önce çakışmayı tekrar kontrol eder.
- **Ondalık giriş:** Ağırlık ve ücret alanlarında `5,00` ve `5.00` biçimleri kabul edilir.

## Yetkilendirme
| Rol | Yetkiler |
|---|---|
| Üye | Kendi hayvanlarını ve randevularını görür/yönetir; bekleyen randevusunu iptal eder |
| Veteriner | Kendi randevularını onaylar/reddeder, muayene notu ve aşı girer, tüm hayvanları görür |
| Admin | Klinik, hizmet, veteriner yönetimi; kullanıcı ve rol yönetimi; yönetim paneli (istatistik, gelir) |

Üye, başka kullanıcının kaydına Id ile erişmeye çalışırsa 404 alır (sahiplik kontrolü sunucu tarafındadır).

## REST API
Kimlik: oturum çerezi veya `Authorization: Bearer <token>` (token: menüdeki anahtar simgesi).

| Metot | Adres | Açıklama | Kodlar |
|---|---|---|---|
| GET | /api/services?q=&maxPrice= | Hizmet listesi (herkese açık) | 200 |
| GET | /api/vets?serviceId= | Veterinerler (herkese açık) | 200 |
| GET | /api/slots?serviceId=&date=yyyy-MM-dd | Boş saatler (herkese açık) | 200, 400, 404 |
| GET | /api/pets, /api/pets/{id} | Hayvanlar (sahibine özel) | 200, 401, 404 |
| GET | /api/pets/{id}/vaccines | Aşı takvimi | 200, 401, 404 |
| GET | /api/appointments?status=&from=&to= | Randevular (rolüne göre) | 200, 401 |
| GET | /api/appointments/{id} | Randevu detayı | 200, 404 |
| POST | /api/appointments | Randevu oluşturur | 201, 400, 401, 404 |
| PATCH | /api/appointments/{id}/status | Onay/red (Admin, Veteriner) | 200, 400, 403, 404 |
| GET | /api/reports/revenue | Hizmet bazlı gelir (Admin) | 200, 403 |

Örnek istek:

    POST /api/appointments
    {"petId":1,"clinicServiceId":1,"vetId":1,"start":"2026-12-01T10:00:00"}

    201 Created
    {"id":3,"pet":"Pamuk","service":"Muayene","vet":"Dr. Ayşe Demir","start":"2026-12-01T10:00:00","end":"2026-12-01T10:30:00","price":500.0,"status":"Bekliyor","rejectReason":null}

Çakışmada `400 {"message":"Hekimin 10:00-10:30 arasında başka randevusu var."}` döner.

## MCP Sunucusu
Adres: `/mcp` (Streamable HTTP). Her istek `Authorization: Bearer <token>` ile yetkilendirilir; araçlar yalnızca token sahibinin verisini kullanır.

| Araç | Tür | Açıklama |
|---|---|---|
| hizmetleri_listele | okuma | Hizmet, süre ve ücretler |
| uygun_saatler | okuma | Verilen gün ve hizmet için boş hekim/saatler |
| asi_takvimi | okuma | Kullanıcının hayvanının geçmiş ve yaklaşan aşıları |
| randevu_olustur | **yazma** | Randevu oluşturur, çakışmada nedenini söyler |

Token üretme: giriş yap, menüdeki anahtar simgesi, **Yeni token üret**. Test için MCP Inspector kullanılabilir.

## Birim Testleri
Randevu iş kuralları (çakışma, çalışma saati, geçmiş tarih, hizmet yetkisi, müsaitlik, sahiplik, boş saat listesi) xUnit ile test edilir:

    dotnet test Tests

## Ekran Görüntüleri
### Admin paneli
![Admin paneli](docs/admin.png)

### Randevu ekranı (jQuery ile boş saatler)
![Randevu ekranı (jQuery ile boş saatler)](docs/randevu.png)

### Çakışma önleme: 18.12.2026 14:30 dolu olduğu için Dr. Ayşe Demir listesinde 14:30 görünmüyor
![Çakışma önleme: 18.12.2026 14:30 dolu olduğu için Dr. Ayşe Demir listesinde 14:30 görünmüyor](docs/cakisma.png)

### REST API: GET /api/services çıktısı
![REST API: GET /api/services çıktısı](docs/api.png)


### MCP istemcisinden araç çağrıları
![MCP istemcisinden araç çağrıları](docs/mcp-cagri.png)

## Geliştirme Notları
- SQLite `decimal` toplamayı desteklemediği için gelir gruplaması bellekte yapılır.
- Parola kuralları ödev gereği (`sau`) gevşetilmiştir.



## Geliştiren
 Burak Kahveci B241210084 1-A web programlama
