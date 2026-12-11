using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinik.Models;
using VeterinerKlinik.Models.ViewModels;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers;

/// <summary>
/// Evcil hayvan CRUD. Tüm yetki kuralları EvcilHayvanServisi içindedir:
/// üye adres çubuğunda id'yi değiştirse bile servis başkasının hayvanını döndürmez ve 404 alır.
/// </summary>
[Authorize]
public class EvcilHayvanlarController(
    EvcilHayvanServisi servis,
    FotografServisi fotografServisi,
    UserManager<ApplicationUser> userManager) : Controller
{
    private IstekSahibi Kim => IstekSahibi.From(User);

    // GET: /EvcilHayvanlar
    public async Task<IActionResult> Index() => View(await servis.ListeleAsync(Kim));

    // GET: /EvcilHayvanlar/Detay/5
    public async Task<IActionResult> Detay(int id)
    {
        var takvim = await servis.AsiTakvimiAsync(id, Kim);
        if (takvim is null) return NotFound(); // ya yok ya da bu kullanıcıya ait değil
        return View(takvim);
    }

    // GET: /EvcilHayvanlar/Ekle
    [Authorize(Roles = $"{Roller.Uye},{Roller.Admin}")]
    public async Task<IActionResult> Ekle()
    {
        var model = new EvcilHayvanFormViewModel();
        await SahipSecenekleriniDoldurAsync(model);
        return View(model);
    }

    // POST: /EvcilHayvanlar/Ekle
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{Roller.Uye},{Roller.Admin}")]
    public async Task<IActionResult> Ekle(EvcilHayvanFormViewModel model)
    {
        var kim = Kim;
        // Üye her zaman kendisi adına ekler; formdan gelen SahipId'ye güvenilmez
        var sahipId = kim.AdminMi ? model.SahipId : kim.KullaniciId;
        if (string.IsNullOrEmpty(sahipId))
            ModelState.AddModelError(nameof(model.SahipId), "Sahip seçiniz.");

        var hayvan = FormdanHayvan(model);
        hayvan.SahipId = sahipId ?? string.Empty;
        Dogrula(hayvan, model);

        if (!ModelState.IsValid)
        {
            await SahipSecenekleriniDoldurAsync(model);
            return View(model);
        }

        if (model.Fotograf is { Length: > 0 })
            hayvan.FotografYolu = await fotografServisi.KaydetAsync(model.Fotograf);

        await servis.EkleAsync(hayvan);
        TempData["Basari"] = $"{hayvan.Ad} kaydedildi. Şimdi aşı kayıtlarını ekleyebilirsiniz.";
        return RedirectToAction(nameof(Detay), new { id = hayvan.Id });
    }

    // GET: /EvcilHayvanlar/Duzenle/5
    public async Task<IActionResult> Duzenle(int id)
    {
        var hayvan = await servis.GetirAsync(id, Kim);
        if (hayvan is null || !EvcilHayvanServisi.DuzenleyebilirMi(hayvan, Kim)) return NotFound();

        var model = new EvcilHayvanFormViewModel
        {
            Id = hayvan.Id,
            Ad = hayvan.Ad,
            Tur = hayvan.Tur,
            Irk = hayvan.Irk,
            DogumTarihi = hayvan.DogumTarihi,
            Kilo = hayvan.Kilo,
            SahipId = hayvan.SahipId,
            MevcutFotografYolu = hayvan.FotografYolu,
        };
        await SahipSecenekleriniDoldurAsync(model);
        return View(model);
    }

    // POST: /EvcilHayvanlar/Duzenle/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, EvcilHayvanFormViewModel model)
    {
        if (id != model.Id) return BadRequest();

        var kim = Kim;
        var mevcut = await servis.GetirAsync(id, kim);
        if (mevcut is null || !EvcilHayvanServisi.DuzenleyebilirMi(mevcut, kim)) return NotFound();

        var form = FormdanHayvan(model);
        form.SahipId = kim.AdminMi ? model.SahipId ?? mevcut.SahipId : mevcut.SahipId;
        Dogrula(form, model);

        if (!ModelState.IsValid)
        {
            model.MevcutFotografYolu = mevcut.FotografYolu;
            await SahipSecenekleriniDoldurAsync(model);
            return View(model);
        }

        var eskiFotograf = mevcut.FotografYolu;
        if (model.Fotograf is { Length: > 0 })
            form.FotografYolu = await fotografServisi.KaydetAsync(model.Fotograf);

        await servis.GuncelleAsync(id, form, kim);
        if (form.FotografYolu is not null) fotografServisi.Sil(eskiFotograf);

        TempData["Basari"] = $"{form.Ad} güncellendi.";
        return RedirectToAction(nameof(Detay), new { id });
    }

    // GET: /EvcilHayvanlar/Sil/5
    public async Task<IActionResult> Sil(int id)
    {
        var hayvan = await servis.GetirAsync(id, Kim);
        if (hayvan is null || !EvcilHayvanServisi.DuzenleyebilirMi(hayvan, Kim)) return NotFound();
        return View(hayvan);
    }

    // POST: /EvcilHayvanlar/Sil/5
    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var (basarili, fotograf) = await servis.SilAsync(id, Kim);
        if (!basarili) return NotFound();

        fotografServisi.Sil(fotograf);
        TempData["Basari"] = "Evcil hayvan kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    // ------------------------- Yardımcılar -------------------------

    private static EvcilHayvan FormdanHayvan(EvcilHayvanFormViewModel m) => new()
    {
        Ad = m.Ad.Trim(),
        Tur = m.Tur,
        Irk = m.Irk?.Trim(),
        DogumTarihi = m.DogumTarihi ?? default,
        Kilo = m.Kilo ?? 0,
    };

    /// <summary>Servisteki iş kurallarını ve fotoğraf kontrolünü ModelState'e ekler (sunucu tarafı doğrulama).</summary>
    private void Dogrula(EvcilHayvan hayvan, EvcilHayvanFormViewModel model)
    {
        if (model.DogumTarihi is not null)
            foreach (var (alan, mesaj) in EvcilHayvanServisi.HayvanHatalari(hayvan))
                ModelState.AddModelError(alan, mesaj);

        if (!EvcilHayvanFormViewModel.Turler.Contains(model.Tur))
            ModelState.AddModelError(nameof(model.Tur), "Geçerli bir tür seçiniz.");

        if (FotografServisi.DogrulamaHatasi(model.Fotograf) is { } fotoHata)
            ModelState.AddModelError(nameof(model.Fotograf), fotoHata);
    }

    private async Task SahipSecenekleriniDoldurAsync(EvcilHayvanFormViewModel model)
    {
        if (!User.IsInRole(Roller.Admin)) return;
        var uyeler = await userManager.GetUsersInRoleAsync(Roller.Uye);
        model.SahipSecenekleri = uyeler
            .OrderBy(u => u.AdSoyad)
            .Select(u => new SelectListItem($"{u.AdSoyad} ({u.Email})", u.Id, u.Id == model.SahipId))
            .ToList();
    }
}
