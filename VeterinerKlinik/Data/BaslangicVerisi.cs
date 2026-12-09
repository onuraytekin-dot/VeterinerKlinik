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
        if (await db.Veterinerler.AnyAsync()) return;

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
