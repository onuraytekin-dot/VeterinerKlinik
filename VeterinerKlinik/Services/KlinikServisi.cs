using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Services;

/// <summary>Hizmet bazında randevu sayısı ve gelir raporunun bir satırı.</summary>
public record HizmetRaporSatiri(
    int HizmetId,
    string HizmetAdi,
    int RandevuSayisi,       // bekleyen + onaylı + tamamlanan
    int TamamlananSayisi,
    int IptalVeRedSayisi,
    decimal Gelir,           // tamamlanan randevuların ücret toplamı
    decimal BeklenenGelir);  // bekleyen + onaylı randevuların ücret toplamı

public record YonetimOzeti(
    int UyeSayisi,
    int HayvanSayisi,
    int VeterinerSayisi,
    int HizmetSayisi,
    int BugunkuRandevu,
    int OnayBekleyen,
    int NotBekleyen,
    decimal BuAyGelir,
    decimal BuAyBeklenenGelir,
    List<HizmetRaporSatiri> BuAyHizmetler);

public record KullaniciOzeti(string Id, string AdSoyad, string Email, List<string> Roller, int HayvanSayisi, int RandevuSayisi);

/// <summary>
/// Klinik genelindeki okuma sorguları: hizmet ve veteriner listeleri (filtreli) ve gelir raporu.
/// REST API ve MCP bu servisi kullanır.
/// </summary>
public class KlinikServisi(ApplicationDbContext db)
{
    /// <summary>Hizmetleri ada göre arar; isteğe bağlı en fazla ücret ve süre filtresi.</summary>
    public Task<List<Hizmet>> HizmetleriListeleAsync(string? arama = null, decimal? enFazlaUcret = null, int? enFazlaSure = null)
    {
        var sorgu = db.Hizmetler.AsQueryable();
        if (!string.IsNullOrWhiteSpace(arama))
        {
            var a = arama.Trim().ToLower();
            sorgu = sorgu.Where(h => h.Ad.ToLower().Contains(a));
        }
        if (enFazlaUcret is not null) sorgu = sorgu.Where(h => h.Ucret <= enFazlaUcret);
        if (enFazlaSure is not null) sorgu = sorgu.Where(h => h.SureDakika <= enFazlaSure);
        return sorgu.OrderBy(h => h.Ad).ToListAsync();
    }

    public Task<Hizmet?> HizmetGetirAsync(int id) =>
        db.Hizmetler.FirstOrDefaultAsync(h => h.Id == id);

    /// <summary>
    /// Veterinerleri listeler. Filtreler: belirli bir hizmeti veren, uzmanlık adı içeren,
    /// belirli bir haftanın gününde çalışan hekimler.
    /// </summary>
    public Task<List<Veteriner>> VeterinerleriListeleAsync(int? hizmetId = null, string? uzmanlik = null, DayOfWeek? gun = null)
    {
        var sorgu = VeterinerSorgusu();
        if (hizmetId is not null)
            sorgu = sorgu.Where(v => v.Hizmetler.Any(h => h.Id == hizmetId));
        if (!string.IsNullOrWhiteSpace(uzmanlik))
        {
            var u = uzmanlik.Trim().ToLower();
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(x => x.Ad.ToLower().Contains(u)));
        }
        if (gun is not null)
            sorgu = sorgu.Where(v => v.Musaitlikler.Any(m => m.Gun == gun));
        return sorgu.OrderBy(v => v.AdSoyad).ToListAsync();
    }

    public Task<Veteriner?> VeterinerGetirAsync(int id) =>
        VeterinerSorgusu().FirstOrDefaultAsync(v => v.Id == id);

    private IQueryable<Veteriner> VeterinerSorgusu() =>
        db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler)
            .AsSplitQuery();

    // ======================= Klinik çalışma saatleri =======================

    /// <summary>Haftanın 7 günü, Pazartesi'den başlayarak.</summary>
    public async Task<List<CalismaSaati>> CalismaSaatleriAsync()
    {
        var saatler = await db.CalismaSaatleri.ToListAsync();
        return saatler.OrderBy(s => Helpers.Gosterim.GunSirasi(s.Gun)).ToList();
    }

    /// <summary>
    /// Haftalık çalışma saatlerini kaydeder. Hatalıysa hiçbir şey kaydetmez ve hataları döndürür.
    /// Başarılıysa, yeni saatlerin DIŞINDA kalan gelecekteki aktif randevu sayısını döndürür
    /// (bu randevular silinmez; yönetici uyarılır ve gerekirse hasta sahipleriyle görüşür).
    /// </summary>
    public async Task<(List<string> Hatalar, int DisaKalanRandevu)> CalismaSaatleriniGuncelleAsync(List<CalismaSaati> yeni)
    {
        var hatalar = new List<string>();
        foreach (var s in yeni.Where(s => !s.KapaliMi))
            if (s.KapanisSaati <= s.AcilisSaati)
                hatalar.Add($"{Helpers.Gosterim.GunAdi(s.Gun)}: kapanış saati açılış saatinden sonra olmalıdır.");
        if (yeni.Select(s => s.Gun).Distinct().Count() != 7)
            hatalar.Add("Haftanın her günü için tek bir kayıt olmalıdır.");
        if (yeni.All(s => s.KapaliMi))
            hatalar.Add("Klinik haftanın her günü kapalı olamaz.");
        if (hatalar.Count > 0) return (hatalar, 0);

        var mevcut = await db.CalismaSaatleri.ToListAsync();
        foreach (var s in yeni)
        {
            var kayit = mevcut.FirstOrDefault(m => m.Gun == s.Gun);
            if (kayit is null) { kayit = new CalismaSaati { Gun = s.Gun }; db.CalismaSaatleri.Add(kayit); }
            kayit.KapaliMi = s.KapaliMi;
            kayit.AcilisSaati = s.AcilisSaati;
            kayit.KapanisSaati = s.KapanisSaati;
        }
        await db.SaveChangesAsync();

        // Yeni saatlerin dışında kalan gelecekteki aktif randevular
        var simdi = DateTime.Now;
        var gelecek = await db.Randevular
            .Where(r => r.BaslangicZamani > simdi && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi))
            .ToListAsync();
        var disaKalan = gelecek.Count(r =>
        {
            var gun = yeni.First(s => s.Gun == r.BaslangicZamani.DayOfWeek);
            var bas = TimeOnly.FromDateTime(r.BaslangicZamani);
            var bit = TimeOnly.FromDateTime(r.BitisZamani);
            return gun.KapaliMi || bas < gun.AcilisSaati || bit > gun.KapanisSaati || r.BitisZamani.Date != r.BaslangicZamani.Date;
        });
        return (hatalar, disaKalan);
    }

    // ======================= Yönetim paneli =======================

    /// <summary>Admin paneli özet sayıları.</summary>
    public async Task<YonetimOzeti> YonetimOzetiAsync()
    {
        var bugun = DateTime.Today;
        var yarin = bugun.AddDays(1);
        var simdi = DateTime.Now;
        var ayBasi = new DateOnly(bugun.Year, bugun.Month, 1);

        var uyeRolId = await db.Roles.Where(r => r.Name == Roller.Uye).Select(r => r.Id).FirstOrDefaultAsync();
        var buAy = await HizmetRaporuAsync(ayBasi, ayBasi.AddMonths(1).AddDays(-1));

        return new YonetimOzeti(
            UyeSayisi: await db.UserRoles.CountAsync(ur => ur.RoleId == uyeRolId),
            HayvanSayisi: await db.EvcilHayvanlar.CountAsync(),
            VeterinerSayisi: await db.Veterinerler.CountAsync(),
            HizmetSayisi: await db.Hizmetler.CountAsync(),
            BugunkuRandevu: await db.Randevular.CountAsync(r => r.BaslangicZamani >= bugun && r.BaslangicZamani < yarin
                                                               && (r.Durum == RandevuDurumu.Onaylandi || r.Durum == RandevuDurumu.Tamamlandi || r.Durum == RandevuDurumu.Bekliyor)),
            OnayBekleyen: await db.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor && r.BaslangicZamani > simdi),
            NotBekleyen: await db.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Onaylandi && r.BaslangicZamani <= simdi),
            BuAyGelir: buAy.Sum(s => s.Gelir),
            BuAyBeklenenGelir: buAy.Sum(s => s.BeklenenGelir),
            BuAyHizmetler: buAy.Where(s => s.RandevuSayisi > 0 || s.IptalVeRedSayisi > 0).ToList());
    }

    /// <summary>Tüm kullanıcılar; rolleri, hayvan ve randevu sayılarıyla (yalnızca Admin ekranı için).</summary>
    public async Task<List<KullaniciOzeti>> KullanicilariListeleAsync(string? arama = null)
    {
        var sorgu = db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(arama))
        {
            var a = arama.Trim().ToLower();
            sorgu = sorgu.Where(u => u.AdSoyad.ToLower().Contains(a) || u.Email!.ToLower().Contains(a));
        }

        var kullanicilar = await sorgu
            .Select(u => new
            {
                u.Id, u.AdSoyad, u.Email,
                Roller = db.UserRoles.Where(ur => ur.UserId == u.Id)
                    .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name!).ToList(),
                HayvanSayisi = db.EvcilHayvanlar.Count(h => h.SahipId == u.Id),
                RandevuSayisi = db.Randevular.Count(r => r.EvcilHayvan!.SahipId == u.Id),
            })
            .OrderBy(u => u.AdSoyad)
            .ToListAsync();

        return kullanicilar.Select(u => new KullaniciOzeti(u.Id, u.AdSoyad, u.Email ?? "", u.Roller, u.HayvanSayisi, u.RandevuSayisi)).ToList();
    }

    /// <summary>
    /// Tarih aralığındaki randevuları hizmete göre gruplar; randevu sayısı ve geliri hesaplar.
    /// Filtreleme veritabanında yapılır; toplama bellekte yapılır, çünkü SQLite decimal toplamayı desteklemez.
    /// </summary>
    public async Task<List<HizmetRaporSatiri>> HizmetRaporuAsync(DateOnly? baslangic = null, DateOnly? bitis = null)
    {
        var sorgu = db.Randevular.AsQueryable();
        if (baslangic is not null)
        {
            var bas = baslangic.Value.ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.BaslangicZamani >= bas);
        }
        if (bitis is not null)
        {
            var bit = bitis.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.BaslangicZamani < bit);
        }

        var randevular = await sorgu.Select(r => new { r.HizmetId, r.Durum, r.Ucret }).ToListAsync();
        var hizmetler = await db.Hizmetler.Select(h => new { h.Id, h.Ad }).ToListAsync();

        return hizmetler
            .GroupJoin(randevular, h => h.Id, r => r.HizmetId, (h, rs) => new HizmetRaporSatiri(
                h.Id,
                h.Ad,
                RandevuSayisi: rs.Count(r => r.Durum is RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi or RandevuDurumu.Tamamlandi),
                TamamlananSayisi: rs.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                IptalVeRedSayisi: rs.Count(r => r.Durum is RandevuDurumu.IptalEdildi or RandevuDurumu.Reddedildi),
                Gelir: rs.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Sum(r => r.Ucret),
                BeklenenGelir: rs.Where(r => r.Durum is RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi).Sum(r => r.Ucret)))
            .OrderByDescending(s => s.Gelir)
            .ThenByDescending(s => s.RandevuSayisi)
            .ThenBy(s => s.HizmetAdi)
            .ToList();
    }
}
