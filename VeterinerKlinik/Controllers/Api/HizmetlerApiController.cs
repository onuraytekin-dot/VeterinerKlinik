using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models.Dtos;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers.Api;

/// <summary>Klinik hizmetleri. Herkese açık (giriş gerekmez).</summary>
[Route("api/hizmetler")]
public class HizmetlerApiController(KlinikServisi klinik) : ApiTemelController
{
    /// <summary>
    /// GET /api/hizmetler?arama=muayene&amp;enFazlaUcret=1000&amp;enFazlaSure=30
    /// </summary>
    [HttpGet]
    [ProducesResponseType<List<HizmetDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Listele(string? arama, decimal? enFazlaUcret, int? enFazlaSure)
    {
        if (enFazlaUcret < 0) return Hatali("enFazlaUcret negatif olamaz.");
        if (enFazlaSure <= 0) return Hatali("enFazlaSure 0'dan büyük olmalıdır.");

        var hizmetler = await klinik.HizmetleriListeleAsync(arama, enFazlaUcret, enFazlaSure);
        return Ok(hizmetler.Select(h => h.ToDto()).ToList());
    }

    /// <summary>GET /api/hizmetler/1</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<HizmetDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HataDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Getir(int id)
    {
        var hizmet = await klinik.HizmetGetirAsync(id);
        return hizmet is null ? Bulunamadi($"{id} numaralı hizmet bulunamadı.") : Ok(hizmet.ToDto());
    }
}
