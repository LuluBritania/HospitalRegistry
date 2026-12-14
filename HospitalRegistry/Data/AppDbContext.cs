using HospitalRegistry.Models;
using Microsoft.EntityFrameworkCore;

namespace HospitalRegistry.Data;

/// <summary>
/// Контекст бази даних Entity Framework Core.
/// Кожна властивість DbSet = таблиця в БД HospitalRegistry.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Hospital> Hospitals => Set<Hospital>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<AppointmentStatus> AppointmentStatuses => Set<AppointmentStatus>();
    public DbSet<DoctorAbsence> DoctorAbsences => Set<DoctorAbsence>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Hospital>().HasIndex(h => h.Name).IsUnique();

        mb.Entity<Department>().HasIndex(d => new { d.HospitalId, d.Name }).IsUnique();

        mb.Entity<Specialty>().HasIndex(s => s.Name).IsUnique();

        mb.Entity<Doctor>(e =>
        {
            e.Property(d => d.WorkStart).HasColumnType("time(0)");
            e.Property(d => d.WorkEnd).HasColumnType("time(0)");
        });

        mb.Entity<Patient>(e =>
        {
            e.Property(p => p.Phone).HasMaxLength(13);
            e.HasIndex(p => p.Phone).IsUnique();
            e.Property(p => p.TaxId).HasMaxLength(10);
            e.HasIndex(p => p.TaxId).IsUnique().HasFilter("[TaxId] IS NOT NULL");
            e.Property(p => p.BirthDate).HasColumnType("date");
        });

        mb.Entity<AppointmentStatus>(e =>
        {
            e.Property(s => s.Id).ValueGeneratedNever();  // коди 1–5 задаються вручну
            e.Property(s => s.Name).HasMaxLength(40);
        });

        mb.Entity<Appointment>(e =>
        {
            e.Property(a => a.StartTime).HasColumnType("datetime2(0)");
            // Один активний запис на один слот лікаря
            e.HasIndex(a => new { a.DoctorId, a.StartTime })
             .IsUnique()
             .HasFilter("[StatusId] IN (1, 2, 4)")
             .HasDatabaseName("UX_Appointments_Doctor_Slot");
        });

        mb.Entity<DoctorAbsence>(e =>
        {
            e.Property(a => a.DateFrom).HasColumnType("date");
            e.Property(a => a.DateTo).HasColumnType("date");
            e.Property(a => a.Reason).HasMaxLength(30);
            e.HasOne(a => a.Doctor).WithMany().HasForeignKey(a => a.DoctorId);
            e.HasOne(a => a.SubstituteDoctor).WithMany().HasForeignKey(a => a.SubstituteDoctorId);
        });

        mb.Entity<User>(e =>
        {
            e.Property(u => u.Login).HasMaxLength(50);
            e.Property(u => u.Role).HasMaxLength(20);
            e.HasIndex(u => u.Login).IsUnique();
        });

        // Заборона каскадного видалення: не можна видалити лікарню, лікаря тощо,
        // якщо до них прив'язані дані (ON DELETE NO ACTION у скрипті БД)
        foreach (var fk in mb.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
