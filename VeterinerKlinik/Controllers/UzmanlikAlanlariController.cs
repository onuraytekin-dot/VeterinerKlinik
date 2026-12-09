using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Controllers;

/// <summary>
/// Veteriner uzmanlık alanları (Küçük Hayvan, Cerrahi, Dermatoloji...) için CRUD. Yalnızca Admin.
/// </summary>
[Authorize(Roles = Roller.Admin)]
public class UzmanlikAlanlariController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var liste = await db.UzmanlikAlanlari
            .Include(u => u.Veterinerler)
            .OrderBy(u => u.Ad)
            .ToListAsync();
        return View(liste);
    }

    public IActionResult Ekle() => View(new UzmanlikAlani());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle([Bind(nameof(UzmanlikAlani.Ad))] UzmanlikAlani uzmanlik)
    {
        if (await db.UzmanlikAlanlari.AnyAsync(u => u.Ad == uzmanlik.Ad))
            ModelState.AddModelError(nameof(UzmanlikAlani.Ad), "Bu uzmanlık alanı zaten var.");
        if (!ModelState.IsValid) return View(uzmanlik);

        db.UzmanlikAlanlari.Add(uzmanlik);
        await db.SaveChangesAsync();
        TempData["Basari"] = $"\"{uzmanlik.Ad}\" eklendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Duzenle(int id)
    {
        var uzmanlik = await db.UzmanlikAlanlari.FindAsync(id);
        return uzmanlik is null ? NotFound() : View(uzmanlik);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, [Bind(nameof(UzmanlikAlani.Id), nameof(UzmanlikAlani.Ad))] UzmanlikAlani form)
    {
        if (id != form.Id) return BadRequest();
        var uzmanlik = await db.UzmanlikAlanlari.FindAsync(id);
        if (uzmanlik is null) return NotFound();

        if (await db.UzmanlikAlanlari.AnyAsync(u => u.Ad == form.Ad && u.Id != id))
            ModelState.AddModelError(nameof(UzmanlikAlani.Ad), "Bu uzmanlık alanı zaten var.");
        if (!ModelState.IsValid) return View(form);

        uzmanlik.Ad = form.Ad;
        await db.SaveChangesAsync();
        TempData["Basari"] = $"\"{uzmanlik.Ad}\" güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Sil(int id)
    {
        var uzmanlik = await db.UzmanlikAlanlari.Include(u => u.Veterinerler).FirstOrDefaultAsync(u => u.Id == id);
        return uzmanlik is null ? NotFound() : View(uzmanlik);
    }

    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var uzmanlik = await db.UzmanlikAlanlari.FindAsync(id);
        if (uzmanlik is null) return NotFound();

        // Silinince sadece hekimlerle olan bağlantısı (ara tablo satırları) silinir, hekimler etkilenmez
        db.UzmanlikAlanlari.Remove(uzmanlik);
        await db.SaveChangesAsync();
        TempData["Basari"] = $"\"{uzmanlik.Ad}\" silindi.";
        return RedirectToAction(nameof(Index));
    }
}
