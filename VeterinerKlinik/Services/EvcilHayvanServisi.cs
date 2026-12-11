using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Services;

/// <summary>Bir hayvanın aşı takvimi: geçmiş, yaklaşan ve dozu gecikmiş aşılar.</summary>
public record AsiTakvimi(
    EvcilHayvan Hayvan,
    List<AsiKaydi> Gecmis,
    List<AsiKaydi> Yaklasan,
    List<AsiKaydi> Geciken);

/// <summary>
/// Evcil hayvan ve aşı kaydı iş kuralları TEK YERDE burada yazılır.
/// MVC controller'ları, REST API ve MCP araçları veritabanına doğrudan değil, bu servis üzerinden erişir.
///
/// Yetki kuralı: Üye yalnızca KENDİ hayvanlarını görür/düzenler.
/// Admin hepsini görür ve düzenler. Veteriner hepsini görür, aşı kaydı ekleyebilir.
/// Yetkisi olmayan kayıt için null döndürülür; controller da 404 verir.
/// (403 yerine 404 vermek, başkasına ait bir kaydın var olduğunu bile belli etmez.)
/// </summary>
public class EvcilHayvanServisi(ApplicationDbContext db)
{
    // ------------------------- Sorgular -------------------------

    /// <summary>Kullanıcının görebileceği hayvanların sorgusu. Tüm okuma işlemleri buradan başlar.</summary>
    private IQueryable<EvcilHayvan> GorunurHayvanlar(IstekSahibi kim)
    {
        var sorgu = db.EvcilHayvanlar.AsQueryable();
        if (!kim.TumHayvanlariGorebilir)
            sorgu = sorgu.Where(h => h.SahipId == kim.KullaniciId);
        return sorgu;
    }

    public Task<List<EvcilHayvan>> ListeleAsync(IstekSahibi kim) =>
        GorunurHayvanlar(kim)
            .Include(h => h.Sahip)
            .Include(h => h.AsiKayitlari)
            .OrderBy(h => h.Ad)
            .ToListAsync();

    /// <summary>Hayvanı aşı kayıtları ve sahibiyle getirir. Görme yetkisi yoksa null.</summary>
    public Task<EvcilHayvan?> GetirAsync(int id, IstekSahibi kim) =>
        GorunurHayvanlar(kim)
            .Include(h => h.Sahip)
            .Include(h => h.AsiKayitlari)
            .FirstOrDefaultAsync(h => h.Id == id);

    /// <summary>Adı verilen hayvanları getirir (MCP'de "Pamuk'un aşısı ne zaman?" gibi sorular için).</summary>
    public Task<List<EvcilHayvan>> AdIleBulAsync(string ad, IstekSahibi kim)
    {
        var aranan = ad.Trim().ToLower();
        return GorunurHayvanlar(kim)
            .Include(h => h.AsiKayitlari)
            .Where(h => h.Ad.ToLower() == aranan)
            .ToListAsync();
    }

    /// <summary>Bir hayvanın geçmiş / yaklaşan / gecikmiş aşılarını hesaplar.</summary>
    public async Task<AsiTakvimi?> AsiTakvimiAsync(int hayvanId, IstekSahibi kim, int yaklasanGun = 60)
    {
        var hayvan = await GetirAsync(hayvanId, kim);
        return hayvan is null ? null : AsiTakvimiHesapla(hayvan, yaklasanGun);
    }

    public static AsiTakvimi AsiTakvimiHesapla(EvcilHayvan hayvan, int yaklasanGun = 60)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var sinir = bugun.AddDays(yaklasanGun);
        var asilar = hayvan.AsiKayitlari;

        return new AsiTakvimi(
            hayvan,
            Gecmis: asilar.OrderByDescending(a => a.YapildigiTarih).ToList(),
            Yaklasan: asilar.Where(a => a.SonrakiDozTarihi >= bugun && a.SonrakiDozTarihi <= sinir)
                            .OrderBy(a => a.SonrakiDozTarihi).ToList(),
            Geciken: asilar.Where(a => a.SonrakiDozTarihi < bugun && !SonrakiDozYapildiMi(a, asilar))
                           .OrderBy(a => a.SonrakiDozTarihi).ToList());
    }

    /// <summary>Gecikmiş görünen dozdan sonra aynı aşı tekrar yapıldıysa artık gecikmiş sayılmaz.</summary>
    private static bool SonrakiDozYapildiMi(AsiKaydi asi, IEnumerable<AsiKaydi> tumu) =>
        tumu.Any(a => a.Id != asi.Id && a.AsiAdi == asi.AsiAdi && a.YapildigiTarih > asi.YapildigiTarih);

    // ------------------------- Yetki kontrolleri -------------------------

    public static bool DuzenleyebilirMi(EvcilHayvan hayvan, IstekSahibi kim) =>
        kim.AdminMi || hayvan.SahipId == kim.KullaniciId;

    /// <summary>Aşı kaydını hayvanın sahibi, Admin veya Veteriner girebilir.</summary>
    public static bool AsiDuzenleyebilirMi(EvcilHayvan hayvan, IstekSahibi kim) =>
        kim.AdminMi || kim.VeterinerMi || hayvan.SahipId == kim.KullaniciId;

    // ------------------------- Doğrulama -------------------------

    public static IEnumerable<(string Alan, string Mesaj)> HayvanHatalari(EvcilHayvan h)
    {
        if (h.DogumTarihi > DateOnly.FromDateTime(DateTime.Today))
            yield return (nameof(EvcilHayvan.DogumTarihi), "Doğum tarihi gelecekte olamaz.");
        if (h.DogumTarihi < DateOnly.FromDateTime(DateTime.Today).AddYears(-60))
            yield return (nameof(EvcilHayvan.DogumTarihi), "Doğum tarihi 60 yıldan eski olamaz.");
    }

    public static IEnumerable<(string Alan, string Mesaj)> AsiHatalari(AsiKaydi a)
    {
        if (a.YapildigiTarih > DateOnly.FromDateTime(DateTime.Today))
            yield return (nameof(AsiKaydi.YapildigiTarih), "Yapıldığı tarih gelecekte olamaz.");
        if (a.SonrakiDozTarihi is not null && a.SonrakiDozTarihi <= a.YapildigiTarih)
            yield return (nameof(AsiKaydi.SonrakiDozTarihi), "Sonraki doz tarihi, yapıldığı tarihten sonra olmalıdır.");
    }

    // ------------------------- Hayvan CRUD -------------------------

    public async Task<EvcilHayvan> EkleAsync(EvcilHayvan hayvan)
    {
        db.EvcilHayvanlar.Add(hayvan);
        await db.SaveChangesAsync();
        return hayvan;
    }

    public async Task<bool> GuncelleAsync(int id, EvcilHayvan form, IstekSahibi kim)
    {
        var hayvan = await GetirAsync(id, kim);
        if (hayvan is null || !DuzenleyebilirMi(hayvan, kim)) return false;

        hayvan.Ad = form.Ad;
        hayvan.Tur = form.Tur;
        hayvan.Irk = form.Irk;
        hayvan.DogumTarihi = form.DogumTarihi;
        hayvan.Kilo = form.Kilo;
        if (form.FotografYolu is not null) hayvan.FotografYolu = form.FotografYolu;
        // Sahibini sadece Admin değiştirebilir
        if (kim.AdminMi && !string.IsNullOrEmpty(form.SahipId)) hayvan.SahipId = form.SahipId;

        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Hayvanı siler (aşı kayıtları ve randevuları da Cascade ile silinir). Silinen fotoğraf yolunu döner.</summary>
    public async Task<(bool Basarili, string? FotografYolu)> SilAsync(int id, IstekSahibi kim)
    {
        var hayvan = await GetirAsync(id, kim);
        if (hayvan is null || !DuzenleyebilirMi(hayvan, kim)) return (false, null);

        db.EvcilHayvanlar.Remove(hayvan);
        await db.SaveChangesAsync();
        return (true, hayvan.FotografYolu);
    }

    // ------------------------- Aşı kaydı CRUD -------------------------

    /// <summary>Aşı kaydını, bağlı olduğu hayvanın yetki kontrolüyle birlikte getirir.</summary>
    public async Task<AsiKaydi?> AsiGetirAsync(int asiId, IstekSahibi kim)
    {
        var asi = await db.AsiKayitlari.Include(a => a.EvcilHayvan).FirstOrDefaultAsync(a => a.Id == asiId);
        if (asi?.EvcilHayvan is null) return null;
        if (!kim.TumHayvanlariGorebilir && asi.EvcilHayvan.SahipId != kim.KullaniciId) return null;
        return asi;
    }

    public async Task<AsiKaydi?> AsiEkleAsync(int hayvanId, AsiKaydi asi, IstekSahibi kim)
    {
        var hayvan = await GetirAsync(hayvanId, kim);
        if (hayvan is null || !AsiDuzenleyebilirMi(hayvan, kim)) return null;

        asi.Id = 0;
        asi.EvcilHayvanId = hayvanId;
        db.AsiKayitlari.Add(asi);
        await db.SaveChangesAsync();
        return asi;
    }

    public async Task<bool> AsiGuncelleAsync(int asiId, AsiKaydi form, IstekSahibi kim)
    {
        var asi = await AsiGetirAsync(asiId, kim);
        if (asi is null || !AsiDuzenleyebilirMi(asi.EvcilHayvan!, kim)) return false;

        asi.AsiAdi = form.AsiAdi;
        asi.YapildigiTarih = form.YapildigiTarih;
        asi.SonrakiDozTarihi = form.SonrakiDozTarihi;
        asi.Not = form.Not;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<int?> AsiSilAsync(int asiId, IstekSahibi kim)
    {
        var asi = await AsiGetirAsync(asiId, kim);
        if (asi is null || !AsiDuzenleyebilirMi(asi.EvcilHayvan!, kim)) return null;

        db.AsiKayitlari.Remove(asi);
        await db.SaveChangesAsync();
        return asi.EvcilHayvanId;
    }
}
