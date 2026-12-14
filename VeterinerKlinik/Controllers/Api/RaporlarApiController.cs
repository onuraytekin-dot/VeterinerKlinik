using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models;
using VeterinerKlinik.Models.Dtos;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers.Api;

/// <summary>Yönetim raporları. Yalnızca Admin.</summary>
[Authorize(Roles = Roller.Admin)]
[Route("api/raporlar")]
public class RaporlarApiController(KlinikServisi klinik) : ApiTemelController
{
    /// <summary>
    /// Hizmet bazında randevu sayısı ve gelir. Tarih verilmezse tüm zamanlar.
    /// GET /api/raporlar/hizmetler?baslangic=2026-11-01&amp;bitis=2026-11-30
    /// </summary>
    [HttpGet("hizmetler")]
    [ProducesResponseType<HizmetRaporuDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Hizmetler(DateOnly? baslangic, DateOnly? bitis)
    {
        if (baslangic > bitis) return Hatali("baslangic tarihi bitis tarihinden sonra olamaz.");

        var satirlar = await klinik.HizmetRaporuAsync(baslangic, bitis);
        return Ok(new HizmetRaporuDto(
            baslangic, bitis,
            ToplamRandevu: satirlar.Sum(s => s.RandevuSayisi),
            ToplamTamamlanan: satirlar.Sum(s => s.TamamlananSayisi),
            ToplamGelir: satirlar.Sum(s => s.Gelir),
            ToplamBeklenenGelir: satirlar.Sum(s => s.BeklenenGelir),
            Hizmetler: satirlar));
    }
}
