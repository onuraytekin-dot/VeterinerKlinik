using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers;

/// <summary>
/// Evcil hayvanların aşı kayıtları için CRUD. Listeleme hayvanın detay sayfasında yapılır.
/// Hayvanın sahibi, Admin ve Veteriner aşı kaydı girebilir; yetki kontrolü serviste.
/// </summary>
[Authorize]
public class AsiKayitlariController(EvcilHayvanServisi servis) : Controller
{
    private IstekSahibi Kim => IstekSahibi.From(User);

    // GET: /AsiKayitlari/Ekle?hayvanId=5
    public async Task<IActionResult> Ekle(int hayvanId)
    {
        var hayvan = await servis.GetirAsync(hayvanId, Kim);
        if (hayvan is null || !EvcilHayvanServisi.AsiDuzenleyebilirMi(hayvan, Kim)) return NotFound();

        ViewBag.Hayvan = hayvan;
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        return View(new AsiKaydi { EvcilHayvanId = hayvanId, YapildigiTarih = bugun, SonrakiDozTarihi = bugun.AddYears(1) });
    }

    // POST: /AsiKayitlari/Ekle
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(
        [Bind(nameof(AsiKaydi.EvcilHayvanId), nameof(AsiKaydi.AsiAdi), nameof(AsiKaydi.YapildigiTarih),
              nameof(AsiKaydi.SonrakiDozTarihi), nameof(AsiKaydi.Not))] AsiKaydi asi)
    {
        var hayvan = await servis.GetirAsync(asi.EvcilHayvanId, Kim);
        if (hayvan is null || !EvcilHayvanServisi.AsiDuzenleyebilirMi(hayvan, Kim)) return NotFound();

        foreach (var (alan, mesaj) in EvcilHayvanServisi.AsiHatalari(asi))
            ModelState.AddModelError(alan, mesaj);

        if (!ModelState.IsValid)
        {
            ViewBag.Hayvan = hayvan;
            return View(asi);
        }

        await servis.AsiEkleAsync(asi.EvcilHayvanId, asi, Kim);
        TempData["Basari"] = $"{hayvan.Ad} için \"{asi.AsiAdi}\" aşı kaydı eklendi.";
        return RedirectToAction("Detay", "EvcilHayvanlar", new { id = asi.EvcilHayvanId });
    }

    // GET: /AsiKayitlari/Duzenle/7
    public async Task<IActionResult> Duzenle(int id)
    {
        var asi = await servis.AsiGetirAsync(id, Kim);
        if (asi is null || !EvcilHayvanServisi.AsiDuzenleyebilirMi(asi.EvcilHayvan!, Kim)) return NotFound();
        ViewBag.Hayvan = asi.EvcilHayvan;
        return View(asi);
    }

    // POST: /AsiKayitlari/Duzenle/7
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id,
        [Bind(nameof(AsiKaydi.Id), nameof(AsiKaydi.AsiAdi), nameof(AsiKaydi.YapildigiTarih),
              nameof(AsiKaydi.SonrakiDozTarihi), nameof(AsiKaydi.Not))] AsiKaydi form)
    {
        if (id != form.Id) return BadRequest();

        var asi = await servis.AsiGetirAsync(id, Kim);
        if (asi is null || !EvcilHayvanServisi.AsiDuzenleyebilirMi(asi.EvcilHayvan!, Kim)) return NotFound();

        foreach (var (alan, mesaj) in EvcilHayvanServisi.AsiHatalari(form))
            ModelState.AddModelError(alan, mesaj);

        if (!ModelState.IsValid)
        {
            form.EvcilHayvanId = asi.EvcilHayvanId;
            ViewBag.Hayvan = asi.EvcilHayvan;
            return View(form);
        }

        await servis.AsiGuncelleAsync(id, form, Kim);
        TempData["Basari"] = "Aşı kaydı güncellendi.";
        return RedirectToAction("Detay", "EvcilHayvanlar", new { id = asi.EvcilHayvanId });
    }

    // GET: /AsiKayitlari/Sil/7
    public async Task<IActionResult> Sil(int id)
    {
        var asi = await servis.AsiGetirAsync(id, Kim);
        if (asi is null || !EvcilHayvanServisi.AsiDuzenleyebilirMi(asi.EvcilHayvan!, Kim)) return NotFound();
        return View(asi);
    }

    // POST: /AsiKayitlari/Sil/7
    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var hayvanId = await servis.AsiSilAsync(id, Kim);
        if (hayvanId is null) return NotFound();

        TempData["Basari"] = "Aşı kaydı silindi.";
        return RedirectToAction("Detay", "EvcilHayvanlar", new { id = hayvanId });
    }
}
