namespace VeterinerKlinik.Models;

/// <summary>
/// Sistemdeki rol adları. Rol adlarını her yerde elle yazmak yerine buradan kullanırız,
/// böylece yazım hatası yapma riski olmaz. Örn: [Authorize(Roles = Roller.Admin)]
/// </summary>
public static class Roller
{
    public const string Admin = "Admin";
    public const string Veteriner = "Veteriner";
    public const string Uye = "Uye";

    public static readonly string[] Tumu = [Admin, Veteriner, Uye];
}
