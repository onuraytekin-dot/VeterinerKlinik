using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Data;

/// <summary>
/// Uygulama her açıldığında çalışır:
/// 1) Bekleyen migration'ları uygular (veritabanı yoksa oluşturur),
/// 2) Rolleri ve admin hesabını oluşturur,
/// 3) Veritabanı boşsa sunum/test için örnek veteriner, üye ve evcil hayvanlar ekler.
/// Her adım önce "zaten var mı?" diye kontrol eder, yani tekrar tekrar çalışması sorun olmaz.
/// </summary>
public static class BaslangicVerisi
{
    public const string AdminEmail = "b231200013@sakarya.edu.tr";
    private const string AdminSifre = "sau";       // Ödev dokümanında belirtilen şifre
    private const string DemoSifre = "sau";        // Örnek hesapların şifresi (sadece test için)

    public static async Task OlusturAsync(IServiceProvider servisler)
    {
        using var scope = servisler.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        await db.Database.MigrateAsync();

        // 1) Roller
        foreach (var rol in Roller.Tumu)
        {
            if (!await roleManager.RoleExistsAsync(rol))
                await roleManager.CreateAsync(new IdentityRole(rol));
        }

        // 2) Admin hesabı
        await KullaniciOlusturAsync(userManager, AdminEmail, AdminSifre, "Sistem Yöneticisi", Roller.Admin);

        // 3) Örnek veriler (yalnızca hiç veteriner yoksa)
        if (!await db.Veterinerler.AnyAsync())
            await OrnekKlinikVerileriAsync(db, userManager);

        // 4) Örnek randevu geçmişi (raporlar ve sunum için; yalnızca hiç tamamlanmış randevu yoksa)
        await OrnekRandevularAsync(db);
    }

    private static async Task OrnekKlinikVerileriAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        var ayseHesap = await KullaniciOlusturAsync(userManager, "ayse.yilmaz@klinik.com", DemoSifre, "Dr. Ayşe Yılmaz", Roller.Veteriner);
        var mehmetHesap = await KullaniciOlusturAsync(userManager, "mehmet.demir@klinik.com", DemoSifre, "Dr. Mehmet Demir", Roller.Veteriner);
        var uye = await KullaniciOlusturAsync(userManager, "uye@ornek.com", DemoSifre, "Zeynep Kaya", Roller.Uye);

        var uzmanliklar = await db.UzmanlikAlanlari.ToDictionaryAsync(u => u.Id);
        var hizmetler = await db.Hizmetler.ToDictionaryAsync(h => h.Id);

        var ayse = new Veteriner
        {
            AdSoyad = "Dr. Ayşe Yılmaz",
            Unvan = "Veteriner Hekim",
            Telefon = "0264 555 10 01",
            KullaniciId = ayseHesap.Id,
            Uzmanliklar = { uzmanliklar[1], uzmanliklar[4] },          // Küçük Hayvan, Dermatoloji
            Hizmetler = { hizmetler[1], hizmetler[2], hizmetler[5] }, // Muayene, Aşı, Tıraş ve Bakım
        };
        // Hafta içi her gün 09:00-17:00
        for (var gun = DayOfWeek.Monday; gun <= DayOfWeek.Friday; gun++)
            ayse.Musaitlikler.Add(new VeterinerMusaitlik { Gun = gun, BaslangicSaati = new(9, 0), BitisSaati = new(17, 0) });

        var mehmet = new Veteriner
        {
            AdSoyad = "Dr. Mehmet Demir",
            Unvan = "Uzm. Veteriner Hekim",
            Telefon = "0264 555 10 02",
            KullaniciId = mehmetHesap.Id,
            Uzmanliklar = { uzmanliklar[3], uzmanliklar[5] },          // Cerrahi, Diş Hekimliği
            Hizmetler = { hizmetler[1], hizmetler[3], hizmetler[4] }, // Muayene, Kısırlaştırma, Diş Temizliği
            Musaitlikler =
            {
                new() { Gun = DayOfWeek.Monday, BaslangicSaati = new(10, 0), BitisSaati = new(18, 0) },
                new() { Gun = DayOfWeek.Wednesday, BaslangicSaati = new(10, 0), BitisSaati = new(18, 0) },
                new() { Gun = DayOfWeek.Friday, BaslangicSaati = new(10, 0), BitisSaati = new(18, 0) },
                new() { Gun = DayOfWeek.Saturday, BaslangicSaati = new(10, 0), BitisSaati = new(15, 0) },
            }
        };

        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var pamuk = new EvcilHayvan
        {
            Ad = "Pamuk", Tur = "Kedi", Irk = "Van Kedisi", Kilo = 4.2,
            DogumTarihi = bugun.AddYears(-2).AddMonths(-3), SahipId = uye.Id,
            AsiKayitlari =
            {
                new() { AsiAdi = "Karma Aşı", YapildigiTarih = bugun.AddMonths(-11), SonrakiDozTarihi = bugun.AddDays(20) },
                new() { AsiAdi = "Kuduz", YapildigiTarih = bugun.AddMonths(-6), SonrakiDozTarihi = bugun.AddMonths(6) },
                new() { AsiAdi = "İç Parazit", YapildigiTarih = bugun.AddMonths(-2), SonrakiDozTarihi = bugun.AddMonths(1) },
            }
        };
        var karabas = new EvcilHayvan
        {
            Ad = "Karabaş", Tur = "Köpek", Irk = "Golden Retriever", Kilo = 28.5,
            DogumTarihi = bugun.AddYears(-4), SahipId = uye.Id,
            AsiKayitlari =
            {
                new() { AsiAdi = "Karma Aşı", YapildigiTarih = bugun.AddMonths(-3), SonrakiDozTarihi = bugun.AddMonths(9) },
                new() { AsiAdi = "Kuduz", YapildigiTarih = bugun.AddMonths(-13), SonrakiDozTarihi = bugun.AddMonths(-1), Not = "Dozu gecikti" },
            }
        };

        db.Veterinerler.AddRange(ayse, mehmet);
        db.EvcilHayvanlar.AddRange(pamuk, karabas);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Geçmiş tarihli tamamlanmış randevular, bir reddedilmiş, bir not bekleyen ve bir yaklaşan randevu ekler.
    /// Geçmiş tarihli kayıtlar RandevuServisi kurallarından (geçmişe randevu alınamaz) geçemeyeceği için
    /// doğrudan veritabanına yazılır; tarihler hekimin çalıştığı günlere denk getirilir.
    /// </summary>
    private static async Task OrnekRandevularAsync(ApplicationDbContext db)
    {
        if (await db.Randevular.AnyAsync(r => r.Durum == RandevuDurumu.Tamamlandi)) return;

        var ayse = await db.Veterinerler.Include(v => v.Musaitlikler).FirstOrDefaultAsync(v => v.AdSoyad == "Dr. Ayşe Yılmaz");
        var mehmet = await db.Veterinerler.Include(v => v.Musaitlikler).FirstOrDefaultAsync(v => v.AdSoyad == "Dr. Mehmet Demir");
        var pamuk = await db.EvcilHayvanlar.FirstOrDefaultAsync(h => h.Ad == "Pamuk");
        var karabas = await db.EvcilHayvanlar.FirstOrDefaultAsync(h => h.Ad == "Karabaş");
        var hizmetler = await db.Hizmetler.ToDictionaryAsync(h => h.Id);
        if (ayse is null || mehmet is null || pamuk is null || karabas is null || hizmetler.Count < 5) return;

        // Hekimin çalıştığı bir güne denk gelene kadar geriye (veya ileriye) kay
        static DateTime CalistigiGun(Veteriner v, DateTime gun, int yon)
        {
            while (!v.Musaitlikler.Any(m => m.Gun == gun.DayOfWeek)) gun = gun.AddDays(yon);
            return gun;
        }

        Randevu Yeni(EvcilHayvan h, Veteriner v, int hizmetId, int gunFark, int saat, int dakika,
                     RandevuDurumu durum, string? not = null, string? sahipNotu = null, string? redNedeni = null)
        {
            var gun = CalistigiGun(v, DateTime.Today.AddDays(gunFark), gunFark < 0 ? -1 : 1);
            var hizmet = hizmetler[hizmetId];
            var baslangic = gun.AddHours(saat).AddMinutes(dakika);
            return new Randevu
            {
                EvcilHayvanId = h.Id, VeterinerId = v.Id, HizmetId = hizmetId,
                BaslangicZamani = baslangic, SureDakika = hizmet.SureDakika, Ucret = hizmet.Ucret,
                Durum = durum, MuayeneNotu = not, SahipNotu = sahipNotu, RedNedeni = redNedeni,
                OlusturulmaZamani = baslangic.AddDays(-3),
            };
        }

        const RandevuDurumu T = RandevuDurumu.Tamamlandi;
        db.Randevular.AddRange(
            Yeni(pamuk, ayse, 1, -40, 10, 0, T, "Genel sağlık kontrolü yapıldı. Ateş ve kilo normal. Hafif diş taşı başlangıcı gözlendi."),
            Yeni(karabas, ayse, 2, -35, 14, 0, T, "Karma aşı uygulandı. Aşı sonrası reaksiyon gözlenmedi."),
            Yeni(karabas, mehmet, 4, -30, 11, 0, T, "Diş taşı temizliği yapıldı. 6 ay sonra kontrol önerildi."),
            Yeni(pamuk, ayse, 5, -25, 10, 0, T, "Tüy bakımı, banyo ve tırnak kesimi yapıldı."),
            Yeni(karabas, ayse, 1, -20, 15, 0, T, "Kulak kaşıntısı şikayeti. Hafif dış kulak iltihabı; 7 gün kulak damlası verildi.",
                 sahipNotu: "Kulağını sürekli kaşıyor."),
            Yeni(pamuk, mehmet, 3, -14, 10, 30, T, "Kısırlaştırma operasyonu sorunsuz tamamlandı. 10 gün yakalık kullanılacak, dikişler 10. gün alınacak."),
            Yeni(pamuk, ayse, 1, -10, 11, 0, RandevuDurumu.Reddedildi, redNedeni: "Hekim o gün kongrede; lütfen başka bir gün seçiniz."),
            Yeni(pamuk, ayse, 1, -7, 11, 0, T, "Operasyon sonrası dikiş kontrolü. İyileşme normal, dikişler alındı."),
            Yeni(karabas, mehmet, 1, -3, 13, 0, T, "Genel kontrol. Kilo artışı nedeniyle diyet mama ve günlük yürüyüş önerildi."),
            // Saati geçmiş ama henüz notu girilmemiş onaylı randevu (veteriner panelinde "not bekleyen" olarak görünür)
            Yeni(karabas, ayse, 2, -1, 9, 30, RandevuDurumu.Onaylandi, sahipNotu: "Kuduz aşısı dozu gecikti."),
            // Yaklaşan onaylı randevu
            Yeni(karabas, mehmet, 1, 3, 11, 0, RandevuDurumu.Onaylandi, sahipNotu: "Diyet kontrolü."));

        await db.SaveChangesAsync();
    }

    /// <summary>Kullanıcı yoksa oluşturur ve rolünü atar; varsa mevcut kullanıcıyı döndürür.</summary>
    private static async Task<ApplicationUser> KullaniciOlusturAsync(
        UserManager<ApplicationUser> userManager, string email, string sifre, string adSoyad, string rol)
    {
        var kullanici = await userManager.FindByEmailAsync(email);
        if (kullanici is null)
        {
            kullanici = new ApplicationUser { UserName = email, Email = email, AdSoyad = adSoyad, EmailConfirmed = true };
            var sonuc = await userManager.CreateAsync(kullanici, sifre);
            if (!sonuc.Succeeded)
                throw new InvalidOperationException($"{email} oluşturulamadı: " +
                    string.Join(", ", sonuc.Errors.Select(e => e.Description)));
        }

        if (!await userManager.IsInRoleAsync(kullanici, rol))
            await userManager.AddToRoleAsync(kullanici, rol);

        return kullanici;
    }
}
