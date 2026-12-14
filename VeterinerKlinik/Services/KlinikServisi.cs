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
