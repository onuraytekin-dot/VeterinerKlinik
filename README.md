# Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci No:** B231200013
- **Ad Soyad:** Onur Aytekin
- **Ders:** BSM311 Web Programlama
- **Ders Grubu:** 1. Öğretim B
- **GitHub:** https://github.com/onuraytekin-dot/VeterinerKlinik

---

## Proje Hakkında

Bu proje, Sakarya Üniversitesi Web Programlama dersi kapsamında ASP.NET Core MVC ile geliştirilen bir **Veteriner Kliniği Randevu ve Hasta Takip Sistemi**dir.

Sistem ile:

- Kliniğin çalışma saatleri ve sunduğu hizmetler (muayene, aşı, kısırlaştırma, diş temizliği, tıraş ve bakım vb.) süre ve ücretleriyle tanımlanır.
- Veteriner hekimler, uzmanlık alanları, verebildikleri hizmetler ve müsaitlik saatleriyle yönetilir.
- Hayvan sahipleri üye olup birden fazla evcil hayvan kaydedebilir; her hayvanın aşı geçmişi ve yaklaşan aşıları takip edilir.
- Randevular hekimin müsaitliği, mevcut randevular ve hizmet süresi dikkate alınarak çakışma kontrolüyle oluşturulur; "Bekliyor" durumundaki randevular Admin veya ilgili veteriner tarafından onaylanır/reddedilir.
- Tamamlanan randevular için hekim muayene notu girer.
- REST API üzerinden LINQ ile filtrelenmiş raporlar (uygun hekimler, aşı takvimi, hizmet bazlı ciro vb.) sunulur.
- Bir **MCP (Model Context Protocol) sunucusu** sayesinde yapay zekâ asistanları (Claude Desktop, VS Code vb.) uygulamanın araçlarını çağırabilir: ör. "Pamuk'un bir sonraki aşısı ne zaman?"

## Kullanılan Teknolojiler

- ASP.NET Core MVC (.NET 10 LTS), C#
- Entity Framework Core (Code First, Migration), LINQ
- SQLite
- ASP.NET Core Identity (rol bazlı yetkilendirme: Admin, Veteriner, Üye)
- ModelContextProtocol.AspNetCore (MCP C# SDK)
- Bootstrap 5, HTML5, CSS3, JavaScript, jQuery

## Kurulum

```bash
git clone https://github.com/onuraytekin-dot/VeterinerKlinik.git
cd VeterinerKlinik
dotnet ef database update --project VeterinerKlinik
dotnet run --project VeterinerKlinik
```

## Rapor

> Bu bölümler proje geliştikçe doldurulacaktır.

- Veritabanı Modeli (ER Diyagramı)
- Ekran Görüntüleri
- REST API Uçları ve Örnek İstek/Cevap
- MCP Araçları ve MCP İstemcisinden Çağrı Ekran Görüntüsü
