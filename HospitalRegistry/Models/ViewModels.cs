using System.ComponentModel.DataAnnotations;

namespace HospitalRegistry.Models;

// ===== Моделі для сторінок (не таблиці БД) =====

public class LoginVm
{
    [Display(Name = "Логін")]
    [Required(ErrorMessage = "Вкажіть логін")]
    public string Login { get; set; } = "";

    [Display(Name = "Пароль")]
    [Required(ErrorMessage = "Вкажіть пароль")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class RegisterVm
{
    [Display(Name = "ПІБ")]
    [Required(ErrorMessage = "Вкажіть ПІБ")]
    [StringLength(150)]
    public string FullName { get; set; } = "";

    [Display(Name = "Дата народження")]
    [DataType(DataType.Date)]
    public DateTime BirthDate { get; set; } = new DateTime(2000, 1, 1);

    [Display(Name = "Телефон")]
    [Required(ErrorMessage = "Вкажіть телефон")]
    [RegularExpression(@"^\+380\d{9}$", ErrorMessage = "Формат: +380XXXXXXXXX")]
    public string Phone { get; set; } = "+380";

    [Display(Name = "РНОКПП (ідентифікаційний код)")]
    [Required(ErrorMessage = "Вкажіть РНОКПП")]
    [RegularExpression(@"^\d{10}$", ErrorMessage = "РНОКПП – це 10 цифр")]
    public string TaxId { get; set; } = "";

    [Display(Name = "E-mail")]
    [EmailAddress(ErrorMessage = "Невірний e-mail")]
    public string? Email { get; set; }

    [Display(Name = "Логін")]
    [Required(ErrorMessage = "Вкажіть логін")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "Від 3 до 50 символів")]
    public string Login { get; set; } = "";

    [Display(Name = "Пароль")]
    [Required(ErrorMessage = "Вкажіть пароль")]
    [StringLength(50, MinimumLength = 6, ErrorMessage = "Мінімум 6 символів")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";
}

/// <summary>Сторінка запису на прийом</summary>
public class BookVm
{
    public Doctor Doctor { get; set; } = null!;
    public DateTime Date { get; set; }
    public List<DateTime> FreeSlots { get; set; } = new();
    public string? DayMessage { get; set; }          // чому немає слотів
    public DateTime? NearestDate { get; set; }        // найближча дата з вільними слотами
    public List<Doctor> Alternatives { get; set; } = new(); // інші лікарі тієї ж спеціальності
    public int? PatientId { get; set; }               // заповнюється, коли записує реєстратор
    public string? PatientName { get; set; }
    public int? RescheduleId { get; set; }            // заповнюється при перенесенні наявного запису
    public DateTime? OldStart { get; set; }           // час, з якого переносимо
}

/// <summary>Рядок таблиці завантаженості</summary>
public class WorkloadRow
{
    public int DoctorId { get; set; }
    public string Doctor { get; set; } = "";
    public string Specialty { get; set; } = "";
    public string Department { get; set; } = "";
    public string Hospital { get; set; } = "";
    public int HospitalId { get; set; }
    public int Slots { get; set; }       // скільки всього слотів за період
    public int Booked { get; set; }      // скільки зайнято
    public int AbsentDays { get; set; }  // робочих днів відсутності
    public double Percent => Slots == 0 ? 0 : Math.Round(100.0 * Booked / Slots, 1);
}

/// <summary>Дашборд завантаженості</summary>
public class DashboardVm
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public int? HospitalId { get; set; }
    public List<Hospital> Hospitals { get; set; } = new();
    public List<WorkloadRow> Doctors { get; set; } = new();
    public List<WorkloadRow> ByHospital { get; set; } = new();
    public List<WorkloadRow> ByDepartment { get; set; } = new();
    public List<DoctorAbsence> AbsentToday { get; set; } = new();
    public double Overloaded { get; set; }    // поріг з налаштувань (OverloadedPercent)
    public double Underloaded { get; set; }   // поріг з налаштувань (UnderloadedPercent)
}

/// <summary>Звіти</summary>
public class ReportsVm
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public int Total { get; set; }
    public Dictionary<string, int> ByStatus { get; set; } = new();
    public double NoShowPercent { get; set; }
    public List<(DateTime Day, int Count)> ByDay { get; set; } = new();
    public List<WorkloadRow> TopDoctors { get; set; } = new();
    public List<(string Patient, string Phone, int Total, int NoShows)> NoShowPatients { get; set; } = new();
}

/// <summary>Перенесення запису на іншого лікаря</summary>
public class TransferVm
{
    public Appointment Appointment { get; set; } = null!;
    public DateTime Date { get; set; }
    public List<(Doctor Doctor, List<DateTime> Slots)> Options { get; set; } = new();
}

/// <summary>Створення облікового запису персоналу</summary>
public class StaffUserVm
{
    [Display(Name = "Логін")]
    [Required(ErrorMessage = "Вкажіть логін")]
    [StringLength(50, MinimumLength = 3)]
    public string Login { get; set; } = "";

    [Display(Name = "Пароль")]
    [Required(ErrorMessage = "Вкажіть пароль")]
    [StringLength(50, MinimumLength = 6, ErrorMessage = "Мінімум 6 символів")]
    public string Password { get; set; } = "";

    [Display(Name = "Роль")]
    public string Role { get; set; } = Roles.Registrar;

    [Display(Name = "Лікарня (для реєстратора)")]
    public int? HospitalId { get; set; }

    [Display(Name = "Лікар (для ролі лікаря)")]
    public int? DoctorId { get; set; }
}
