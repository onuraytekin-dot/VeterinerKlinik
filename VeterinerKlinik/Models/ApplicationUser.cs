using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace VeterinerKlinik.Models;

/// <summary>
/// Sisteme giriş yapan kullanıcı (Admin, Veteriner veya Üye).
/// Identity'nin hazır IdentityUser sınıfını genişletir; e-posta, şifre özeti vb. oradan gelir.
/// </summary>
public class ApplicationUser : IdentityUser
{
    [Required, StringLength(100)]
    [Display(Name = "Ad Soyad")]
    public string AdSoyad { get; set; } = string.Empty;

    // Üye rolündeki kullanıcının evcil hayvanları (bir sahip -> çok hayvan)
    public ICollection<EvcilHayvan> EvcilHayvanlar { get; set; } = new List<EvcilHayvan>();
}
