using System.ComponentModel.DataAnnotations;

namespace HospitalRegistry.Models;

// ===== Класи-сутності. Кожен клас = одна таблиця в БД =====

/// <summary>Лікарня (таблиця Hospitals)</summary>
public class Hospital
{
    public int Id { get; set; }

    [Display(Name = "Назва")]
    [Required(ErrorMessage = "Вкажіть назву")]
    [StringLength(200)]
    public string Name { get; set; } = "";

    [Display(Name = "Адреса")]
    [Required(ErrorMessage = "Вкажіть адресу")]
    [StringLength(300)]
    public string Address { get; set; } = "";

    [Display(Name = "Район")]
    [Required(ErrorMessage = "Вкажіть район")]
    [StringLength(100)]
    public string District { get; set; } = "";

    [Display(Name = "Телефон")]
    [Required(ErrorMessage = "Вкажіть телефон")]
    [StringLength(20)]
    public string Phone { get; set; } = "";

    public List<Department> Departments { get; set; } = new();
}

/// <summary>Відділення лікарні (таблиця Departments)</summary>
public class Department
{
    public int Id { get; set; }

    [Display(Name = "Лікарня")]
    public int HospitalId { get; set; }
    public Hospital? Hospital { get; set; }

    [Display(Name = "Назва відділення")]
    [Required(ErrorMessage = "Вкажіть назву")]
    [StringLength(150)]
    public string Name { get; set; } = "";

    public List<Doctor> Doctors { get; set; } = new();
}

/// <summary>Спеціальність лікаря (довідник Specialties)</summary>
public class Specialty
{
    public int Id { get; set; }

    [Display(Name = "Спеціальність")]
    [Required(ErrorMessage = "Вкажіть назву")]
    [StringLength(100)]
    public string Name { get; set; } = "";

    public List<Doctor> Doctors { get; set; } = new();
}

/// <summary>Лікар та його графік роботи (таблиця Doctors)</summary>
public class Doctor
{
    public int Id { get; set; }

    [Display(Name = "Відділення")]
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }

    [Display(Name = "Спеціальність")]
    public int SpecialtyId { get; set; }
    public Specialty? Specialty { get; set; }

    [Display(Name = "ПІБ")]
    [Required(ErrorMessage = "Вкажіть ПІБ")]
    [StringLength(150)]
    public string FullName { get; set; } = "";

    [Display(Name = "Кабінет")]
    [StringLength(20)]
    public string? Room { get; set; }

    [Display(Name = "Початок роботи")]
    public TimeSpan WorkStart { get; set; } = new TimeSpan(8, 0, 0);

    [Display(Name = "Кінець роботи")]
    public TimeSpan WorkEnd { get; set; } = new TimeSpan(14, 0, 0);

    [Display(Name = "Тривалість прийому, хв")]
    [Range(10, 60, ErrorMessage = "Від 10 до 60 хвилин")]
    public int SlotMinutes { get; set; } = 20;

    [Display(Name = "Працює")]
    public bool IsActive { get; set; } = true;
}

/// <summary>Пацієнт (таблиця Patients)</summary>
public class Patient
{
    public int Id { get; set; }

    [Display(Name = "ПІБ")]
    [Required(ErrorMessage = "Вкажіть ПІБ")]
    [StringLength(150)]
    public string FullName { get; set; } = "";

    [Display(Name = "Дата народження")]
    [DataType(DataType.Date)]
    public DateTime BirthDate { get; set; } = new DateTime(1990, 1, 1);

    [Display(Name = "Телефон")]
    [Required(ErrorMessage = "Вкажіть телефон")]
    [RegularExpression(@"^\+380\d{9}$", ErrorMessage = "Формат: +380XXXXXXXXX")]
    public string Phone { get; set; } = "+380";

    [Display(Name = "РНОКПП")]
    [RegularExpression(@"^\d{10}$", ErrorMessage = "РНОКПП – це 10 цифр")]
    public string? TaxId { get; set; }

    [Display(Name = "E-mail")]
    [EmailAddress(ErrorMessage = "Невірний e-mail")]
    [StringLength(150)]
    public string? Email { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<Appointment> Appointments { get; set; } = new();
}

/// <summary>Статус запису (довідник AppointmentStatuses)</summary>
public class AppointmentStatus
{
    public byte Id { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>Запис на прийом (таблиця Appointments)</summary>
public class Appointment
{
    public int Id { get; set; }

    public int PatientId { get; set; }
    public Patient? Patient { get; set; }

    public int DoctorId { get; set; }
    public Doctor? Doctor { get; set; }

    [Display(Name = "Дата і час")]
    public DateTime StartTime { get; set; }

    public byte StatusId { get; set; } = Statuses.Planned;
    public AppointmentStatus? Status { get; set; }

    [Display(Name = "Причина звернення")]
    [StringLength(300)]
    public string? Reason { get; set; }

    [Display(Name = "Примітка")]
    [StringLength(300)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Період відсутності лікаря (таблиця DoctorAbsences)</summary>
public class DoctorAbsence
{
    public int Id { get; set; }

    [Display(Name = "Лікар")]
    public int DoctorId { get; set; }
    public Doctor? Doctor { get; set; }

    [Display(Name = "З")]
    [DataType(DataType.Date)]
    public DateTime DateFrom { get; set; } = DateTime.Today;

    [Display(Name = "По")]
    [DataType(DataType.Date)]
    public DateTime DateTo { get; set; } = DateTime.Today;

    [Display(Name = "Причина")]
    public string Reason { get; set; } = "Лікарняний";

    [Display(Name = "Лікар, що заміщує")]
    public int? SubstituteDoctorId { get; set; }
    public Doctor? SubstituteDoctor { get; set; }
}

/// <summary>Користувач системи (таблиця Users)</summary>
public class User
{
    public int Id { get; set; }
    public string Login { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Patient;

    public int? PatientId { get; set; }      // для ролі Patient
    public Patient? Patient { get; set; }

    public int? DoctorId { get; set; }       // для ролі Doctor
    public Doctor? Doctor { get; set; }

    public int? HospitalId { get; set; }     // для ролі Registrar
    public Hospital? Hospital { get; set; }
}
