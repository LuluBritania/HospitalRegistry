using HospitalRegistry.Data;
using HospitalRegistry.Models;
using HospitalRegistry.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HospitalRegistry.Controllers;

/// <summary>UC-13 Довідники (лікарні, відділення, спеціальності, лікарі), UC-14 Користувачі</summary>
[Authorize(Roles = Roles.Admin)]
public class AdminController : Controller
{
    private readonly AppDbContext _db;
    private readonly ScheduleService _schedule;
    private readonly RegistrySettings _cfg;

    public AdminController(AppDbContext db, ScheduleService schedule, IOptions<RegistrySettings> settings)
    {
        _cfg = settings.Value;
        _db = db;
        _schedule = schedule;
    }

    // ===================== Лікарні =====================

    public IActionResult Hospitals() =>
        View(_db.Hospitals.Include(h => h.Departments).OrderBy(h => h.Name).ToList());

    [HttpGet]
    public IActionResult HospitalEdit(int? id) =>
        View(id == null ? new Hospital() : _db.Hospitals.Find(id) ?? new Hospital());

    [HttpPost]
    public IActionResult HospitalEdit(Hospital model)
    {
        if (_db.Hospitals.Any(h => h.Name == model.Name && h.Id != model.Id))
            ModelState.AddModelError(nameof(model.Name), "Лікарня з такою назвою вже є.");
        ModelState.Remove(nameof(model.Departments));
        if (!ModelState.IsValid) return View(model);

        if (model.Id == 0) _db.Hospitals.Add(model);
        else _db.Hospitals.Update(model);
        _db.SaveChanges();
        TempData["Ok"] = "Лікарню збережено.";
        return RedirectToAction(nameof(Hospitals));
    }

    [HttpPost]
    public IActionResult HospitalDelete(int id)
    {
        // Заборона видалення, якщо є пов'язані дані (таблиця 2.3 ТЗ)
        if (_db.Departments.Any(d => d.HospitalId == id) || _db.Users.Any(u => u.HospitalId == id))
            TempData["Error"] = "Не можна видалити лікарню: до неї прив'язані відділення або реєстратори.";
        else
        {
            var h = _db.Hospitals.Find(id);
            if (h != null) { _db.Hospitals.Remove(h); _db.SaveChanges(); TempData["Ok"] = "Лікарню видалено."; }
        }
        return RedirectToAction(nameof(Hospitals));
    }

    // ===================== Відділення =====================

    public IActionResult Departments() =>
        View(_db.Departments.Include(d => d.Hospital).Include(d => d.Doctors)
            .OrderBy(d => d.Hospital!.Name).ThenBy(d => d.Name).ToList());

    [HttpGet]
    public IActionResult DepartmentEdit(int? id)
    {
        ViewBag.Hospitals = _db.Hospitals.OrderBy(h => h.Name).ToList();
        return View(id == null ? new Department() : _db.Departments.Find(id) ?? new Department());
    }

    [HttpPost]
    public IActionResult DepartmentEdit(Department model)
    {
        if (_db.Departments.Any(d => d.HospitalId == model.HospitalId && d.Name == model.Name && d.Id != model.Id))
            ModelState.AddModelError(nameof(model.Name), "У цій лікарні вже є таке відділення.");
        ModelState.Remove(nameof(model.Doctors));
        ModelState.Remove(nameof(model.Hospital));
        if (!ModelState.IsValid)
        {
            ViewBag.Hospitals = _db.Hospitals.OrderBy(h => h.Name).ToList();
            return View(model);
        }

        if (model.Id == 0) _db.Departments.Add(model);
        else _db.Departments.Update(model);
        _db.SaveChanges();
        TempData["Ok"] = "Відділення збережено.";
        return RedirectToAction(nameof(Departments));
    }

    [HttpPost]
    public IActionResult DepartmentDelete(int id)
    {
        if (_db.Doctors.Any(d => d.DepartmentId == id))
            TempData["Error"] = "Не можна видалити відділення: у ньому є лікарі. Спочатку перенесіть або деактивуйте їх.";
        else
        {
            var d = _db.Departments.Find(id);
            if (d != null) { _db.Departments.Remove(d); _db.SaveChanges(); TempData["Ok"] = "Відділення видалено."; }
        }
        return RedirectToAction(nameof(Departments));
    }

    // ===================== Спеціальності =====================

    public IActionResult Specialties() =>
        View(_db.Specialties.Include(s => s.Doctors).OrderBy(s => s.Name).ToList());

    [HttpPost]
    public IActionResult SpecialtyAdd(string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) TempData["Error"] = "Вкажіть назву спеціальності.";
        else if (_db.Specialties.Any(s => s.Name == name)) TempData["Error"] = "Така спеціальність уже є.";
        else
        {
            _db.Specialties.Add(new Specialty { Name = name });
            _db.SaveChanges();
            TempData["Ok"] = "Спеціальність додано.";
        }
        return RedirectToAction(nameof(Specialties));
    }

    [HttpPost]
    public IActionResult SpecialtyDelete(int id)
    {
        if (_db.Doctors.Any(d => d.SpecialtyId == id))
            TempData["Error"] = "Не можна видалити спеціальність: є лікарі з цією спеціальністю.";
        else
        {
            var s = _db.Specialties.Find(id);
            if (s != null) { _db.Specialties.Remove(s); _db.SaveChanges(); TempData["Ok"] = "Спеціальність видалено."; }
        }
        return RedirectToAction(nameof(Specialties));
    }

    // ===================== Лікарі =====================

    public IActionResult Doctors(int? hospitalId)
    {
        ViewBag.Hospitals = _db.Hospitals.OrderBy(h => h.Name).ToList();
        ViewBag.HospitalId = hospitalId;
        var query = _db.Doctors
            .Include(d => d.Specialty)
            .Include(d => d.Department!).ThenInclude(dep => dep.Hospital)
            .AsQueryable();
        if (hospitalId != null) query = query.Where(d => d.Department!.HospitalId == hospitalId);
        return View(query.OrderByDescending(d => d.IsActive).ThenBy(d => d.FullName).ToList());
    }

    private void FillDoctorLists()
    {
        ViewBag.Departments = _db.Departments.Include(d => d.Hospital).OrderBy(d => d.Hospital!.Name).ThenBy(d => d.Name).ToList();
        ViewBag.Specialties = _db.Specialties.OrderBy(s => s.Name).ToList();
    }

    [HttpGet]
    public IActionResult DoctorEdit(int? id)
    {
        FillDoctorLists();
        // Для нового лікаря тривалість прийому береться з налаштувань (DefaultSlotMinutes)
        var newDoctor = new Doctor { SlotMinutes = _cfg.DefaultSlotMinutes };
        return View(id == null ? newDoctor : _db.Doctors.Find(id) ?? newDoctor);
    }

    [HttpPost]
    public IActionResult DoctorEdit(Doctor model)
    {
        if (model.WorkEnd <= model.WorkStart)
            ModelState.AddModelError(nameof(model.WorkEnd), "Кінець роботи має бути пізніше за початок.");
        ModelState.Remove(nameof(model.Department));
        ModelState.Remove(nameof(model.Specialty));
        if (!ModelState.IsValid)
        {
            FillDoctorLists();
            return View(model);
        }

        if (model.Id == 0)
        {
            model.IsActive = true;
            _db.Doctors.Add(model);
            _db.SaveChanges();
            TempData["Ok"] = "Лікаря додано.";
        }
        else
        {
            var d = _db.Doctors.Find(model.Id);
            if (d == null) return NotFound();
            bool scheduleChanged = d.WorkStart != model.WorkStart || d.WorkEnd != model.WorkEnd || d.SlotMinutes != model.SlotMinutes;

            d.FullName = model.FullName;
            d.DepartmentId = model.DepartmentId;
            d.SpecialtyId = model.SpecialtyId;
            d.Room = model.Room;
            d.WorkStart = model.WorkStart;
            d.WorkEnd = model.WorkEnd;
            d.SlotMinutes = model.SlotMinutes;
            _db.SaveChanges();

            // Зміна графіка: записи, що випали з нового графіка, потребують перенесення
            int moved = scheduleChanged
                ? _schedule.MarkFutureForTransfer(d, "Змінено графік роботи лікаря", onlyOutsideSchedule: true)
                : 0;
            TempData["Ok"] = moved > 0
                ? $"Дані лікаря збережено. {moved} запис(ів) не вписуються в новий графік і потребують перенесення."
                : "Дані лікаря збережено.";
        }
        return RedirectToAction(nameof(Doctors));
    }

    /// <summary>Звільнення: лікар не видаляється, а стає неактивним</summary>
    [HttpPost]
    public IActionResult DoctorDeactivate(int id)
    {
        var d = _db.Doctors.Find(id);
        if (d == null) return NotFound();
        d.IsActive = false;
        _db.SaveChanges();
        int moved = _schedule.MarkFutureForTransfer(d, "Лікар більше не працює в закладі", onlyOutsideSchedule: false);
        TempData["Ok"] = $"Лікаря деактивовано. {moved} майбутніх запис(ів) потребують перенесення.";
        return RedirectToAction(nameof(Doctors));
    }

    [HttpPost]
    public IActionResult DoctorActivate(int id)
    {
        var d = _db.Doctors.Find(id);
        if (d != null) { d.IsActive = true; _db.SaveChanges(); TempData["Ok"] = "Лікаря знову активовано."; }
        return RedirectToAction(nameof(Doctors));
    }

    // ===================== Користувачі =====================

    public IActionResult Users()
    {
        ViewBag.Hospitals = _db.Hospitals.OrderBy(h => h.Name).ToList();
        ViewBag.DoctorList = _db.Doctors.Where(d => d.IsActive).OrderBy(d => d.FullName).ToList();
        var users = _db.Users.Include(u => u.Patient).Include(u => u.Doctor).Include(u => u.Hospital)
            .OrderBy(u => u.Role).ThenBy(u => u.Login).ToList();
        return View(users);
    }

    [HttpPost]
    public IActionResult UserCreate(StaffUserVm vm)
    {
        string? error = null;
        if (!ModelState.IsValid) error = "Перевірте логін (від 3 символів) та пароль (від 6 символів).";
        else if (_db.Users.Any(u => u.Login == vm.Login)) error = "Такий логін уже зайнятий.";
        else if (vm.Role == Roles.Registrar && vm.HospitalId == null) error = "Для реєстратора оберіть лікарню.";
        else if (vm.Role == Roles.Doctor && vm.DoctorId == null) error = "Для лікаря оберіть запис лікаря.";
        else if (vm.Role != Roles.Registrar && vm.Role != Roles.Doctor && vm.Role != Roles.Admin) error = "Невідома роль.";

        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Users));
        }

        var user = new User
        {
            Login = vm.Login.Trim(),
            Role = vm.Role,
            HospitalId = vm.Role == Roles.Registrar ? vm.HospitalId : null,
            DoctorId = vm.Role == Roles.Doctor ? vm.DoctorId : null
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, vm.Password);
        _db.Users.Add(user);
        _db.SaveChanges();
        TempData["Ok"] = $"Користувача {user.Login} створено.";
        return RedirectToAction(nameof(Users));
    }

    /// <summary>Призначення ролі існуючому користувачу персоналу (UC-14)</summary>
    [HttpPost]
    public IActionResult UserChangeRole(int id, string role, int? hospitalId, int? doctorId)
    {
        var user = _db.Users.Find(id);
        if (user == null) return NotFound();

        string? error = null;
        if (user.Role == Roles.Patient) error = "Роль пацієнта не змінюється: обліковий запис прив'язаний до картки пацієнта.";
        else if (user.Login == User.Identity?.Name) error = "Не можна змінити роль самому собі – інакше можна залишитися без адміністратора.";
        else if (role != Roles.Registrar && role != Roles.Doctor && role != Roles.Admin) error = "Невідома роль.";
        else if (role == Roles.Registrar && hospitalId == null) error = "Для реєстратора оберіть лікарню.";
        else if (role == Roles.Doctor && doctorId == null) error = "Для лікаря оберіть запис лікаря.";

        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Users));
        }

        user.Role = role;
        user.HospitalId = role == Roles.Registrar ? hospitalId : null;
        user.DoctorId = role == Roles.Doctor ? doctorId : null;
        _db.SaveChanges();
        TempData["Ok"] = $"Користувачу {user.Login} призначено роль «{Roles.Name(role)}». Зміни діють після його наступного входу.";
        return RedirectToAction(nameof(Users));
    }

    /// <summary>«Забув пароль»: адміністратор встановлює тимчасовий пароль</summary>
    [HttpPost]
    public IActionResult ResetPassword(int id)
    {
        var user = _db.Users.Find(id);
        if (user == null) return NotFound();
        var temp = "tmp" + Random.Shared.Next(100000, 999999);
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, temp);
        _db.SaveChanges();
        TempData["Ok"] = $"Тимчасовий пароль для {user.Login}: {temp} — передайте його користувачу.";
        return RedirectToAction(nameof(Users));
    }

    // ===================== Резервне копіювання =====================

    [HttpGet]
    public IActionResult Backup()
    {
        ViewBag.Folder = BackupFolder();
        return View();
    }

    /// <summary>Створює повну резервну копію БД (.bak) засобами MS SQL Server</summary>
    [HttpPost]
    public IActionResult BackupCreate()
    {
        var dbName = _db.Database.GetDbConnection().Database;
        var file = $"{dbName}_{DateTime.Now:yyyy-MM-dd_HH-mm}.bak";
        try
        {
            // Без шляху SQL Server кладе файл у свою стандартну папку резервних копій
            _db.Database.ExecuteSqlRaw($"BACKUP DATABASE [{dbName}] TO DISK = N'{file}' WITH INIT, NAME = N'Повна резервна копія {dbName}'");
            TempData["Ok"] = $"Резервну копію створено: {BackupFolder()}\\{file}";
        }
        catch (Exception ex)
        {
            TempData["Error"] = "Не вдалося створити резервну копію: " + ex.Message;
        }
        return RedirectToAction(nameof(Backup));
    }

    /// <summary>Стандартна папка резервних копій екземпляра SQL Server</summary>
    private string BackupFolder()
    {
        try
        {
            return _db.Database
                .SqlQueryRaw<string>("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(400)) AS Value")
                .AsEnumerable().FirstOrDefault() ?? "(стандартна папка SQL Server)";
        }
        catch
        {
            return "(стандартна папка SQL Server)";
        }
    }
}
