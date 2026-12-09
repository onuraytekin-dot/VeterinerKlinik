using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Helpers;
using VeterinerKlinik.Models;
using VeterinerKlinik.Models.ViewModels;

namespace VeterinerKlinik.Controllers;

/// <summary>
/// Veteriner hekim yönetimi: CRUD, uzmanlık/hizmet atama ve haftalık müsaitlik saatleri.
/// Hekim listesini ve detayını herkes görebilir; değişiklikleri yalnızca Admin yapar.
/// </summary>
[Authorize(Roles = Roller.Admin)]
public class VeterinerlerController(ApplicationDbContext db, UserManager<ApplicationUser> userManager) : Controller
{
    // GET: /Veterinerler
    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        var veterinerler = await db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler)
            .OrderBy(v => v.AdSoyad)
            .ToListAsync();
        return View(veterinerler);
    }

    // GET: /Veterinerler/Detay/5
    [AllowAnonymous]
    public async Task<IActionResult> Detay(int id)
    {
        var veteriner = await db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler)
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null) return NotFound();

        ViewBag.CalismaSaatleri = await db.CalismaSaatleri.ToListAsync();
        ViewBag.MusaitlikFormu = new MusaitlikFormViewModel { VeterinerId = id };
        return View(veteriner);
    }

    // GET: /Veterinerler/Ekle
    public async Task<IActionResult> Ekle()
    {
        var model = new VeterinerFormViewModel { Unvan = "Veteriner Hekim" };
        await SecenekleriDoldurAsync(model);
        return View(model);
    }

    // POST: /Veterinerler/Ekle
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(VeterinerFormViewModel model)
    {
        await HesapBilgileriniDogrulaAsync(model);
        if (!ModelState.IsValid)
        {
            await SecenekleriDoldurAsync(model);
            return View(model);
        }

        var veteriner = new Veteriner
        {
            AdSoyad = model.AdSoyad,
            Unvan = model.Unvan,
            Telefon = model.Telefon,
        };
        await SecimleriUygulaAsync(veteriner, model);

        // İstenirse hekim için Veteriner rolünde giriş hesabı açılır
        if (!string.IsNullOrWhiteSpace(model.HesapEmail))
        {
            var hesap = await HesapOlusturAsync(model.HesapEmail, model.HesapSifre!, model.AdSoyad);
            if (hesap is null)
            {
                await SecenekleriDoldurAsync(model);
                return View(model);
            }
            veteriner.KullaniciId = hesap.Id;
        }

        db.Veterinerler.Add(veteriner);
        await db.SaveChangesAsync();
        TempData["Basari"] = $"{veteriner.AdSoyad} eklendi. Şimdi müsaitlik saatlerini tanımlayabilirsiniz.";
        return RedirectToAction(nameof(Detay), new { id = veteriner.Id });
    }

    // GET: /Veterinerler/Duzenle/5
    public async Task<IActionResult> Duzenle(int id)
    {
        var veteriner = await db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null) return NotFound();

        var model = new VeterinerFormViewModel
        {
            Id = veteriner.Id,
            AdSoyad = veteriner.AdSoyad,
            Unvan = veteriner.Unvan,
            Telefon = veteriner.Telefon,
            SeciliUzmanlikIdleri = veteriner.Uzmanliklar.Select(u => u.Id).ToList(),
            SeciliHizmetIdleri = veteriner.Hizmetler.Select(h => h.Id).ToList(),
            MevcutHesapEmail = veteriner.Kullanici?.Email,
        };
        await SecenekleriDoldurAsync(model);
        return View(model);
    }

    // POST: /Veterinerler/Duzenle/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, VeterinerFormViewModel model)
    {
        if (id != model.Id) return BadRequest();

        var veteriner = await db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null) return NotFound();

        model.MevcutHesapEmail = veteriner.Kullanici?.Email;
        // Hesabı zaten varsa yeni hesap alanları dikkate alınmaz
        if (veteriner.KullaniciId is null) await HesapBilgileriniDogrulaAsync(model);

        if (!ModelState.IsValid)
        {
            await SecenekleriDoldurAsync(model);
            return View(model);
        }

        veteriner.AdSoyad = model.AdSoyad;
        veteriner.Unvan = model.Unvan;
        veteriner.Telefon = model.Telefon;
        await SecimleriUygulaAsync(veteriner, model);

        if (veteriner.KullaniciId is null && !string.IsNullOrWhiteSpace(model.HesapEmail))
        {
            var hesap = await HesapOlusturAsync(model.HesapEmail, model.HesapSifre!, model.AdSoyad);
            if (hesap is null)
            {
                await SecenekleriDoldurAsync(model);
                return View(model);
            }
            veteriner.KullaniciId = hesap.Id;
        }

        await db.SaveChangesAsync();
        TempData["Basari"] = $"{veteriner.AdSoyad} güncellendi.";
        return RedirectToAction(nameof(Detay), new { id });
    }

    // GET: /Veterinerler/Sil/5
    public async Task<IActionResult> Sil(int id)
    {
        var veteriner = await db.Veterinerler.Include(v => v.Uzmanliklar).FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null) return NotFound();
        ViewBag.RandevuSayisi = await db.Randevular.CountAsync(r => r.VeterinerId == id);
        return View(veteriner);
    }

    // POST: /Veterinerler/Sil/5
    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var veteriner = await db.Veterinerler.Include(v => v.Kullanici).FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null) return NotFound();

        if (await db.Randevular.AnyAsync(r => r.VeterinerId == id))
        {
            TempData["Hata"] = $"{veteriner.AdSoyad} hekimine ait randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        // Giriş hesabı silinmez ama Veteriner rolü geri alınır (artık hekim ekranlarına giremez)
        if (veteriner.Kullanici is not null)
            await userManager.RemoveFromRoleAsync(veteriner.Kullanici, Roller.Veteriner);

        db.Veterinerler.Remove(veteriner); // Müsaitlikleri de (Cascade) silinir
        await db.SaveChangesAsync();
        TempData["Basari"] = $"{veteriner.AdSoyad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Veterinerler/MusaitlikEkle
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikEkle(MusaitlikFormViewModel form)
    {
        var veteriner = await db.Veterinerler
            .Include(v => v.Musaitlikler)
            .FirstOrDefaultAsync(v => v.Id == form.VeterinerId);
        if (veteriner is null) return NotFound();

        var hata = await MusaitlikHatasiAsync(form, veteriner.Musaitlikler);
        if (hata is not null)
        {
            TempData["Hata"] = hata;
            return RedirectToAction(nameof(Detay), new { id = form.VeterinerId });
        }

        veteriner.Musaitlikler.Add(new VeterinerMusaitlik
        {
            Gun = form.Gun,
            BaslangicSaati = form.BaslangicSaati,
            BitisSaati = form.BitisSaati,
        });
        await db.SaveChangesAsync();

        TempData["Basari"] = $"{Gosterim.GunAdi(form.Gun)} {form.BaslangicSaati:HH\\:mm}-{form.BitisSaati:HH\\:mm} müsaitliği eklendi.";
        return RedirectToAction(nameof(Detay), new { id = form.VeterinerId });
    }

    // POST: /Veterinerler/MusaitlikSil/7
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikSil(int id)
    {
        var musaitlik = await db.VeterinerMusaitlikleri.FindAsync(id);
        if (musaitlik is null) return NotFound();

        db.VeterinerMusaitlikleri.Remove(musaitlik);
        await db.SaveChangesAsync();
        TempData["Basari"] = "Müsaitlik aralığı silindi.";
        return RedirectToAction(nameof(Detay), new { id = musaitlik.VeterinerId });
    }

    // ------------------------------------------------------------------
    // Yardımcı metotlar
    // ------------------------------------------------------------------

    /// <summary>
    /// Müsaitlik kuralları: bitiş başlangıçtan sonra olmalı, klinik o gün açık olmalı,
    /// aralık kliniğin çalışma saatleri içinde kalmalı ve aynı gündeki diğer aralıklarla çakışmamalı.
    /// Sorun yoksa null döner.
    /// </summary>
    private async Task<string?> MusaitlikHatasiAsync(MusaitlikFormViewModel form, IEnumerable<VeterinerMusaitlik> mevcutlar)
    {
        if (form.BitisSaati <= form.BaslangicSaati)
            return "Bitiş saati başlangıç saatinden sonra olmalıdır.";

        var gunAdi = Gosterim.GunAdi(form.Gun);
        var klinik = await db.CalismaSaatleri.FirstOrDefaultAsync(c => c.Gun == form.Gun);
        if (klinik is null || klinik.KapaliMi)
            return $"Klinik {gunAdi} günü kapalı.";

        if (form.BaslangicSaati < klinik.AcilisSaati || form.BitisSaati > klinik.KapanisSaati)
            return $"Klinik {gunAdi} günü {klinik.AcilisSaati:HH\\:mm}-{klinik.KapanisSaati:HH\\:mm} arası açık; müsaitlik bu aralıkta olmalıdır.";

        // İki aralık çakışır <=> birinin başlangıcı diğerinin bitişinden önce VE bitişi diğerinin başlangıcından sonra
        var cakisan = mevcutlar.FirstOrDefault(m =>
            m.Gun == form.Gun && form.BaslangicSaati < m.BitisSaati && form.BitisSaati > m.BaslangicSaati);
        if (cakisan is not null)
            return $"Bu aralık mevcut {gunAdi} {cakisan.BaslangicSaati:HH\\:mm}-{cakisan.BitisSaati:HH\\:mm} aralığıyla çakışıyor.";

        return null;
    }

    /// <summary>Formda seçilen uzmanlık ve hizmetleri hekime atar (çoka-çok ilişkiyi günceller).</summary>
    private async Task SecimleriUygulaAsync(Veteriner veteriner, VeterinerFormViewModel model)
    {
        var uzmanliklar = await db.UzmanlikAlanlari.Where(u => model.SeciliUzmanlikIdleri.Contains(u.Id)).ToListAsync();
        var hizmetler = await db.Hizmetler.Where(h => model.SeciliHizmetIdleri.Contains(h.Id)).ToListAsync();

        veteriner.Uzmanliklar.Clear();
        foreach (var u in uzmanliklar) veteriner.Uzmanliklar.Add(u);

        veteriner.Hizmetler.Clear();
        foreach (var h in hizmetler) veteriner.Hizmetler.Add(h);
    }

    private async Task SecenekleriDoldurAsync(VeterinerFormViewModel model)
    {
        model.TumUzmanliklar = await db.UzmanlikAlanlari.OrderBy(u => u.Ad).ToListAsync();
        model.TumHizmetler = await db.Hizmetler.OrderBy(h => h.Ad).ToListAsync();
    }

    private async Task HesapBilgileriniDogrulaAsync(VeterinerFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.HesapEmail)) return;

        if (string.IsNullOrWhiteSpace(model.HesapSifre))
            ModelState.AddModelError(nameof(model.HesapSifre), "Hesap açmak için şifre de giriniz.");

        if (await userManager.FindByEmailAsync(model.HesapEmail) is not null)
            ModelState.AddModelError(nameof(model.HesapEmail), "Bu e-posta ile zaten bir hesap var.");
    }

    private async Task<ApplicationUser?> HesapOlusturAsync(string email, string sifre, string adSoyad)
    {
        var hesap = new ApplicationUser { UserName = email, Email = email, AdSoyad = adSoyad, EmailConfirmed = true };
        var sonuc = await userManager.CreateAsync(hesap, sifre);
        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
                ModelState.AddModelError(string.Empty, hata.Description);
            return null;
        }
        await userManager.AddToRoleAsync(hesap, Roller.Veteriner);
        return hesap;
    }
}
