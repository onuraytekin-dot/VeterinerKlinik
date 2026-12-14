using System.ComponentModel.DataAnnotations;
using VeterinerKlinik.Helpers;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Models.Dtos;

// REST API'nin döndürdüğü veri nesneleri (DTO).
// Entity'ler doğrudan döndürülmez: hem döngüsel ilişkiler (Hayvan -> Sahip -> Hayvanlar ...) JSON'u bozar,
// hem de şifre özeti, kullanıcı id'si gibi dışarı verilmemesi gereken alanlar sızabilir.

public record HataDto(string Hata);

public record HizmetDto(int Id, string Ad, string? Aciklama, int SureDakika, decimal Ucret);

public record HizmetOzetDto(int Id, string Ad);

public record CalismaSaatiDto(string Gun, TimeOnly Baslangic, TimeOnly Bitis);

public record VeterinerDto(
    int Id,
    string AdSoyad,
    string? Unvan,
    List<string> Uzmanliklar,
    List<HizmetOzetDto> Hizmetler,
    List<CalismaSaatiDto> CalismaSaatleri);

public record UygunVeterinerDto(int VeterinerId, string AdSoyad, int UygunSaatSayisi, List<string> UygunSaatler);

public record UygunVeterinerlerDto(
    int HizmetId,
    string HizmetAdi,
    int SureDakika,
    DateOnly Tarih,
    List<UygunVeterinerDto> Veterinerler);

public record EvcilHayvanDto(
    int Id,
    string Ad,
    string Tur,
    string? Irk,
    DateOnly DogumTarihi,
    string Yas,
    double Kilo,
    string? FotografUrl,
    int AsiKaydiSayisi);

public record AsiDto(int Id, string AsiAdi, DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi, string? Not);

public record AsiTakvimiDto(
    int EvcilHayvanId,
    string EvcilHayvanAdi,
    List<AsiDto> AsiGecmisi,
    List<AsiDto> YaklasanAsilar,
    List<AsiDto> GecikenAsilar);

public record RandevuDto(
    int Id,
    DateTime Baslangic,
    DateTime Bitis,
    int SureDakika,
    decimal Ucret,
    RandevuDurumu Durum,
    int EvcilHayvanId,
    string? EvcilHayvanAdi,
    int VeterinerId,
    string? VeterinerAdi,
    int HizmetId,
    string? HizmetAdi,
    string? SahipNotu,
    string? MuayeneNotu,
    string? RedNedeni);

/// <summary>POST /api/randevular gövdesi.</summary>
public class RandevuOlusturDto
{
    [Required(ErrorMessage = "Evcil hayvan seçilmelidir.")]
    public int? EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "Hizmet seçilmelidir.")]
    public int? HizmetId { get; set; }

    [Required(ErrorMessage = "Veteriner seçilmelidir.")]
    public int? VeterinerId { get; set; }

    /// <summary>Örnek: "2026-12-16T10:00"</summary>
    [Required(ErrorMessage = "Randevu başlangıç zamanı girilmelidir.")]
    public DateTime? Baslangic { get; set; }

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")]
    public string? SahipNotu { get; set; }
}

public record HizmetRaporuDto(
    DateOnly? Baslangic,
    DateOnly? Bitis,
    int ToplamRandevu,
    int ToplamTamamlanan,
    decimal ToplamGelir,
    decimal ToplamBeklenenGelir,
    List<HizmetRaporSatiri> Hizmetler);

/// <summary>Entity -> DTO dönüşümleri tek yerde.</summary>
public static class DtoDonusum
{
    public static HizmetDto ToDto(this Hizmet h) => new(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret);

    public static VeterinerDto ToDto(this Veteriner v) => new(
        v.Id,
        v.AdSoyad,
        v.Unvan,
        v.Uzmanliklar.Select(u => u.Ad).OrderBy(a => a).ToList(),
        v.Hizmetler.OrderBy(h => h.Ad).Select(h => new HizmetOzetDto(h.Id, h.Ad)).ToList(),
        v.Musaitlikler
            .OrderBy(m => Gosterim.GunSirasi(m.Gun)).ThenBy(m => m.BaslangicSaati)
            .Select(m => new CalismaSaatiDto(Gosterim.GunAdi(m.Gun), m.BaslangicSaati, m.BitisSaati))
            .ToList());

    public static EvcilHayvanDto ToDto(this EvcilHayvan h) => new(
        h.Id, h.Ad, h.Tur, h.Irk, h.DogumTarihi, Gosterim.Yas(h.DogumTarihi), h.Kilo,
        h.FotografYolu, h.AsiKayitlari.Count);

    public static AsiDto ToDto(this AsiKaydi a) => new(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi, a.Not);

    public static AsiTakvimiDto ToDto(this AsiTakvimi t) => new(
        t.Hayvan.Id,
        t.Hayvan.Ad,
        t.Gecmis.Select(ToDto).ToList(),
        t.Yaklasan.Select(ToDto).ToList(),
        t.Geciken.Select(ToDto).ToList());

    public static RandevuDto ToDto(this Randevu r) => new(
        r.Id, r.BaslangicZamani, r.BitisZamani, r.SureDakika, r.Ucret, r.Durum,
        r.EvcilHayvanId, r.EvcilHayvan?.Ad,
        r.VeterinerId, r.Veteriner?.AdSoyad,
        r.HizmetId, r.Hizmet?.Ad,
        r.SahipNotu, r.MuayeneNotu, r.RedNedeni);
}
