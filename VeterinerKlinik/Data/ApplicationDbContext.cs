using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Data;

/// <summary>
/// Uygulamanın veritabanı bağlamı. Identity tablolarını (kullanıcılar, roller)
/// ve klinik tablolarını birlikte yönetir.
/// </summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<CalismaSaati> CalismaSaatleri => Set<CalismaSaati>();
    public DbSet<Hizmet> Hizmetler => Set<Hizmet>();
    public DbSet<UzmanlikAlani> UzmanlikAlanlari => Set<UzmanlikAlani>();
    public DbSet<Veteriner> Veterinerler => Set<Veteriner>();
    public DbSet<VeterinerMusaitlik> VeterinerMusaitlikleri => Set<VeterinerMusaitlik>();
    public DbSet<EvcilHayvan> EvcilHayvanlar => Set<EvcilHayvan>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();
    public DbSet<Randevu> Randevular => Set<Randevu>();
    public DbSet<ErisimAnahtari> ErisimAnahtarlari => Set<ErisimAnahtari>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity tablolarının yapılandırması için önce temel sınıf çağrılmalı
        base.OnModelCreating(builder);

        // SQLite decimal türünü desteklemez (metin olarak saklar, toplama/sıralama yapamaz).
        // Bu yüzden ücretleri veritabanında double (REAL) olarak saklıyoruz.
        builder.Entity<Hizmet>().Property(h => h.Ucret).HasConversion<double>();
        builder.Entity<Randevu>().Property(r => r.Ucret).HasConversion<double>();

        // Çoka-çok ilişkiler: EF Core ara tabloları otomatik oluşturur, biz sadece adlarını veriyoruz
        builder.Entity<Veteriner>()
            .HasMany(v => v.Uzmanliklar)
            .WithMany(u => u.Veterinerler)
            .UsingEntity(j => j.ToTable("VeterinerUzmanliklari"));

        builder.Entity<Veteriner>()
            .HasMany(v => v.Hizmetler)
            .WithMany(h => h.Veterinerler)
            .UsingEntity(j => j.ToTable("VeterinerHizmetleri"));

        // Veterinerin giriş hesabı silinirse veteriner kaydı kalır, bağlantı boşaltılır
        builder.Entity<Veteriner>()
            .HasOne(v => v.Kullanici)
            .WithMany()
            .HasForeignKey(v => v.KullaniciId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Entity<VeterinerMusaitlik>()
            .HasOne(m => m.Veteriner)
            .WithMany(v => v.Musaitlikler)
            .HasForeignKey(m => m.VeterinerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<EvcilHayvan>()
            .HasOne(e => e.Sahip)
            .WithMany(u => u.EvcilHayvanlar)
            .HasForeignKey(e => e.SahipId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<AsiKaydi>()
            .HasOne(a => a.EvcilHayvan)
            .WithMany(e => e.AsiKayitlari)
            .HasForeignKey(a => a.EvcilHayvanId)
            .OnDelete(DeleteBehavior.Cascade);

        // Randevusu olan veteriner veya hizmet silinemez (geçmiş kayıtlar ve ciro korunur)
        builder.Entity<Randevu>(r =>
        {
            r.HasOne(x => x.EvcilHayvan).WithMany(e => e.Randevular)
                .HasForeignKey(x => x.EvcilHayvanId).OnDelete(DeleteBehavior.Cascade);
            r.HasOne(x => x.Veteriner).WithMany(v => v.Randevular)
                .HasForeignKey(x => x.VeterinerId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne(x => x.Hizmet).WithMany(h => h.Randevular)
                .HasForeignKey(x => x.HizmetId).OnDelete(DeleteBehavior.Restrict);

            // Çakışma kontrolü "bu hekimin bu tarihteki randevuları" diye sorgulanacak
            r.HasIndex(x => new { x.VeterinerId, x.BaslangicZamani });
        });

        // Kullanıcı silinirse erişim anahtarları da silinir; her istekte özete göre arandığı için indeks
        builder.Entity<ErisimAnahtari>(a =>
        {
            a.HasOne(x => x.Kullanici).WithMany()
                .HasForeignKey(x => x.KullaniciId).OnDelete(DeleteBehavior.Cascade);
            a.HasIndex(x => x.Ozet).IsUnique();
        });

        BaslangicVerileriniEkle(builder);
    }

    /// <summary>
    /// Migration ile birlikte veritabanına eklenen başlangıç verileri.
    /// </summary>
    private static void BaslangicVerileriniEkle(ModelBuilder builder)
    {
        builder.Entity<UzmanlikAlani>().HasData(
            new UzmanlikAlani { Id = 1, Ad = "Küçük Hayvan" },
            new UzmanlikAlani { Id = 2, Ad = "Egzotik Hayvan" },
            new UzmanlikAlani { Id = 3, Ad = "Cerrahi" },
            new UzmanlikAlani { Id = 4, Ad = "Dermatoloji" },
            new UzmanlikAlani { Id = 5, Ad = "Diş Hekimliği" });

        builder.Entity<Hizmet>().HasData(
            new Hizmet { Id = 1, Ad = "Genel Muayene", SureDakika = 30, Ucret = 750m, Aciklama = "Genel sağlık kontrolü" },
            new Hizmet { Id = 2, Ad = "Aşı Uygulaması", SureDakika = 15, Ucret = 500m, Aciklama = "Karma, kuduz, iç-dış parazit vb." },
            new Hizmet { Id = 3, Ad = "Kısırlaştırma", SureDakika = 120, Ucret = 6000m, Aciklama = "Kısırlaştırma operasyonu" },
            new Hizmet { Id = 4, Ad = "Diş Temizliği", SureDakika = 60, Ucret = 2500m, Aciklama = "Diş taşı temizliği" },
            new Hizmet { Id = 5, Ad = "Tıraş ve Bakım", SureDakika = 45, Ucret = 900m, Aciklama = "Tüy tıraşı, tırnak kesimi, banyo" });

        // Pazartesi-Cuma 09:00-18:00, Cumartesi 10:00-15:00, Pazar kapalı
        var acilis = new TimeOnly(9, 0);
        var kapanis = new TimeOnly(18, 0);
        builder.Entity<CalismaSaati>().HasData(
            new CalismaSaati { Id = 1, Gun = DayOfWeek.Monday, AcilisSaati = acilis, KapanisSaati = kapanis },
            new CalismaSaati { Id = 2, Gun = DayOfWeek.Tuesday, AcilisSaati = acilis, KapanisSaati = kapanis },
            new CalismaSaati { Id = 3, Gun = DayOfWeek.Wednesday, AcilisSaati = acilis, KapanisSaati = kapanis },
            new CalismaSaati { Id = 4, Gun = DayOfWeek.Thursday, AcilisSaati = acilis, KapanisSaati = kapanis },
            new CalismaSaati { Id = 5, Gun = DayOfWeek.Friday, AcilisSaati = acilis, KapanisSaati = kapanis },
            new CalismaSaati { Id = 6, Gun = DayOfWeek.Saturday, AcilisSaati = new TimeOnly(10, 0), KapanisSaati = new TimeOnly(15, 0) },
            new CalismaSaati { Id = 7, Gun = DayOfWeek.Sunday, AcilisSaati = acilis, KapanisSaati = kapanis, KapaliMi = true });
    }
}
