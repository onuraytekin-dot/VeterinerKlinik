using VeterinerKlinik.Services;

namespace VeterinerKlinik.Models.ViewModels;

/// <summary>Ziyaretçi (giriş yapmamış) ana sayfası: hizmetler, veterinerler, çalışma saatleri.</summary>
public class ZiyaretciAnaSayfaViewModel
{
    public List<Hizmet> Hizmetler { get; set; } = [];
    public List<Veteriner> Veterinerler { get; set; } = [];
    public List<CalismaSaati> CalismaSaatleri { get; set; } = [];
}

/// <summary>Üye ana sayfası: hayvanları ve aşı durumları, yaklaşan randevular, son muayeneler.</summary>
public class UyeAnaSayfaViewModel
{
    public string AdSoyad { get; set; } = string.Empty;
    public List<AsiTakvimi> Hayvanlar { get; set; } = [];
    public List<Randevu> YaklasanRandevular { get; set; } = [];
    public List<Randevu> SonMuayeneler { get; set; } = [];
    public List<CalismaSaati> CalismaSaatleri { get; set; } = [];

    public int GecikenAsiSayisi => Hayvanlar.Sum(h => h.Geciken.Count);
    public int YaklasanAsiSayisi => Hayvanlar.Sum(h => h.Yaklasan.Count);
}
