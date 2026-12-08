using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Models;

/// <summary>
/// Klinikte görev yapan veteriner hekim.
/// KullaniciId ile bir giriş hesabına bağlanır; böylece hekim giriş yapınca kendi randevularını görür.
/// </summary>
public class Veteriner
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Ad Soyad")]
    public string AdSoyad { get; set; } = string.Empty;

    [StringLength(50)]
    [Display(Name = "Unvan")]
    public string? Unvan { get; set; }

    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [StringLength(20)]
    [Display(Name = "Telefon")]
    public string? Telefon { get; set; }

    // Veteriner rolündeki giriş hesabı (isteğe bağlı)
    public string? KullaniciId { get; set; }
    public ApplicationUser? Kullanici { get; set; }

    // Çoka-çok ilişkiler: bir hekimin birden fazla uzmanlığı ve verebildiği birden fazla hizmet olabilir
    public ICollection<UzmanlikAlani> Uzmanliklar { get; set; } = new List<UzmanlikAlani>();
    public ICollection<Hizmet> Hizmetler { get; set; } = new List<Hizmet>();

    // Bire-çok: haftalık müsaitlik aralıkları ve randevular
    public ICollection<VeterinerMusaitlik> Musaitlikler { get; set; } = new List<VeterinerMusaitlik>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
