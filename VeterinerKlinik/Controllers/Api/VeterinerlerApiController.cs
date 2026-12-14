using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Helpers;
using VeterinerKlinik.Models.Dtos;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers.Api;

/// <summary>Veterinerler ve uygunluk sorgusu. Herkese açık (giriş gerekmez).</summary>
[Route("api/veterinerler")]
public class VeterinerlerApiController(KlinikServisi klinik, RandevuServisi randevuServisi) : ApiTemelController
{
    /// <summary>
    /// Tüm veterinerler, isteğe bağlı filtrelerle.
    /// GET /api/veterinerler?hizmetId=3&amp;uzmanlik=cerrahi&amp;gun=Cumartesi
    /// </summary>
    [HttpGet]
    [ProducesResponseType<List<VeterinerDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Listele(int? hizmetId, string? uzmanlik, string? gun)
    {
        DayOfWeek? gunDegeri = null;
        if (!string.IsNullOrWhiteSpace(gun))
        {
            gunDegeri = GunCoz(gun);
            if (gunDegeri is null)
                return Hatali($"Geçersiz gün: \"{gun}\". Örnek: Pazartesi, Salı, ... Pazar.");
        }

        var veterinerler = await klinik.VeterinerleriListeleAsync(hizmetId, uzmanlik, gunDegeri);
        return Ok(veterinerler.Select(v => v.ToDto()).ToList());
    }

    /// <summary>GET /api/veterinerler/1</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<VeterinerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Getir(int id)
    {
        var veteriner = await klinik.VeterinerGetirAsync(id);
        return veteriner is null ? Bulunamadi($"{id} numaralı veteriner bulunamadı.") : Ok(veteriner.ToDto());
    }

    /// <summary>
    /// Belirli bir tarihte, belirli bir hizmet için uygun (boş saati olan) veterinerler ve boş saatleri.
    /// Hekim müsaitliği, klinik saatleri, mevcut randevular ve hizmet süresi hesaba katılır.
    /// GET /api/veterinerler/uygun?hizmetId=1&amp;tarih=2026-12-16
    /// </summary>
    [HttpGet("uygun")]
    [ProducesResponseType<UygunVeterinerlerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<HataDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Uygun(int? hizmetId, DateOnly? tarih)
    {
        if (hizmetId is null) return Hatali("hizmetId parametresi zorunludur.");
        if (tarih is null) return Hatali("tarih parametresi zorunludur (örnek: 2026-12-16).");
        if (tarih < DateOnly.FromDateTime(DateTime.Today)) return Hatali("Geçmiş bir tarih için uygunluk sorgulanamaz.");

        var hizmet = await klinik.HizmetGetirAsync(hizmetId.Value);
        if (hizmet is null) return Bulunamadi($"{hizmetId} numaralı hizmet bulunamadı.");

        var uygunlar = await randevuServisi.UygunSaatlerAsync(hizmet.Id, tarih.Value);
        var sonuc = new UygunVeterinerlerDto(
            hizmet.Id, hizmet.Ad, hizmet.SureDakika, tarih.Value,
            uygunlar
                .Where(u => u.Saatler.Count > 0)
                .Select(u => new UygunVeterinerDto(u.VeterinerId, u.AdSoyad, u.Saatler.Count,
                                                    u.Saatler.Select(s => s.ToString("HH:mm")).ToList()))
                .ToList());
        return Ok(sonuc);
    }

    /// <summary>"Pazartesi", "pazartesi" veya 1..7 (1 = Pazartesi) kabul edilir.</summary>
    private static DayOfWeek? GunCoz(string gun)
    {
        gun = gun.Trim();
        if (int.TryParse(gun, out var sayi) && sayi is >= 1 and <= 7)
            return (DayOfWeek)(sayi % 7);
        foreach (var g in Gosterim.HaftaGunleri)
            if (string.Equals(Gosterim.GunAdi(g), gun, StringComparison.CurrentCultureIgnoreCase))
                return g;
        return null;
    }
}
