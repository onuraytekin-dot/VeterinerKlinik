using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Services;

/// <summary>Bir hekimin belirli bir gündeki boş başlangıç saatleri.</summary>
public record HekimUygunlugu(int VeterinerId, string AdSoyad, List<TimeOnly> Saatler);

/// <summary>Randevu listesi filtreleri. Boş bırakılan filtre uygulanmaz.</summary>
public record RandevuFiltresi(
    RandevuDurumu? Durum = null,
    DateOnly? Baslangic = null,
    DateOnly? Bitis = null,
    int? VeterinerId = null,
    int? EvcilHayvanId = null);

/// <summary>Veteriner (ve Admin) paneli için gruplanmış randevular.</summary>
public record VeterinerPaneli(
    List<Randevu> Bugun,
    List<Randevu> OnayBekleyen,
    List<Randevu> Yaklasan,
    List<Randevu> NotBekleyen,
    List<Randevu> SonTamamlanan);

/// <summary>Randevu oluşturma/güncelleme sonucu: başarılıysa Randevu dolu, değilse Hata nedeni yazar.</summary>
public record RandevuSonucu(Randevu? Randevu, string? Hata)
{
    public bool Basarili => Hata is null;
    public static RandevuSonucu Basari(Randevu r) => new(r, null);
    public static RandevuSonucu Hatali(string mesaj) => new(null, mesaj);
}

/// <summary>
/// Randevu iş kuralları TEK YERDE burada. MVC sayfaları, REST API ve MCP aracı (randevu_olustur)
/// hep bu servisi çağırır; çakışma kontrolü başka hiçbir yerde tekrar yazılmaz.
///
/// Bir randevu şu koşulların hepsi sağlanırsa alınabilir:
///  1) Tarih geçmişte değil,
///  2) Klinik o gün açık ve randevu çalışma saatleri içinde,
///  3) Hekim bu hizmeti veriyor,
///  4) Randevu (başlangıç + hizmet süresi) hekimin müsaitlik aralıklarından birinin içinde,
///  5) Hekimin o saatte aktif (Bekliyor/Onaylandı/Tamamlandı) başka randevusu yok,
///  6) Aynı hayvanın o saatte başka randevusu yok.
/// </summary>
public class RandevuServisi(ApplicationDbContext db)
{
    /// <summary>Uygun saatler listelenirken kullanılan aralık (dakika).</summary>
    public const int SlotDakika = 15;

    /// <summary>Reddedilen ve iptal edilen randevular hekimin takvimini meşgul etmez.</summary>
    private static readonly RandevuDurumu[] AktifDurumlar =
        [RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi, RandevuDurumu.Tamamlandi];

    // ======================= Okuma / listeleme =======================

    /// <summary>Giriş yapan kullanıcı veteriner ise bağlı olduğu Veteriner kaydının Id'si.</summary>
    public async Task<int?> VeterinerIdAsync(IstekSahibi kim) =>
        kim.VeterinerMi
            ? await db.Veterinerler.Where(v => v.KullaniciId == kim.KullaniciId).Select(v => (int?)v.Id).FirstOrDefaultAsync()
            : null;

    /// <summary>
    /// Kullanıcının görebileceği randevular: Admin hepsini, Veteriner kendi randevularını,
    /// Üye kendi hayvanlarının randevularını görür.
    /// </summary>
    private async Task<IQueryable<Randevu>> GorunurRandevularAsync(IstekSahibi kim)
    {
        var sorgu = db.Randevular.AsQueryable();
        if (kim.AdminMi) return sorgu;

        if (kim.VeterinerMi)
        {
            var vetId = await VeterinerIdAsync(kim);
            return sorgu.Where(r => r.VeterinerId == vetId);
        }
        return sorgu.Where(r => r.EvcilHayvan!.SahipId == kim.KullaniciId);
    }

    public Task<List<Randevu>> ListeleAsync(IstekSahibi kim, RandevuDurumu? durum = null) =>
        ListeleAsync(kim, new RandevuFiltresi(Durum: durum));

    /// <summary>
    /// Kullanıcının görebileceği randevuları filtreleyerek listeler (MVC listesi ve REST API ortak kullanır).
    /// Filtreler LINQ ile sorguya eklenir; SQL'e çevrilip veritabanında çalışır.
    /// </summary>
    public async Task<List<Randevu>> ListeleAsync(IstekSahibi kim, RandevuFiltresi filtre)
    {
        var sorgu = (await GorunurRandevularAsync(kim))
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .Include(r => r.Veteriner)
            .Include(r => r.Hizmet)
            .AsQueryable();

        if (filtre.Durum is not null)
            sorgu = sorgu.Where(r => r.Durum == filtre.Durum);
        if (filtre.Baslangic is not null)
        {
            var bas = filtre.Baslangic.Value.ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.BaslangicZamani >= bas);
        }
        if (filtre.Bitis is not null)
        {
            var bit = filtre.Bitis.Value.AddDays(1).ToDateTime(TimeOnly.MinValue); // bitiş günü dahil
            sorgu = sorgu.Where(r => r.BaslangicZamani < bit);
        }
        if (filtre.VeterinerId is not null)
            sorgu = sorgu.Where(r => r.VeterinerId == filtre.VeterinerId);
        if (filtre.EvcilHayvanId is not null)
            sorgu = sorgu.Where(r => r.EvcilHayvanId == filtre.EvcilHayvanId);

        return await sorgu.OrderByDescending(r => r.BaslangicZamani).ToListAsync();
    }

    public async Task<Randevu?> GetirAsync(int id, IstekSahibi kim) =>
        await (await GorunurRandevularAsync(kim))
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .Include(r => r.Veteriner)
            .Include(r => r.Hizmet)
            .FirstOrDefaultAsync(r => r.Id == id);

    // ======================= Uygun saatler =======================

    /// <summary>
    /// Seçilen gün ve hizmet için boş olan hekim/saatleri listeler.
    /// (MCP aracı uygun_saatler(hizmetId, tarih) ve randevu formu bunu kullanır.)
    /// </summary>
    public async Task<List<HekimUygunlugu>> UygunSaatlerAsync(int hizmetId, DateOnly tarih, int? veterinerId = null)
    {
        var hizmet = await db.Hizmetler.FindAsync(hizmetId);
        if (hizmet is null) return [];

        var klinik = await db.CalismaSaatleri.FirstOrDefaultAsync(c => c.Gun == tarih.DayOfWeek);
        if (klinik is null || klinik.KapaliMi) return [];

        // Bu hizmeti veren ve o gün müsaitliği olan hekimler
        var hekimler = await db.Veterinerler
            .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId))
            .Where(v => veterinerId == null || v.Id == veterinerId)
            .Include(v => v.Musaitlikler.Where(m => m.Gun == tarih.DayOfWeek))
            .OrderBy(v => v.AdSoyad)
            .ToListAsync();

        var gunRandevulari = await GunRandevulariAsync(hekimler.Select(h => h.Id), tarih);
        var simdi = DateTime.Now;
        var sonuc = new List<HekimUygunlugu>();

        foreach (var hekim in hekimler)
        {
            var saatler = new List<TimeOnly>();
            foreach (var aralik in hekim.Musaitlikler.OrderBy(m => m.BaslangicSaati))
            {
                // Müsaitlik ile kliniğin çalışma saatlerinin kesişimi
                var bas = Max(aralik.BaslangicSaati, klinik.AcilisSaati);
                var bit = Min(aralik.BitisSaati, klinik.KapanisSaati);

                // Dakika cinsinden ilerliyoruz: örn. 09:00, 09:15, 09:30 ... (hizmet süresi bitişe sığdığı sürece)
                var basDk = (int)bas.ToTimeSpan().TotalMinutes;
                var bitDk = (int)bit.ToTimeSpan().TotalMinutes;
                for (var dk = basDk; dk + hizmet.SureDakika <= bitDk; dk += SlotDakika)
                {
                    var baslangic = tarih.ToDateTime(TimeOnly.MinValue).AddMinutes(dk);
                    if (baslangic <= simdi) continue;

                    var bitis = baslangic.AddMinutes(hizmet.SureDakika);
                    var dolu = gunRandevulari.Any(r => r.VeterinerId == hekim.Id && Cakisir(baslangic, bitis, r));
                    if (!dolu) saatler.Add(TimeOnly.FromDateTime(baslangic));
                }
            }
            if (saatler.Count > 0) sonuc.Add(new HekimUygunlugu(hekim.Id, hekim.AdSoyad, saatler));
        }
        return sonuc;
    }

    // ======================= Kural kontrolü =======================

    /// <summary>
    /// Randevu alınabilir mi? Alınamıyorsa kullanıcıya gösterilecek NEDENİ döner, alınabiliyorsa null.
    /// haricRandevuId: düzenlenen randevunun kendisiyle çakışmasın diye hariç tutulur.
    /// </summary>
    public async Task<string?> UygunlukHatasiAsync(
        int veterinerId, int hizmetId, int evcilHayvanId, DateTime baslangic, int? haricRandevuId = null)
    {
        var hizmet = await db.Hizmetler.FindAsync(hizmetId);
        if (hizmet is null) return "Hizmet bulunamadı.";

        var hekim = await db.Veterinerler
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler)
            .FirstOrDefaultAsync(v => v.Id == veterinerId);
        if (hekim is null) return "Veteriner bulunamadı.";

        var bitis = baslangic.AddMinutes(hizmet.SureDakika);
        var gun = DateOnly.FromDateTime(baslangic);
        var bas = TimeOnly.FromDateTime(baslangic);
        var bit = TimeOnly.FromDateTime(bitis);
        var gunAdi = Helpers.Gosterim.GunAdi(baslangic.DayOfWeek);

        // 1) Geçmiş tarih
        if (baslangic <= DateTime.Now)
            return "Geçmiş bir tarih veya saate randevu alınamaz.";

        // Randevu gece yarısını geçemez (yoksa bitiş saati "küçük" görünür ve saat kontrolleri yanılır)
        if (DateOnly.FromDateTime(bitis) != gun)
            return "Randevu aynı gün içinde bitmelidir.";

        // 2) Klinik çalışma saatleri
        var klinik = await db.CalismaSaatleri.FirstOrDefaultAsync(c => c.Gun == baslangic.DayOfWeek);
        if (klinik is null || klinik.KapaliMi)
            return $"Klinik {gunAdi} günleri kapalıdır.";
        if (bas < klinik.AcilisSaati || bit > klinik.KapanisSaati)
            return $"Klinik {gunAdi} günü {klinik.AcilisSaati:HH\\:mm}-{klinik.KapanisSaati:HH\\:mm} arası açıktır. " +
                   $"Seçtiğiniz randevu ({bas:HH\\:mm}-{bit:HH\\:mm}) bu aralığın dışında kalıyor.";

        // 3) Hekim bu hizmeti veriyor mu?
        if (hekim.Hizmetler.All(h => h.Id != hizmetId))
            return $"{hekim.AdSoyad} \"{hizmet.Ad}\" hizmetini vermemektedir.";

        // 4) Hekimin müsaitliği: randevunun TAMAMI bir müsaitlik aralığının içinde olmalı
        var gunAraliklari = hekim.Musaitlikler.Where(m => m.Gun == baslangic.DayOfWeek).OrderBy(m => m.BaslangicSaati).ToList();
        if (gunAraliklari.Count == 0)
            return $"{hekim.AdSoyad} {gunAdi} günleri çalışmamaktadır.";
        if (!gunAraliklari.Any(m => bas >= m.BaslangicSaati && bit <= m.BitisSaati))
        {
            var araliklar = string.Join(", ", gunAraliklari.Select(m => $"{m.BaslangicSaati:HH\\:mm}-{m.BitisSaati:HH\\:mm}"));
            return $"{hekim.AdSoyad} {gunAdi} günü yalnızca {araliklar} saatlerinde müsaittir. " +
                   $"\"{hizmet.Ad}\" {hizmet.SureDakika} dakika sürdüğü için {bas:HH\\:mm}-{bit:HH\\:mm} aralığı uygun değil.";
        }

        // 5) Hekimin başka randevusuyla çakışma (hizmet süresi hesaba katılarak)
        var gunRandevulari = await GunRandevulariAsync([veterinerId], gun, haricRandevuId);
        var hekimCakisma = gunRandevulari.FirstOrDefault(r => Cakisir(baslangic, bitis, r));
        if (hekimCakisma is not null)
            return $"{hekim.AdSoyad} {hekimCakisma.BaslangicZamani:HH\\:mm}-{hekimCakisma.BitisZamani:HH\\:mm} arasında " +
                   $"başka bir randevudadır. Seçtiğiniz {bas:HH\\:mm}-{bit:HH\\:mm} aralığı bununla çakışıyor.";

        // 6) Aynı hayvanın başka randevusuyla çakışma
        var gunBasi = gun.ToDateTime(TimeOnly.MinValue);
        var hayvanRandevulari = await db.Randevular
            .Where(r => r.EvcilHayvanId == evcilHayvanId && AktifDurumlar.Contains(r.Durum))
            .Where(r => r.BaslangicZamani >= gunBasi && r.BaslangicZamani < gunBasi.AddDays(1))
            .Where(r => haricRandevuId == null || r.Id != haricRandevuId)
            .ToListAsync();
        var hayvanCakisma = hayvanRandevulari.FirstOrDefault(r => Cakisir(baslangic, bitis, r));
        if (hayvanCakisma is not null)
            return $"Bu evcil hayvanın {hayvanCakisma.BaslangicZamani:HH\\:mm} saatinde zaten bir randevusu var.";

        return null;
    }

    // ======================= Yazma işlemleri =======================

    /// <summary>
    /// "Bekliyor" durumunda yeni randevu oluşturur. Kural ihlali varsa nedenini döner.
    /// (MCP aracı randevu_olustur da bunu çağırır.)
    /// </summary>
    public async Task<RandevuSonucu> OlusturAsync(
        IstekSahibi kim, int evcilHayvanId, int hizmetId, int veterinerId, DateTime baslangic, string? sahipNotu)
    {
        // Üye yalnızca kendi hayvanına randevu alabilir (Admin herkes adına alabilir)
        var hayvan = await db.EvcilHayvanlar.FindAsync(evcilHayvanId);
        if (hayvan is null || (!kim.AdminMi && hayvan.SahipId != kim.KullaniciId))
            return RandevuSonucu.Hatali("Evcil hayvan bulunamadı.");

        baslangic = SaniyeleriSifirla(baslangic);
        var hata = await UygunlukHatasiAsync(veterinerId, hizmetId, evcilHayvanId, baslangic);
        if (hata is not null) return RandevuSonucu.Hatali(hata);

        var hizmet = (await db.Hizmetler.FindAsync(hizmetId))!;
        var randevu = new Randevu
        {
            EvcilHayvanId = evcilHayvanId,
            VeterinerId = veterinerId,
            HizmetId = hizmetId,
            BaslangicZamani = baslangic,
            SureDakika = hizmet.SureDakika, // o anki süre ve ücret randevuya kopyalanır
            Ucret = hizmet.Ucret,
            Durum = RandevuDurumu.Bekliyor,
            SahipNotu = sahipNotu?.Trim(),
            OlusturulmaZamani = DateTime.Now,
        };
        db.Randevular.Add(randevu);
        await db.SaveChangesAsync();
        return RandevuSonucu.Basari(randevu);
    }

    /// <summary>
    /// Bekleyen randevunun hekimini, tarihini/saatini ve notunu değiştirir.
    /// Onaylanmış veya kapanmış randevular değiştirilemez (önce iptal edilip yenisi alınmalı).
    /// </summary>
    public async Task<RandevuSonucu> GuncelleAsync(
        int id, IstekSahibi kim, int veterinerId, DateTime baslangic, string? sahipNotu)
    {
        var randevu = await GetirAsync(id, kim);
        if (randevu is null || !SahipVeyaAdminMi(randevu, kim))
            return RandevuSonucu.Hatali("Randevu bulunamadı.");
        if (randevu.Durum != RandevuDurumu.Bekliyor)
            return RandevuSonucu.Hatali("Yalnızca onay bekleyen randevular değiştirilebilir.");

        baslangic = SaniyeleriSifirla(baslangic);
        var hata = await UygunlukHatasiAsync(veterinerId, randevu.HizmetId, randevu.EvcilHayvanId, baslangic, haricRandevuId: id);
        if (hata is not null) return RandevuSonucu.Hatali(hata);

        randevu.VeterinerId = veterinerId;
        randevu.BaslangicZamani = baslangic;
        randevu.SahipNotu = sahipNotu?.Trim();
        await db.SaveChangesAsync();
        return RandevuSonucu.Basari(randevu);
    }

    /// <summary>Hayvan sahibi (veya Admin) gelecekteki bekleyen/onaylı randevusunu iptal eder.</summary>
    public async Task<RandevuSonucu> IptalEtAsync(int id, IstekSahibi kim)
    {
        var randevu = await GetirAsync(id, kim);
        if (randevu is null || !SahipVeyaAdminMi(randevu, kim))
            return RandevuSonucu.Hatali("Randevu bulunamadı.");
        if (!IptalEdilebilirMi(randevu))
            return RandevuSonucu.Hatali("Yalnızca gelecekteki bekleyen veya onaylı randevular iptal edilebilir.");

        randevu.Durum = RandevuDurumu.IptalEdildi;
        await db.SaveChangesAsync();
        return RandevuSonucu.Basari(randevu);
    }

    // ======================= Onay / red / tamamlama =======================

    /// <summary>
    /// Randevu hakkında karar verebilir mi? Admin her randevu için, Veteriner yalnızca KENDİ randevuları için.
    /// (Üye kendi randevusunu onaylayamaz.)
    /// </summary>
    public async Task<bool> KararVerebilirMiAsync(Randevu r, IstekSahibi kim) =>
        kim.AdminMi || (kim.VeterinerMi && await VeterinerIdAsync(kim) == r.VeterinerId);

    /// <summary>Bekleyen randevuyu onaylar. Saati geçmiş randevu onaylanamaz.</summary>
    public async Task<RandevuSonucu> OnaylaAsync(int id, IstekSahibi kim)
    {
        var randevu = await GetirAsync(id, kim);
        if (randevu is null || !await KararVerebilirMiAsync(randevu, kim))
            return RandevuSonucu.Hatali("Randevu bulunamadı.");
        if (randevu.Durum != RandevuDurumu.Bekliyor)
            return RandevuSonucu.Hatali("Yalnızca \"Bekliyor\" durumundaki randevular onaylanabilir.");
        if (randevu.BaslangicZamani <= DateTime.Now)
            return RandevuSonucu.Hatali("Saati geçmiş bir randevu onaylanamaz; reddedebilirsiniz.");

        randevu.Durum = RandevuDurumu.Onaylandi;
        randevu.RedNedeni = null;
        await db.SaveChangesAsync();
        return RandevuSonucu.Basari(randevu);
    }

    /// <summary>Bekleyen randevuyu reddeder. Red nedeni hayvan sahibine gösterilir.</summary>
    public async Task<RandevuSonucu> ReddetAsync(int id, IstekSahibi kim, string? neden)
    {
        var randevu = await GetirAsync(id, kim);
        if (randevu is null || !await KararVerebilirMiAsync(randevu, kim))
            return RandevuSonucu.Hatali("Randevu bulunamadı.");
        if (randevu.Durum != RandevuDurumu.Bekliyor)
            return RandevuSonucu.Hatali("Yalnızca \"Bekliyor\" durumundaki randevular reddedilebilir.");

        randevu.Durum = RandevuDurumu.Reddedildi;
        randevu.RedNedeni = string.IsNullOrWhiteSpace(neden) ? null : neden.Trim();
        await db.SaveChangesAsync();
        return RandevuSonucu.Basari(randevu);
    }

    /// <summary>
    /// Onaylı randevuyu muayene notuyla tamamlar. Randevu saati gelmeden tamamlanamaz.
    /// Tamamlanmış randevunun notu sonradan güncellenebilir.
    /// </summary>
    public async Task<RandevuSonucu> TamamlaAsync(int id, IstekSahibi kim, string? muayeneNotu)
    {
        var randevu = await GetirAsync(id, kim);
        if (randevu is null || !await KararVerebilirMiAsync(randevu, kim))
            return RandevuSonucu.Hatali("Randevu bulunamadı.");
        if (string.IsNullOrWhiteSpace(muayeneNotu))
            return RandevuSonucu.Hatali("Muayene notu boş olamaz.");
        if (muayeneNotu.Length > 2000)
            return RandevuSonucu.Hatali("Muayene notu en fazla 2000 karakter olabilir.");

        if (randevu.Durum == RandevuDurumu.Onaylandi)
        {
            if (randevu.BaslangicZamani > DateTime.Now)
                return RandevuSonucu.Hatali("Randevu saati gelmeden muayene tamamlanamaz.");
            randevu.Durum = RandevuDurumu.Tamamlandi;
        }
        else if (randevu.Durum != RandevuDurumu.Tamamlandi)
        {
            return RandevuSonucu.Hatali("Yalnızca onaylanmış veya tamamlanmış randevulara muayene notu girilebilir.");
        }

        randevu.MuayeneNotu = muayeneNotu.Trim();
        await db.SaveChangesAsync();
        return RandevuSonucu.Basari(randevu);
    }

    /// <summary>Veteriner paneli için: bugünkü, bekleyen, yaklaşan ve not bekleyen randevular.</summary>
    public async Task<VeterinerPaneli> PanelAsync(IstekSahibi kim)
    {
        var tumu = await ListeleAsync(kim);
        var simdi = DateTime.Now;
        var bugun = DateTime.Today;
        return new VeterinerPaneli(
            Bugun: tumu.Where(r => r.BaslangicZamani.Date == bugun && r.Durum is RandevuDurumu.Onaylandi or RandevuDurumu.Tamamlandi)
                       .OrderBy(r => r.BaslangicZamani).ToList(),
            OnayBekleyen: tumu.Where(r => r.Durum == RandevuDurumu.Bekliyor && r.BaslangicZamani > simdi)
                              .OrderBy(r => r.BaslangicZamani).ToList(),
            Yaklasan: tumu.Where(r => r.Durum == RandevuDurumu.Onaylandi && r.BaslangicZamani.Date > bugun)
                          .OrderBy(r => r.BaslangicZamani).Take(10).ToList(),
            NotBekleyen: tumu.Where(r => r.Durum == RandevuDurumu.Onaylandi && r.BaslangicZamani <= simdi)
                             .OrderBy(r => r.BaslangicZamani).ToList(),
            SonTamamlanan: tumu.Where(r => r.Durum == RandevuDurumu.Tamamlandi)
                               .OrderByDescending(r => r.BaslangicZamani).Take(5).ToList());
    }

    /// <summary>Randevu kaydını tamamen siler. Yalnızca Admin.</summary>
    public async Task<bool> SilAsync(int id, IstekSahibi kim)
    {
        if (!kim.AdminMi) return false;
        var randevu = await db.Randevular.FindAsync(id);
        if (randevu is null) return false;
        db.Randevular.Remove(randevu);
        await db.SaveChangesAsync();
        return true;
    }

    // ======================= Yardımcılar =======================

    public static bool SahipVeyaAdminMi(Randevu r, IstekSahibi kim) =>
        kim.AdminMi || r.EvcilHayvan?.SahipId == kim.KullaniciId;

    public static bool IptalEdilebilirMi(Randevu r) =>
        (r.Durum is RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi) && r.BaslangicZamani > DateTime.Now;

    /// <summary>İki zaman aralığı çakışır mı? (A.başlangıç &lt; B.bitiş VE A.bitiş &gt; B.başlangıç)</summary>
    private static bool Cakisir(DateTime bas, DateTime bit, Randevu r) =>
        bas < r.BitisZamani && bit > r.BaslangicZamani;

    /// <summary>Verilen hekimlerin o günkü aktif randevuları.</summary>
    private async Task<List<Randevu>> GunRandevulariAsync(IEnumerable<int> veterinerIdleri, DateOnly gun, int? haricId = null)
    {
        var idler = veterinerIdleri.ToList();
        var gunBasi = gun.ToDateTime(TimeOnly.MinValue);
        var gunSonu = gunBasi.AddDays(1);
        return await db.Randevular
            .Where(r => idler.Contains(r.VeterinerId) && AktifDurumlar.Contains(r.Durum))
            .Where(r => r.BaslangicZamani >= gunBasi && r.BaslangicZamani < gunSonu)
            .Where(r => haricId == null || r.Id != haricId)
            .ToListAsync();
    }

    private static DateTime SaniyeleriSifirla(DateTime t) => new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0);
    private static TimeOnly Max(TimeOnly a, TimeOnly b) => a > b ? a : b;
    private static TimeOnly Min(TimeOnly a, TimeOnly b) => a < b ? a : b;
}
