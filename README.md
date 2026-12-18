# Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci No:** B231200013
- **Ad Soyad:** Onur Aytekin
- **Ders:** BSM311 Web Programlama
- **Ders Grubu:** 1. Öğretim B
- **GitHub:** https://github.com/onuraytekin-dot/VeterinerKlinik

![Ana sayfa](docs/ekran-goruntuleri/01-ana-sayfa.png)

---

## İçindekiler

1. [Proje Hakkında](#1-proje-hakkında)
2. [Kullanılan Teknolojiler](#2-kullanılan-teknolojiler)
3. [Kurulum ve Demo Hesaplar](#3-kurulum-ve-demo-hesaplar)
4. [Roller ve Yetkiler](#4-roller-ve-yetkiler)
5. [Veritabanı Modeli (ER Diyagramı)](#5-veritabanı-modeli-er-diyagramı)
6. [İş Kuralları](#6-iş-kuralları)
7. [Ekran Görüntüleri](#7-ekran-görüntüleri)
8. [REST API](#8-rest-api)
9. [MCP Sunucusu](#9-mcp-sunucusu)
10. [Güvenlik](#10-güvenlik)
11. [Proje Yapısı](#11-proje-yapısı)
12. [Bilinen Kısıtlar](#12-bilinen-kısıtlar)

---

## 1. Proje Hakkında

Bu proje, Sakarya Üniversitesi Web Programlama dersi kapsamında ASP.NET Core MVC ile geliştirilen bir **Veteriner Kliniği Randevu ve Hasta Takip Sistemi**dir.

Sistem ile:

- Kliniğin çalışma saatleri ve sunduğu hizmetler (muayene, aşı, kısırlaştırma, diş temizliği, tıraş ve bakım vb.) süre ve ücretleriyle tanımlanır. Çalışma saatleri yönetim panelinden değiştirilebilir.
- Veteriner hekimler, uzmanlık alanları, verebildikleri hizmetler ve haftalık müsaitlik saatleriyle yönetilir.
- Hayvan sahipleri üye olup birden fazla evcil hayvan (fotoğrafıyla) kaydedebilir; her hayvanın aşı geçmişi, yaklaşan ve geciken aşıları takip edilir.
- Randevular hekimin müsaitliği, kliniğin çalışma saatleri, mevcut randevular ve **hizmet süresi** dikkate alınarak çakışma kontrolüyle oluşturulur. Uygun saatler randevu ekranında hekim bazında listelenir.
- Randevular **Bekliyor** durumunda oluşur; Admin veya ilgili veteriner **onaylar** ya da **gerekçesiyle reddeder**.
- Zamanı gelen randevuyu hekim **muayene notu** girerek tamamlar; hayvan sahibi notu randevu detayında görür.
- REST API, LINQ ile filtrelenmiş verileri (uygun hekimler ve saatler, aşı takvimi, hizmet bazlı gelir raporu vb.) DTO'lar ve doğru HTTP kodlarıyla sunar.
- **MCP (Model Context Protocol) sunucusu**, MCP istemcilerinin (MCP Inspector, VS Code vb.) aynı servis katmanını ve yetkilendirmeyi kullanarak uygun saatleri sorgulamasını, aşı takvimini görmesini ve randevu oluşturup iptal etmesini sağlar.

## 2. Kullanılan Teknolojiler

| Katman | Teknoloji |
|---|---|
| Uygulama | ASP.NET Core MVC (.NET 10), C# |
| Veri erişimi | Entity Framework Core 10 (Code First, Migration), LINQ |
| Veritabanı | SQLite |
| Kimlik / yetki | ASP.NET Core Identity (Admin, Veteriner, Üye rolleri) + kişisel erişim anahtarı (Bearer) |
| API | ASP.NET Core Web API (`[ApiController]`), DTO, JSON |
| MCP | ModelContextProtocol.AspNetCore 2.4 (Streamable HTTP, `/mcp`) |
| Arayüz | Razor, Bootstrap 5, HTML5, CSS3, JavaScript, jQuery, jQuery Validation |

## 3. Kurulum ve Demo Hesaplar

Gereksinim: [.NET 10 SDK](https://dotnet.microsoft.com/download). SQLite ayrıca kurulmaz; veritabanı dosyası (`app.db`) ilk çalıştırmada otomatik oluşur.

```bash
git clone https://github.com/onuraytekin-dot/VeterinerKlinik.git
cd VeterinerKlinik
dotnet run --project VeterinerKlinik
```

Uygulama açılırken migration'ları uygular, rolleri ve admin hesabını oluşturur, örnek verileri (hekimler, üye, hayvanlar, geçmiş ve gelecek randevular) ekler. Adres: `http://localhost:5025`

| Rol | E-posta | Şifre |
|---|---|---|
| Admin | b231200013@sakarya.edu.tr | sau |
| Veteriner | ayse.yilmaz@klinik.com | sau |
| Veteriner | mehmet.demir@klinik.com | sau |
| Üye | uye@ornek.com | sau |

> Şifreler yalnızca yerel demo verisi içindir; repoda gerçek bir şifre veya API anahtarı bulunmaz. `app.db` ve yüklenen fotoğraflar `.gitignore` ile dışarıda tutulur.

Migration'lar (`VeterinerKlinik/Data/Migrations`): `CreateIdentitySchema`, `KlinikTablolari`, `RandevuRedNedeni`, `ErisimAnahtarlari`.

## 4. Roller ve Yetkiler

| İşlem | Ziyaretçi | Üye | Veteriner | Admin |
|---|:-:|:-:|:-:|:-:|
| Hizmetleri, hekimleri, çalışma saatlerini görme | ✔ | ✔ | ✔ | ✔ |
| Üye olma | ✔ | | | |
| Kendi evcil hayvanlarını ve aşı kayıtlarını yönetme | | ✔ | | ✔ (tümü) |
| Hasta kayıtlarını görme, aşı kaydı ekleme | | | ✔ | ✔ |
| Randevu alma / kendi randevusunu iptal etme | | ✔ | | ✔ |
| Kendi randevularını onaylama / reddetme | | | ✔ | ✔ (tümü) |
| Muayene notu girip randevuyu tamamlama | | | ✔ | ✔ |
| Hizmet, hekim, uzmanlık alanı, çalışma saati CRUD | | | | ✔ |
| Yönetim paneli, kullanıcı listesi, gelir raporu | | | | ✔ |

## 5. Veritabanı Modeli (ER Diyagramı)

```mermaid
erDiagram
    KULLANICI ||--o{ EVCIL_HAYVAN : "sahibidir"
    KULLANICI |o--o| VETERINER : "hesabıdır"
    KULLANICI ||--o{ ERISIM_ANAHTARI : "sahibidir"
    EVCIL_HAYVAN ||--o{ ASI_KAYDI : "aşıları"
    EVCIL_HAYVAN ||--o{ RANDEVU : "alır"
    VETERINER ||--o{ RANDEVU : "yapar"
    HIZMET ||--o{ RANDEVU : "türü"
    VETERINER ||--o{ VETERINER_MUSAITLIK : "çalışma saatleri"
    VETERINER }o--o{ HIZMET : "verir (VeterinerHizmetleri)"
    VETERINER }o--o{ UZMANLIK_ALANI : "uzmanlığı (VeterinerUzmanliklari)"

    KULLANICI {
        string Id PK
        string AdSoyad
        string Email
        string Rol "Admin, Veteriner, Uye"
    }
    EVCIL_HAYVAN {
        int Id PK
        string Ad
        string Tur
        string Irk
        date DogumTarihi
        double Kilo
        string FotografYolu
        string SahipId FK
    }
    ASI_KAYDI {
        int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        date YapildigiTarih
        date SonrakiDozTarihi
        string Not
    }
    VETERINER {
        int Id PK
        string AdSoyad
        string Unvan
        string Telefon
        string KullaniciId FK
    }
    VETERINER_MUSAITLIK {
        int Id PK
        int VeterinerId FK
        int Gun
        time BaslangicSaati
        time BitisSaati
    }
    UZMANLIK_ALANI {
        int Id PK
        string Ad
    }
    HIZMET {
        int Id PK
        string Ad
        string Aciklama
        int SureDakika
        decimal Ucret
    }
    RANDEVU {
        int Id PK
        int EvcilHayvanId FK
        int VeterinerId FK
        int HizmetId FK
        datetime BaslangicZamani
        int SureDakika "alındığı andaki süre"
        decimal Ucret "alındığı andaki ücret"
        int Durum "Bekliyor, Onaylandi, Reddedildi, Tamamlandi, IptalEdildi"
        string SahipNotu
        string MuayeneNotu
        string RedNedeni
        datetime OlusturulmaZamani
    }
    CALISMA_SAATI {
        int Id PK
        int Gun
        time AcilisSaati
        time KapanisSaati
        bool KapaliMi
    }
    ERISIM_ANAHTARI {
        int Id PK
        string KullaniciId FK
        string Ad
        string Ozet "SHA-256, benzersiz"
        string Onek
        datetime OlusturulmaZamani
        datetime SonKullanimZamani
    }
```

Notlar:

- `KULLANICI`, ASP.NET Core Identity'nin `AspNetUsers` tablosudur (`ApplicationUser`); roller `AspNetRoles`/`AspNetUserRoles` tablolarındadır.
- Randevu, hizmetin **o anki** süre ve ücretini saklar; hizmetin fiyatı sonradan değişse de geçmiş randevular ve raporlar bozulmaz.
- Hayvan silinince aşı kayıtları ve randevuları da silinir (cascade). Randevusu olan hekim ve hizmet silinemez (restrict).
- `(VeterinerId, BaslangicZamani)` üzerinde indeks vardır; çakışma kontrolü bu sorguyu kullanır.

## 6. İş Kuralları

**Randevu çakışma kontrolü** (`Services/RandevuServisi.cs`). Yeni randevu `[başlangıç, başlangıç + hizmet süresi)` aralığını kaplar ve şu durumlarda reddedilir; kullanıcıya nedeni açıkça yazılır:

1. Geçmiş bir zaman seçildiyse veya randevu aynı gün içinde bitmiyorsa,
2. Klinik o gün kapalıysa ya da randevu klinik saatlerinin dışına taşıyorsa,
3. Hekim o hizmeti vermiyorsa veya o gün/saatte müsait değilse,
4. Hekimin aktif (Bekliyor/Onaylandı) bir randevusuyla **zaman aralıkları kesişiyorsa** (`A.baş < B.bit && A.bit > B.baş`), örn. 10:00'daki 60 dakikalık diş temizliği varken 10:30'a 15 dakikalık aşı alınamaz,
5. Aynı hayvanın o saatte başka bir randevusu varsa.

Uygun saatler, aynı kurallarla hekim bazında 15 dakikalık adımlarla hesaplanır (randevu ekranında, API'de ve MCP'de aynı fonksiyon kullanılır).

**Onay akışı:** `Bekliyor` → `Onaylandı` / `Reddedildi` (gerekçe ile). Onaylanan randevu, zamanı geldiğinde muayene notu girilerek `Tamamlandı` yapılır. Sahip, `Bekliyor` veya `Onaylandı` durumundaki ileri tarihli randevusunu iptal edebilir (`İptal Edildi`).

**Aşı takvimi:** Sonraki doz tarihi geçmiş aşılar *gecikmiş*, belirtilen gün sayısı (varsayılan 60) içinde olanlar *yaklaşan* sayılır. Üye ana sayfasında uyarı olarak gösterilir.

**Doğrulama:** Tüm formlarda Data Annotations ile sunucu tarafı, jQuery Validation ile istemci tarafı doğrulama yapılır (ör. doğum tarihi gelecekte olamaz, kilo 0'dan büyük olmalı, kapanış saati açılıştan sonra olmalı, fotoğraf en fazla 2 MB jpg/png/webp).

## 7. Ekran Görüntüleri

### Ziyaretçi

| Ana sayfa | Üye ol |
|---|---|
| ![Ana sayfa](docs/ekran-goruntuleri/01-ana-sayfa.png) | ![Üye ol](docs/ekran-goruntuleri/02-kayit.png) |

| Hizmet detayı: hekim başına en yakın boş saatler (tıklanınca randevu formu dolu açılır) |
|---|
| ![Hizmet detayı](docs/ekran-goruntuleri/13-hizmet-detay.png) |

### Üye

| Üye ana sayfası (aşı uyarısı, hayvanlar, yaklaşan randevular) | Hayvan detayı ve aşı geçmişi |
|---|---|
| ![Üye ana sayfası](docs/ekran-goruntuleri/03-uye-ana-sayfa.png) | ![Hayvan detayı](docs/ekran-goruntuleri/04-hayvan-detay-asilar.png) |

| Randevu al: hizmet ve tarihe göre uygun saatler | Randevularım (durum filtresiyle) |
|---|---|
| ![Randevu al](docs/ekran-goruntuleri/05-randevu-al.png) | ![Randevularım](docs/ekran-goruntuleri/06-randevularim.png) |

| Tamamlanan randevu ve muayene notu |
|---|
| ![Randevu detayı](docs/ekran-goruntuleri/07-randevu-detay-muayene-notu.png) |

### Veteriner

| Veteriner paneli: onay bekleyenler, bugünün randevuları, not bekleyenler |
|---|
| ![Veteriner paneli](docs/ekran-goruntuleri/08-veteriner-paneli.png) |

### Admin

| Yönetim paneli | Klinik çalışma saatleri |
|---|---|
| ![Yönetim paneli](docs/ekran-goruntuleri/09-yonetim-paneli.png) | ![Çalışma saatleri](docs/ekran-goruntuleri/10-calisma-saatleri.png) |

| Veteriner profili ve müsaitlik yönetimi | Kullanıcılar |
|---|---|
| ![Veteriner profili](docs/ekran-goruntuleri/11-veterinerler.png) | ![Kullanıcılar](docs/ekran-goruntuleri/12-uyeler.png) |

## 8. REST API

Tüm uçlar JSON döner. Giriş gerektiren uçlar tarayıcı oturumu (çerez) **veya** `Authorization: Bearer vk_...` başlığıyla kişisel erişim anahtarı kabul eder. Hatalar tek tip gövdeyle döner: `{"hata": "..."}`.

| Kod | Anlamı |
|---|---|
| `200 OK` | Başarılı okuma / işlem |
| `201 Created` | Randevu oluşturuldu (`Location` başlığıyla) |
| `400 Bad Request` | Doğrulama hatası, geçersiz filtre, çakışan saat, geçersiz durum geçişi |
| `401 Unauthorized` | Giriş yapılmamış veya anahtar geçersiz |
| `403 Forbidden` | Rol yetmiyor (ör. üye rapora erişmek istiyor) |
| `404 Not Found` | Kayıt yok **veya kullanıcıya ait değil** |

### Uçlar

| Metot | Uç | Yetki | Açıklama ve LINQ filtreleri |
|---|---|---|---|
| GET | `/api/hizmetler` | Herkes | `arama`, `enFazlaUcret`, `enFazlaSure` |
| GET | `/api/hizmetler/{id}` | Herkes | Tek hizmet (yoksa 404) |
| GET | `/api/veterinerler` | Herkes | `hizmetId`, `uzmanlik`, `gun` (Pazartesi… veya 1–7) |
| GET | `/api/veterinerler/{id}` | Herkes | Hekim, uzmanlıklar, hizmetler, müsaitlik |
| GET | `/api/veterinerler/uygun` | Herkes | `hizmetId`, `tarih`: o gün hizmeti verebilecek hekimler ve boş saatleri |
| GET | `/api/evcilhayvanlar` | Giriş | Üye kendi hayvanlarını, Admin ve veteriner tümünü görür; `tur` |
| GET | `/api/evcilhayvanlar/{id}` | Giriş | Tek hayvan |
| GET | `/api/evcilhayvanlar/{id}/asilar` | Giriş | Aşı geçmişi, yaklaşan ve geciken aşılar; `yaklasanGun` |
| GET | `/api/randevular` | Giriş | `durum`, `baslangic`, `bitis`, `veterinerId`, `evcilHayvanId` |
| GET | `/api/randevular/{id}` | Giriş | Tek randevu |
| POST | `/api/randevular` | Üye, Admin | Randevu oluştur (çakışma kontrolüyle) |
| POST | `/api/randevular/{id}/iptal` | Sahibi, Admin | İptal |
| POST | `/api/randevular/{id}/onayla` | İlgili hekim, Admin | Onay |
| POST | `/api/randevular/{id}/reddet` | İlgili hekim, Admin | Ret, gövde: `{"neden": "..."}` |
| GET | `/api/raporlar/hizmetler` | Admin | `baslangic`, `bitis`: hizmet bazında randevu sayısı ve gelir |

Tüm örnek istekler [`VeterinerKlinik/VeterinerKlinik.http`](VeterinerKlinik/VeterinerKlinik.http) dosyasındadır (Visual Studio / VS Code REST Client ile çalıştırılabilir).

### Örnek: uygun hekim ve saatler (200)

```http
GET /api/veterinerler/uygun?hizmetId=4&tarih=2026-12-21
```

```json
{
  "hizmetId": 4,
  "hizmetAdi": "Diş Temizliği",
  "sureDakika": 60,
  "tarih": "2026-12-21",
  "veterinerler": [
    {
      "veterinerId": 2,
      "adSoyad": "Dr. Mehmet Demir",
      "uygunSaatSayisi": 29,
      "uygunSaatler": ["10:00", "10:15", "10:30", "…", "16:45", "17:00"]
    }
  ]
}
```

Diş temizliğini yalnızca Dr. Mehmet Demir verdiği için tek hekim döner. 60 dakikalık hizmet 18:00 kapanışa sığmalı olduğundan son uygun saat 17:00'dir.

### Örnek: aşı takvimi (200)

```http
GET /api/evcilhayvanlar/2/asilar?yaklasanGun=60
```

```json
{
  "evcilHayvanId": 2,
  "evcilHayvanAdi": "Karabaş",
  "asiGecmisi": [
    { "id": 4, "asiAdi": "Karma Aşı", "yapildigiTarih": "2026-09-09", "sonrakiDozTarihi": "2027-09-09", "not": null },
    { "id": 5, "asiAdi": "Kuduz", "yapildigiTarih": "2025-11-09", "sonrakiDozTarihi": "2026-11-09", "not": "Dozu gecikti" }
  ],
  "yaklasanAsilar": [],
  "gecikenAsilar": [
    { "id": 5, "asiAdi": "Kuduz", "yapildigiTarih": "2025-11-09", "sonrakiDozTarihi": "2026-11-09", "not": "Dozu gecikti" }
  ]
}
```

### Örnek: randevu oluşturma (201)

```http
POST /api/randevular
Content-Type: application/json

{
  "evcilHayvanId": 1,
  "hizmetId": 1,
  "veterinerId": 1,
  "baslangic": "2026-12-21T10:00",
  "sahipNotu": "Kontrol muayenesi"
}
```

```http
HTTP/1.1 201 Created
Location: http://localhost:5199/api/randevular/18
```

```json
{
  "id": 18,
  "baslangic": "2026-12-21T10:00:00",
  "bitis": "2026-12-21T10:30:00",
  "sureDakika": 30,
  "ucret": 750,
  "durum": "Bekliyor",
  "evcilHayvanId": 1,
  "evcilHayvanAdi": "Pamuk",
  "veterinerId": 1,
  "veterinerAdi": "Dr. Ayşe Yılmaz",
  "hizmetId": 1,
  "hizmetAdi": "Genel Muayene",
  "sahipNotu": "Kontrol muayenesi",
  "muayeneNotu": null,
  "redNedeni": null
}
```

### Örnek: hata cevapları

Aynı hekime 15 dakika sonrasına randevu (çakışma) → `400 Bad Request`:

```json
{ "hata": "Dr. Ayşe Yılmaz 10:00-10:30 arasında başka bir randevudadır. Seçtiğiniz 10:15-10:45 aralığı bununla çakışıyor." }
```

Zorunlu alanlar eksik → `400 Bad Request`:

```json
{
  "title": "Gönderilen veriler geçerli değil.",
  "status": 400,
  "errors": {
    "HizmetId": ["Hizmet seçilmelidir."],
    "Baslangic": ["Randevu başlangıç zamanı girilmelidir."],
    "VeterinerId": ["Veteriner seçilmelidir."]
  }
}
```

| İstek | Cevap |
|---|---|
| `GET /api/randevular/9999` (yok veya başkasının) | `404` `{"hata":"Randevu bulunamadı."}` |
| `GET /api/raporlar/hizmetler` (üye olarak) | `403` `{"hata":"Bu işlem için yetkiniz yok."}` |
| `GET /api/evcilhayvanlar` (giriş yapmadan) | `401` `{"hata":"Bu işlem için giriş yapmalısınız."}` |

## 9. MCP Sunucusu

Uygulama, `http://localhost:5025/mcp` adresinde **Streamable HTTP** üzerinden bir MCP sunucusu yayınlar (`VeterinerKlinik/Mcp/KlinikAraclari.cs`). Araçlar REST API ve MVC ile **aynı servis katmanını** (`KlinikServisi`, `RandevuServisi`, `EvcilHayvanServisi`) ve aynı yetki kurallarını kullanır; bu yüzden bir kullanıcı MCP üzerinden de yalnızca **kendi** hayvanlarını ve randevularını görebilir.

| Araç | Tür | Parametreler | Ne yapar |
|---|---|---|---|
| `klinik_bilgisi` | okuma | – | Hizmetler (süre/ücret) ve hekimler (uzmanlık, verdiği hizmetler, çalışma saatleri) |
| `uygun_saatler` | okuma | `hizmet`, `tarih`, `veteriner?` | Seçilen gün ve hizmet için hekim bazında boş saatler |
| `asi_takvimi` | okuma | `hayvan?`, `yaklasanGun` | Kullanıcının hayvanlarının geciken ve yaklaşan aşıları |
| `randevularim` | okuma | `durum?` | Kullanıcının son 20 randevusu |
| `randevu_olustur` | **yazma** | `hayvan`, `hizmet`, `tarih`, `saat`, `veteriner?`, `not?` | Çakışma kontrolüyle randevu oluşturur (Bekliyor) |
| `randevu_iptal` | **yazma** | `randevuId` | Kullanıcının kendi randevusunu iptal eder |

- Parametreler insan diliyle verilebilir: hizmet ve hayvan **adıyla**, tarih `yarın`, `2026-12-21` veya `21.12.2026` biçiminde.
- Saat dolu ise araç hata nedenini ve **o günün boş saatlerini önerir**.
- Hatalar MCP'nin `isError` sonucu olarak, Türkçe açıklamayla döner.

### Bağlanma

1. Uygulamada giriş yapıp sağ üstteki kullanıcı menüsünden **Erişim Anahtarlarım** sayfasına gidin ve bir anahtar oluşturun (`vk_...`). Anahtar yalnızca bir kez gösterilir; veritabanında SHA-256 özeti saklanır, istenildiği an silinerek geçersiz kılınır.
2. MCP istemcisinde sunucu adresi olarak `http://localhost:5025/mcp`, başlık olarak `Authorization: Bearer vk_...` girin.

MCP Inspector ile deneme:

```bash
npx @modelcontextprotocol/inspector
# Transport: Streamable HTTP, URL: http://localhost:5025/mcp
# Authentication: Authorization = Bearer vk_...
```

### MCP istemcisinden çağrı ekran görüntüleri

`asi_takvimi` (okuma): Karabaş'ın gecikmiş kuduz aşısı listeleniyor.

![MCP Inspector: aşı takvimi](docs/ekran-goruntuleri/mcp-asi-takvimi.png)

`randevu_olustur` (yazma): Pamuk için 18.12.2026 11:00'e tıraş ve bakım randevusu oluşturuldu; randevu web arayüzünde de "Bekliyor" olarak görünüyor.

![MCP Inspector: randevu oluşturma](docs/ekran-goruntuleri/mcp-randevu-olustur.png)

## 10. Güvenlik

- **Rol bazlı yetkilendirme:** Controller ve action'larda `[Authorize(Roles = ...)]`; menü de role göre değişir.
- **URL değiştirme koruması:** Tüm kayıt sorguları servis katmanında giriş yapan kullanıcıya göre filtrelenir (`IstekSahibi`). Başkasına ait bir kaydın id'si adres çubuğuna, API'ye veya MCP'ye yazılsa da kayıt "yok" sayılır ve `404` döner; varlığı bile sızdırılmaz. Örn. Dr. Mehmet, Dr. Ayşe'nin randevusunu açamaz ve onaylayamaz.
- **CSRF:** Tüm formlar `[ValidateAntiForgeryToken]` ile korunur.
- **Şifreler** Identity ile hash'lenir; **erişim anahtarları** SHA-256 özetiyle saklanır, düz hâli hiçbir yerde tutulmaz.
- **Dosya yükleme:** Hayvan fotoğrafında uzantı, içerik türü ve boyut kontrol edilir; dosya adı sunucuda rastgele (GUID) üretilir.
- Repoda gerçek şifre, bağlantı bilgisi veya API anahtarı yoktur.

## 11. Proje Yapısı

```
VeterinerKlinik/
├── Controllers/            MVC controller'ları (Hizmetler, Veterinerler, EvcilHayvanlar, Randevular, Yonetim, ...)
│   └── Api/                REST API controller'ları
├── Data/                   DbContext, migration'lar, başlangıç (seed) verisi
├── Helpers/                Görünüm yardımcıları (para, tarih, gün adları)
├── Mcp/                    MCP araçları
├── Models/                 Varlıklar, DTO'lar ve ViewModel'ler
├── Services/               İş kuralları (MVC, API ve MCP ortak kullanır)
├── Views/                  Razor görünümleri
├── wwwroot/                CSS, JS, kütüphaneler
└── VeterinerKlinik.http    Örnek API istekleri
```

## 12. Bilinen Kısıtlar

- `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.x paketi için orta seviyeli bir güvenlik bildirimi (NU1902) bulunmaktadır; düzeltme şimdilik yalnızca 11.x sürümünde yayımlandığı için ders kapsamında LTS sürüm (10.x) kullanılmıştır.
- MCP Inspector, isteğe bağlı (nullable) parametreler için "schema portability" uyarısı gösterir; araçların çalışmasını etkilemez.
- Uygulama tek klinik içindir; e-posta/SMS bildirimi yoktur, randevu durumu uygulama içinden takip edilir.
