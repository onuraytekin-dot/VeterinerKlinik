using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers;

/// <summary>
/// Klinik hizmetleri (muayene, aşı, kısırlaştırma...) için CRUD işlemleri.
/// Listeyi herkes görebilir; ekleme/düzenleme/silme yalnızca Admin'e açıktır.
/// </summary>
[Authorize(Roles = Roller.Admin)]
public class HizmetlerController(ApplicationDbContext db, RandevuServisi randevuServisi) : Controller
{
    /// <summary>Hizmet detayında gösterilen "en yakın boş saatler": hekim başına ilk uygun gün ve o günün ilk saatleri.</summary>
    public record EnYakinUygunluk(int VeterinerId, string AdSoyad, DateOnly Tarih, List<TimeOnly> Saatler);
    // GET: /Hizmetler
    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        var hizmetler = await db.Hizmetler
            .Include(h => h.Veterinerler)
            .OrderBy(h => h.Ad)
            .ToListAsync();
        return View(hizmetler);
    }

    // GET: /Hizmetler/Detay/5
    [AllowAnonymous]
    public async Task<IActionResult> Detay(int id)
    {
        var hizmet = await db.Hizmetler
            .Include(h => h.Veterinerler).ThenInclude(v => v.Uzmanliklar)
            .Include(h => h.Veterinerler).ThenInclude(v => v.Musaitlikler)
            .FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null) return NotFound();

        // Önümüzdeki 14 gün içinde her hekimin ilk boş günü ve o günün ilk 6 saati.
        // Uygunluk, randevu ekranı / API / MCP ile aynı servis fonksiyonuyla hesaplanır.
        var enYakin = new List<EnYakinUygunluk>();
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        for (var gun = 0; gun < 14 && enYakin.Count < hizmet.Veterinerler.Count; gun++)
        {
            var tarih = bugun.AddDays(gun);
            foreach (var h in await randevuServisi.UygunSaatlerAsync(id, tarih))
                if (h.Saatler.Count > 0 && enYakin.All(x => x.VeterinerId != h.VeterinerId))
                    enYakin.Add(new EnYakinUygunluk(h.VeterinerId, h.AdSoyad, tarih, h.Saatler.Take(6).ToList()));
        }
        ViewBag.EnYakin = enYakin.OrderBy(x => x.Tarih).ThenBy(x => x.Saatler[0]).ToList();
        ViewBag.DigerHizmetler = await db.Hizmetler.Where(h => h.Id != id).OrderBy(h => h.Ad).ToListAsync();
        return View(hizmet);
    }

    // GET: /Hizmetler/Ekle
    public IActionResult Ekle() => View(new Hizmet { SureDakika = 30 });

    // POST: /Hizmetler/Ekle
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(
        [Bind(nameof(Hizmet.Ad), nameof(Hizmet.Aciklama), nameof(Hizmet.SureDakika), nameof(Hizmet.Ucret))] Hizmet hizmet)
    {
        // [Bind] sadece formdaki alanların modele aktarılmasına izin verir (aşırı gönderim saldırısına karşı)
        if (await db.Hizmetler.AnyAsync(h => h.Ad == hizmet.Ad))
            ModelState.AddModelError(nameof(Hizmet.Ad), "Bu adla bir hizmet zaten var.");

        if (!ModelState.IsValid) return View(hizmet);

        db.Hizmetler.Add(hizmet);
        await db.SaveChangesAsync();
        TempData["Basari"] = $"\"{hizmet.Ad}\" hizmeti eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Hizmetler/Duzenle/5
    public async Task<IActionResult> Duzenle(int id)
    {
        var hizmet = await db.Hizmetler.FindAsync(id);
        if (hizmet is null) return NotFound();
        return View(hizmet);
    }

    // POST: /Hizmetler/Duzenle/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id,
        [Bind(nameof(Hizmet.Id), nameof(Hizmet.Ad), nameof(Hizmet.Aciklama), nameof(Hizmet.SureDakika), nameof(Hizmet.Ucret))] Hizmet form)
    {
        if (id != form.Id) return BadRequest();

        var hizmet = await db.Hizmetler.FindAsync(id);
        if (hizmet is null) return NotFound();

        if (await db.Hizmetler.AnyAsync(h => h.Ad == form.Ad && h.Id != id))
            ModelState.AddModelError(nameof(Hizmet.Ad), "Bu adla bir hizmet zaten var.");

        if (!ModelState.IsValid) return View(form);

        hizmet.Ad = form.Ad;
        hizmet.Aciklama = form.Aciklama;
        hizmet.SureDakika = form.SureDakika;
        hizmet.Ucret = form.Ucret;
        await db.SaveChangesAsync();

        TempData["Basari"] = $"\"{hizmet.Ad}\" hizmeti güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Hizmetler/Sil/5  (onay sayfası)
    public async Task<IActionResult> Sil(int id)
    {
        var hizmet = await db.Hizmetler.FindAsync(id);
        if (hizmet is null) return NotFound();
        ViewBag.RandevuSayisi = await db.Randevular.CountAsync(r => r.HizmetId == id);
        return View(hizmet);
    }

    // POST: /Hizmetler/Sil/5
    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var hizmet = await db.Hizmetler.FindAsync(id);
        if (hizmet is null) return NotFound();

        // Randevusu olan hizmet silinemez: geçmiş randevular ve ciro raporu bozulur
        if (await db.Randevular.AnyAsync(r => r.HizmetId == id))
        {
            TempData["Hata"] = $"\"{hizmet.Ad}\" hizmetine ait randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        db.Hizmetler.Remove(hizmet);
        await db.SaveChangesAsync();
        TempData["Basari"] = $"\"{hizmet.Ad}\" hizmeti silindi.";
        return RedirectToAction(nameof(Index));
    }
}
