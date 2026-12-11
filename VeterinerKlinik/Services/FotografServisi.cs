namespace VeterinerKlinik.Services;

/// <summary>
/// Evcil hayvan fotoğraflarını wwwroot/uploads/hayvanlar klasörüne kaydeder ve siler.
/// Güvenlik için yalnızca resim uzantılarına ve en fazla 2 MB boyuta izin verilir;
/// dosya adı kullanıcıdan alınmaz, rastgele (Guid) üretilir.
/// </summary>
public class FotografServisi(IWebHostEnvironment env)
{
    private const long MaksimumBoyut = 2 * 1024 * 1024; // 2 MB
    private static readonly string[] IzinliUzantilar = [".jpg", ".jpeg", ".png", ".webp"];
    private const string Klasor = "uploads/hayvanlar";

    /// <summary>Dosya geçersizse hata mesajı, geçerliyse null döner.</summary>
    public static string? DogrulamaHatasi(IFormFile? dosya)
    {
        if (dosya is null || dosya.Length == 0) return null;
        if (dosya.Length > MaksimumBoyut) return "Fotoğraf en fazla 2 MB olabilir.";
        var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        if (!IzinliUzantilar.Contains(uzanti)) return "Yalnızca JPG, PNG veya WEBP yükleyebilirsiniz.";
        return null;
    }

    /// <summary>Dosyayı kaydeder ve tarayıcıda kullanılacak yolu döner (örn. /uploads/hayvanlar/abc.jpg).</summary>
    public async Task<string> KaydetAsync(IFormFile dosya)
    {
        var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        var dosyaAdi = $"{Guid.NewGuid():N}{uzanti}";
        var klasorYolu = Path.Combine(env.WebRootPath, Klasor);
        Directory.CreateDirectory(klasorYolu);

        await using var akis = File.Create(Path.Combine(klasorYolu, dosyaAdi));
        await dosya.CopyToAsync(akis);
        return $"/{Klasor}/{dosyaAdi}";
    }

    public void Sil(string? yol)
    {
        if (string.IsNullOrEmpty(yol) || !yol.StartsWith($"/{Klasor}/")) return;
        var tamYol = Path.Combine(env.WebRootPath, yol.TrimStart('/'));
        if (File.Exists(tamYol)) File.Delete(tamYol);
    }
}
