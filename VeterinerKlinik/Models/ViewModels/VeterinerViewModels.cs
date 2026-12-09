using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Models.ViewModels;

/// <summary>
/// Veteriner ekleme/düzenleme formu. Hekim bilgilerine ek olarak seçilen uzmanlık ve hizmet
/// kimliklerini (checkbox'lar) ve isteğe bağlı giriş hesabı bilgilerini taşır.
/// </summary>
public class VeterinerFormViewModel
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

    [Display(Name = "Uzmanlık Alanları")]
    public List<int> SeciliUzmanlikIdleri { get; set; } = [];

    [Display(Name = "Verebildiği Hizmetler")]
    public List<int> SeciliHizmetIdleri { get; set; } = [];

    // ----- Giriş hesabı (isteğe bağlı) -----
    // Doldurulursa hekim için "Veteriner" rolünde bir giriş hesabı açılır.
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "Giriş E-postası")]
    public string? HesapEmail { get; set; }

    [StringLength(100, MinimumLength = 3, ErrorMessage = "Şifre en az 3 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Giriş Şifresi")]
    public string? HesapSifre { get; set; }

    // Düzenleme ekranında hekimin mevcut hesabını göstermek için (formdan gelmez)
    public string? MevcutHesapEmail { get; set; }

    // Checkbox listeleri için seçenekler (formdan gelmez, controller doldurur)
    public List<UzmanlikAlani> TumUzmanliklar { get; set; } = [];
    public List<Hizmet> TumHizmetler { get; set; } = [];
}

/// <summary>Veteriner detay sayfasındaki "müsaitlik ekle" formu.</summary>
public class MusaitlikFormViewModel
{
    public int VeterinerId { get; set; }

    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; } = DayOfWeek.Monday;

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [Display(Name = "Başlangıç")]
    public TimeOnly BaslangicSaati { get; set; } = new(9, 0);

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    [Display(Name = "Bitiş")]
    public TimeOnly BitisSaati { get; set; } = new(17, 0);
}
