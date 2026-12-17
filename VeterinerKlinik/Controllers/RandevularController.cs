using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Helpers;
using VeterinerKlinik.Models;
using VeterinerKlinik.Models.ViewModels;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers;

/// <summary>
/// Randevu sayfaları. Çakışma kontrolü dahil tüm iş kuralları RandevuServisi'ndedir;
/// controller sadece formu alır, servise iletir ve sonucu gösterir.
/// </summary>
[Authorize]
public class RandevularController(
    RandevuServisi randevuServisi,
    EvcilHayvanServisi hayvanServisi,
    ApplicationDbContext db) : Controller
{
    private IstekSahibi Kim => IstekSahibi.From(User);

    // GET: /Randevular?durum=Bekliyor
    public async Task<IActionResult> Index(RandevuDurumu? durum)
    {
        ViewBag.Durum = durum;
        return View(await randevuServisi.ListeleAsync(Kim, durum));
    }

    // GET: /Randevular/Detay/5
    public async Task<IActionResult> Detay(int id)
    {
        var randevu = await randevuServisi.GetirAsync(id, Kim);
        if (randevu is null) return NotFound();
        ViewBag.KararVerebilir = await randevuServisi.KararVerebilirMiAsync(randevu, Kim);
        return View(randevu);
    }

    // ---------------- Onay / red / tamamlama (Admin veya ilgili veteriner) ----------------

    // POST: /Randevular/Onayla/5
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{Roller.Veteriner},{Roller.Admin}")]
    public async Task<IActionResult> Onayla(int id, string? donus)
    {
        var sonuc = await randevuServisi.OnaylaAsync(id, Kim);
        if (sonuc.Basarili) TempData["Basari"] = $"Randevu #{id} onaylandı.";
        else TempData["Hata"] = sonuc.Hata;
        return Geri(donus, id);
    }

    // POST: /Randevular/Reddet/5
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{Roller.Veteriner},{Roller.Admin}")]
    public async Task<IActionResult> Reddet(int id, string? redNedeni, string? donus)
    {
        var sonuc = await randevuServisi.ReddetAsync(id, Kim, redNedeni);
        if (sonuc.Basarili) TempData["Basari"] = $"Randevu #{id} reddedildi.";
        else TempData["Hata"] = sonuc.Hata;
        return Geri(donus, id);
    }

    // POST: /Randevular/Tamamla/5
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{Roller.Veteriner},{Roller.Admin}")]
    public async Task<IActionResult> Tamamla(int id, string? muayeneNotu)
    {
        var sonuc = await randevuServisi.TamamlaAsync(id, Kim, muayeneNotu);
        if (sonuc.Basarili) TempData["Basari"] = "Muayene notu kaydedildi, randevu tamamlandı.";
        else TempData["Hata"] = sonuc.Hata;
        return RedirectToAction(nameof(Detay), new { id });
    }

    /// <summary>İşlem panelden yapıldıysa panele, değilse randevu detayına döner.</summary>
    private IActionResult Geri(string? donus, int id) =>
        donus == "panel" ? RedirectToAction("Index", "VeterinerPaneli") : RedirectToAction(nameof(Detay), new { id });

    // GET: /Randevular/Ekle?hayvanId=1
    [Authorize(Roles = $"{Roller.Uye},{Roller.Admin}")]
    // Hizmet / hekim sayfalarındaki "boş saat" bağlantıları formu önceden doldurur:
    // /Randevular/Ekle?hizmetId=1&veterinerId=2&tarih=2026-12-21&saat=10:30
    public async Task<IActionResult> Ekle(int? hayvanId, int? hizmetId, int? veterinerId, DateOnly? tarih, TimeOnly? saat)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var model = new RandevuFormViewModel
        {
            EvcilHayvanId = hayvanId,
            HizmetId = hizmetId,
            VeterinerId = veterinerId,
            Tarih = tarih is { } t && t >= bugun ? t : bugun.AddDays(1),
            Saat = saat,
        };
        await SecenekleriDoldurAsync(model);
        if (model.HayvanSecenekleri.Count == 0)
        {
            TempData["Hata"] = "Randevu alabilmek için önce bir evcil hayvan kaydetmelisiniz.";
            return RedirectToAction("Ekle", "EvcilHayvanlar");
        }
        return View(model);
    }

    // POST: /Randevular/Ekle
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{Roller.Uye},{Roller.Admin}")]
    public async Task<IActionResult> Ekle(RandevuFormViewModel model)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await randevuServisi.OlusturAsync(
                Kim, model.EvcilHayvanId!.Value, model.HizmetId!.Value, model.VeterinerId!.Value,
                model.Tarih!.Value.ToDateTime(model.Saat!.Value), model.SahipNotu);

            if (sonuc.Basarili)
            {
                TempData["Basari"] = "Randevu talebiniz alındı. Durumu \"Bekliyor\"; veteriner onayladığında bilgilendirileceksiniz.";
                return RedirectToAction(nameof(Detay), new { id = sonuc.Randevu!.Id });
            }
            // Servis, randevunun neden alınamadığını açıklar (çakışma, mesai dışı vb.)
            ModelState.AddModelError(string.Empty, sonuc.Hata!);
        }

        await SecenekleriDoldurAsync(model);
        return View(model);
    }

    // GET: /Randevular/Duzenle/5
    public async Task<IActionResult> Duzenle(int id)
    {
        var randevu = await randevuServisi.GetirAsync(id, Kim);
        if (randevu is null || !RandevuServisi.SahipVeyaAdminMi(randevu, Kim)) return NotFound();
        if (randevu.Durum != RandevuDurumu.Bekliyor)
        {
            TempData["Hata"] = "Yalnızca onay bekleyen randevular değiştirilebilir.";
            return RedirectToAction(nameof(Detay), new { id });
        }

        var model = new RandevuFormViewModel
        {
            Id = randevu.Id,
            EvcilHayvanId = randevu.EvcilHayvanId,
            HizmetId = randevu.HizmetId,
            VeterinerId = randevu.VeterinerId,
            Tarih = DateOnly.FromDateTime(randevu.BaslangicZamani),
            Saat = TimeOnly.FromDateTime(randevu.BaslangicZamani),
            SahipNotu = randevu.SahipNotu,
            HayvanAdi = randevu.EvcilHayvan?.Ad,
            HizmetAdi = randevu.Hizmet?.Ad,
        };
        await VeterinerSecenekleriniDoldurAsync(model);
        return View(model);
    }

    // POST: /Randevular/Duzenle/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, RandevuFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var randevu = await randevuServisi.GetirAsync(id, Kim);
        if (randevu is null || !RandevuServisi.SahipVeyaAdminMi(randevu, Kim)) return NotFound();

        // Hayvan ve hizmet değiştirilemez; formdan gelse bile kayıttaki değerler kullanılır
        model.EvcilHayvanId = randevu.EvcilHayvanId;
        model.HizmetId = randevu.HizmetId;
        ModelState.Remove(nameof(model.EvcilHayvanId));
        ModelState.Remove(nameof(model.HizmetId));

        if (ModelState.IsValid)
        {
            var sonuc = await randevuServisi.GuncelleAsync(
                id, Kim, model.VeterinerId!.Value, model.Tarih!.Value.ToDateTime(model.Saat!.Value), model.SahipNotu);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = "Randevu güncellendi.";
                return RedirectToAction(nameof(Detay), new { id });
            }
            ModelState.AddModelError(string.Empty, sonuc.Hata!);
        }

        model.HayvanAdi = randevu.EvcilHayvan?.Ad;
        model.HizmetAdi = randevu.Hizmet?.Ad;
        await VeterinerSecenekleriniDoldurAsync(model);
        return View(model);
    }

    // POST: /Randevular/Iptal/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Iptal(int id)
    {
        var sonuc = await randevuServisi.IptalEtAsync(id, Kim);
        if (sonuc.Basarili) TempData["Basari"] = "Randevu iptal edildi.";
        else TempData["Hata"] = sonuc.Hata;
        return RedirectToAction(nameof(Detay), new { id });
    }

    // GET: /Randevular/Sil/5  (yalnızca Admin)
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Sil(int id)
    {
        var randevu = await randevuServisi.GetirAsync(id, Kim);
        return randevu is null ? NotFound() : View(randevu);
    }

    // POST: /Randevular/Sil/5
    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> SilOnay(int id)
    {
        if (!await randevuServisi.SilAsync(id, Kim)) return NotFound();
        TempData["Basari"] = "Randevu kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- Formun jQuery ile çağırdığı JSON uçları ----------------

    // GET: /Randevular/UygunSaatler?hizmetId=1&tarih=2026-12-14
    [HttpGet]
    public async Task<IActionResult> UygunSaatler(int hizmetId, DateOnly tarih, int? veterinerId)
    {
        var liste = await randevuServisi.UygunSaatlerAsync(hizmetId, tarih, veterinerId);
        return Json(liste.Select(h => new
        {
            h.VeterinerId,
            h.AdSoyad,
            saatler = h.Saatler.Select(s => s.ToString("HH:mm"))
        }));
    }

    // GET: /Randevular/HizmetVeterinerleri?hizmetId=1
    [HttpGet]
    public async Task<IActionResult> HizmetVeterinerleri(int hizmetId) =>
        Json(await db.Veterinerler
            .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId))
            .OrderBy(v => v.AdSoyad)
            .Select(v => new { v.Id, v.AdSoyad })
            .ToListAsync());

    // ---------------- Yardımcılar ----------------

    private async Task SecenekleriDoldurAsync(RandevuFormViewModel model)
    {
        var kim = Kim;
        var hayvanlar = await hayvanServisi.ListeleAsync(kim);
        // Admin herkesin hayvanını görür; Üye zaten sadece kendi hayvanlarını
        model.HayvanSecenekleri = hayvanlar
            .Select(h => new SelectListItem(kim.AdminMi ? $"{h.Ad} ({h.Sahip?.AdSoyad})" : $"{h.Ad} ({h.Tur})",
                h.Id.ToString(), h.Id == model.EvcilHayvanId))
            .ToList();

        var hizmetler = await db.Hizmetler.OrderBy(h => h.Ad).ToListAsync();
        model.HizmetSecenekleri = hizmetler
            .Select(h => new SelectListItem($"{h.Ad} — {h.SureDakika} dk — {Gosterim.Para(h.Ucret)}",
                h.Id.ToString(), h.Id == model.HizmetId))
            .ToList();

        await VeterinerSecenekleriniDoldurAsync(model);
    }

    private async Task VeterinerSecenekleriniDoldurAsync(RandevuFormViewModel model)
    {
        if (model.HizmetId is null) return;
        model.VeterinerSecenekleri = await db.Veterinerler
            .Where(v => v.Hizmetler.Any(h => h.Id == model.HizmetId))
            .OrderBy(v => v.AdSoyad)
            .Select(v => new SelectListItem(v.AdSoyad, v.Id.ToString(), v.Id == model.VeterinerId))
            .ToListAsync();
    }
}
