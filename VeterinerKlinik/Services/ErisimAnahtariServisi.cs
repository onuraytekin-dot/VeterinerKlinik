using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Services;

/// <summary>
/// Kişisel erişim anahtarlarını üretir, listeler, siler ve gelen anahtarı doğrular.
/// Anahtar biçimi: "vk_" + 43 karakterlik rastgele dize (32 bayt, kriptografik rastgele).
/// </summary>
public class ErisimAnahtariServisi(ApplicationDbContext db)
{
    public const string On = "vk_";
    public const int KullaniciBasinaEnFazla = 5;

    /// <summary>Yeni anahtar üretir. Düz anahtar yalnızca burada döner; veritabanına özeti yazılır.</summary>
    public async Task<(ErisimAnahtari? Kayit, string? Anahtar, string? Hata)> OlusturAsync(string kullaniciId, string ad)
    {
        ad = (ad ?? "").Trim();
        if (ad.Length is 0 or > 50) return (null, null, "Anahtar adı 1-50 karakter olmalıdır.");
        if (await db.ErisimAnahtarlari.CountAsync(a => a.KullaniciId == kullaniciId) >= KullaniciBasinaEnFazla)
            return (null, null, $"En fazla {KullaniciBasinaEnFazla} anahtarınız olabilir. Kullanmadığınız bir anahtarı silin.");

        var anahtar = On + Base64Url(RandomNumberGenerator.GetBytes(32));
        var kayit = new ErisimAnahtari
        {
            KullaniciId = kullaniciId,
            Ad = ad,
            Ozet = OzetAl(anahtar),
            Onek = anahtar[..8],
            OlusturulmaZamani = DateTime.Now,
        };
        db.ErisimAnahtarlari.Add(kayit);
        await db.SaveChangesAsync();
        return (kayit, anahtar, null);
    }

    public Task<List<ErisimAnahtari>> ListeleAsync(string kullaniciId) =>
        db.ErisimAnahtarlari.Where(a => a.KullaniciId == kullaniciId)
            .OrderByDescending(a => a.OlusturulmaZamani).ToListAsync();

    /// <summary>Yalnızca kendi anahtarını silebilir (iptal etme). Silinen anahtar hemen geçersiz olur.</summary>
    public async Task<bool> SilAsync(int id, string kullaniciId)
    {
        var kayit = await db.ErisimAnahtarlari.FirstOrDefaultAsync(a => a.Id == id && a.KullaniciId == kullaniciId);
        if (kayit is null) return false;
        db.ErisimAnahtarlari.Remove(kayit);
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Anahtar geçerliyse sahibinin kullanıcı id'sini döndürür, değilse null.</summary>
    public async Task<string?> DogrulaAsync(string anahtar)
    {
        if (string.IsNullOrEmpty(anahtar) || !anahtar.StartsWith(On) || anahtar.Length > 100) return null;

        var ozet = OzetAl(anahtar);
        var kayit = await db.ErisimAnahtarlari.FirstOrDefaultAsync(a => a.Ozet == ozet);
        if (kayit is null) return null;

        // Son kullanım zamanı en fazla dakikada bir güncellenir (her istekte yazma yapmamak için)
        if (kayit.SonKullanimZamani is null || kayit.SonKullanimZamani < DateTime.Now.AddMinutes(-1))
        {
            kayit.SonKullanimZamani = DateTime.Now;
            await db.SaveChangesAsync();
        }
        return kayit.KullaniciId;
    }

    private static string OzetAl(string anahtar) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(anahtar))).ToLowerInvariant();

    private static string Base64Url(byte[] b) =>
        Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
