using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Models;

/// <summary>
/// Kullanıcının MCP istemcisi (veya REST API) için oluşturduğu kişisel erişim anahtarı.
/// Anahtarın kendisi veritabanında SAKLANMAZ; yalnızca SHA-256 özeti tutulur (şifrelerde olduğu gibi).
/// Anahtar sadece oluşturulduğu anda kullanıcıya bir kez gösterilir.
/// </summary>
public class ErisimAnahtari
{
    public int Id { get; set; }

    [Required]
    public string KullaniciId { get; set; } = string.Empty;
    public ApplicationUser? Kullanici { get; set; }

    /// <summary>Kullanıcının verdiği ad, örn. "MCP Inspector", "Claude Desktop".</summary>
    [Required, StringLength(50)]
    [Display(Name = "Anahtar Adı")]
    public string Ad { get; set; } = string.Empty;

    /// <summary>Anahtarın SHA-256 özeti (64 karakter hex).</summary>
    [Required, StringLength(64)]
    public string Ozet { get; set; } = string.Empty;

    /// <summary>Listede tanınabilsin diye anahtarın ilk birkaç karakteri, örn. "vk_3fA9c".</summary>
    [StringLength(12)]
    public string Onek { get; set; } = string.Empty;

    public DateTime OlusturulmaZamani { get; set; } = DateTime.Now;

    public DateTime? SonKullanimZamani { get; set; }
}
