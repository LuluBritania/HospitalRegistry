using HospitalRegistry.Data;
using HospitalRegistry.Models;
using HospitalRegistry.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HospitalRegistry.Controllers;

/// <summary>
/// Робоче місце реєстратора (у межах своєї лікарні):
/// UC-07 картотека, UC-09 статуси, UC-10 відсутність лікаря, UC-11 перенесення.
/// </summary>
[Authorize(Roles = Roles.Registrar)]
public class RegistryController : Controller
{
    private readonly AppDbContext _db;
    private readonly ScheduleService _schedule;
    private readonly RegistrySettings _cfg;

    public RegistryController(AppDbContext db, ScheduleService schedule, IOptions<RegistrySettings> settings)
    {
        _cfg = settings.Value;
        _db = db;
        _schedule = schedule;
    }

    private int HospitalId => User.HospitalId() ?? 0;

    private List<Doctor> HospitalDoctors(bool onlyActive = true) => _db.Doctors
        .Include(d => d.Specialty)
        .Include(d => d.Department)
        .Where(d => d.Department!.HospitalId == HospitalId && (!onlyActive || d.IsActive))
        .OrderBy(d => d.FullName)
        .ToList();

    /// <summary>Записи лікарні на день + кнопки зміни статусу</summary>
    public IActionResult Index(DateTime? date, int? doctorId, byte? statusId)
    {
        var day = date?.Date ?? DateTime.Today;
        var next = day.AddDays(1);

        var query = _db.Appointments
            .Include(a => a.Patient)
            .Include(a => a.Doctor!).ThenInclude(d => d.Specialty)
            .Where(a => a.Doctor!.Department!.HospitalId == HospitalId && a.StartTime >= day && a.StartTime < next);
        if (doctorId != null) query = query.Where(a => a.DoctorId == doctorId);
        if (statusId != null) query = query.Where(a => a.StatusId == statusId);

        ViewBag.Date = day;
        ViewBag.DoctorId = doctorId;
        ViewBag.StatusId = statusId;
        ViewBag.Doctors = HospitalDoctors(false);
        ViewBag.Hospital = _db.Hospitals.Find(HospitalId)?.Name;
        ViewBag.NeedTransfer = _db.Appointments.Count(a => a.StatusId == Statuses.NeedsTransfer
                                                           && a.Doctor!.Department!.HospitalId == HospitalId);
        return View(query.OrderBy(a => a.StartTime).ThenBy(a => a.Doctor!.FullName).ToList());
    }

    /// <summary>UC-09: зміна статусу (Виконано / Неявка / Скасовано)</summary>
    [HttpPost]
    public IActionResult SetStatus(int id, byte statusId, DateTime? date)
    {
        var a = _db.Appointments.Include(x => x.Doctor!).ThenInclude(d => d.Department)
            .FirstOrDefault(x => x.Id == id && x.Doctor!.Department!.HospitalId == HospitalId);
        if (a == null) return NotFound();

        if (statusId == Statuses.Planned)
        {
            // Скасування власної помилкової дії: повернути запис у «Заплановано»
            var error = _schedule.RevertToPlanned(a);
            if (error != null) TempData["Error"] = error;
            else TempData["Ok"] = "Статус запису повернуто: «Заплановано».";
        }
        else if (statusId == Statuses.Cancelled)
        {
            var error = _schedule.Cancel(a, byPatient: false);
            if (error != null) TempData["Error"] = error;
        }
        else if (statusId == Statuses.Done || statusId == Statuses.NoShow)
        {
            if (a.StatusId != Statuses.Planned)
                TempData["Error"] = "Змінити можна лише запланований запис.";
            else if (a.StartTime > DateTime.Now)
                TempData["Error"] = "Прийом ще не настав.";
            else
            {
                a.StatusId = statusId;
                _db.SaveChanges();
            }
        }
        return RedirectToAction(nameof(Index), new { date = (date ?? a.StartTime).ToString("yyyy-MM-dd") });
    }

    // ---------- Картотека пацієнтів ----------

    public IActionResult Patients(string? q)
    {
        var query = _db.Patients.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(p => p.FullName.Contains(q) || p.Phone.Contains(q) || (p.TaxId != null && p.TaxId.Contains(q)));
        ViewBag.Q = q;
        return View(query.OrderBy(p => p.FullName).Take(100).ToList());
    }

    [HttpGet]
    public IActionResult PatientEdit(int? id)
    {
        if (id == null) return View(new Patient());
        var p = _db.Patients.Find(id);
        return p == null ? NotFound() : View(p);
    }

    [HttpPost]
    public IActionResult PatientEdit(Patient model)
    {
        if (model.BirthDate.Date > DateTime.Today)
            ModelState.AddModelError(nameof(model.BirthDate), "Дата народження не може бути в майбутньому.");
        if (TaxIdValidator.HasFormat(model.TaxId))
        {
            var taxError = PatientChecks.TaxIdError(model.TaxId, model.BirthDate);
            if (taxError != null)
                ModelState.AddModelError(nameof(model.TaxId), taxError);
            else if (_db.Patients.Any(p => p.TaxId == model.TaxId && p.Id != model.Id))
                ModelState.AddModelError(nameof(model.TaxId), "Пацієнт з таким РНОКПП уже є в картотеці.");
        }
        else if (string.IsNullOrEmpty(model.TaxId)) model.TaxId = null;
        if (_db.Patients.Any(p => p.Phone == model.Phone && p.Id != model.Id))
            ModelState.AddModelError(nameof(model.Phone), "Пацієнт з таким телефоном уже є в картотеці.");
        ModelState.Remove(nameof(model.Appointments));
        if (!ModelState.IsValid) return View(model);

        if (model.Id == 0)
        {
            model.CreatedAt = DateTime.Now;
            _db.Patients.Add(model);
        }
        else
        {
            var p = _db.Patients.Find(model.Id);
            if (p == null) return NotFound();
            p.FullName = model.FullName;
            p.BirthDate = model.BirthDate;
            p.Phone = model.Phone;
            p.Email = model.Email;
            p.TaxId = model.TaxId;
        }
        _db.SaveChanges();
        TempData["Ok"] = "Картку пацієнта збережено.";
        return RedirectToAction(nameof(PatientCard), new { id = model.Id });
    }

    /// <summary>Картка пацієнта: дані, кількість неявок, записи, запис до лікаря</summary>
    public IActionResult PatientCard(int id)
    {
        var p = _db.Patients.Find(id);
        if (p == null) return NotFound();

        ViewBag.Appointments = _db.Appointments
            .Include(a => a.Doctor!).ThenInclude(d => d.Specialty)
            .Include(a => a.Doctor!).ThenInclude(d => d.Department!).ThenInclude(dep => dep.Hospital)
            .Where(a => a.PatientId == id)
            .OrderByDescending(a => a.StartTime)
            .ToList();
        ViewBag.NoShows = _db.Appointments.Count(a => a.PatientId == id && a.StatusId == Statuses.NoShow);
        ViewBag.NoShowWarning = _cfg.NoShowWarning;
        ViewBag.Doctors = HospitalDoctors();
        return View(p);
    }

    // ---------- Відсутність лікаря (UC-10) ----------

    [HttpGet]
    public IActionResult Absences()
    {
        ViewBag.Doctors = HospitalDoctors();
        ViewBag.Reasons = _cfg.AbsenceReasonsOrDefault;
        // Заміщувач може бути з будь-якої лікарні міста (перевірка спеціальності – при збереженні)
        ViewBag.AllDoctors = _db.Doctors.Include(d => d.Specialty).Include(d => d.Department!).ThenInclude(dep => dep.Hospital)
            .Where(d => d.IsActive).OrderBy(d => d.Specialty!.Name).ThenBy(d => d.FullName).ToList();
        var list = _db.DoctorAbsences
            .Include(a => a.Doctor)
            .Include(a => a.SubstituteDoctor)
            .Where(a => a.Doctor!.Department!.HospitalId == HospitalId && a.DateTo >= DateTime.Today.AddDays(-30))
            .OrderByDescending(a => a.DateFrom)
            .ToList();
        return View(list);
    }

    [HttpPost]
    public IActionResult AddAbsence(DoctorAbsence absence)
    {
        var doctor = _db.Doctors.Include(d => d.Department).FirstOrDefault(d => d.Id == absence.DoctorId);
        if (doctor == null || doctor.Department!.HospitalId != HospitalId)
        {
            TempData["Error"] = "Оберіть лікаря своєї лікарні.";
            return RedirectToAction(nameof(Absences));
        }
        if (!_cfg.AbsenceReasonsOrDefault.Contains(absence.Reason))
        {
            TempData["Error"] = "Невідома причина відсутності.";
            return RedirectToAction(nameof(Absences));
        }

        int moved = _schedule.RegisterAbsence(absence, out int substituted);
        if (moved == -1)
        {
            TempData["Error"] = "Дата закінчення не може бути раніше за дату початку.";
            return RedirectToAction(nameof(Absences));
        }
        if (moved == -2)
        {
            TempData["Error"] = "У цього лікаря вже є відсутність, що перетинається з цим періодом.";
            return RedirectToAction(nameof(Absences));
        }
        if (moved == -3)
        {
            TempData["Error"] = "Лікар, що заміщує, має бути іншим активним лікарем тієї ж спеціальності, який не відсутній у цей період.";
            return RedirectToAction(nameof(Absences));
        }

        var msg = "Відсутність збережено.";
        if (substituted > 0) msg += $" {substituted} запис(ів) передано лікарю, що заміщує.";
        if (moved > 0) msg += $" {moved} запис(ів) потребують перенесення (у заміщувача цей час зайнятий або поза графіком).";
        if (substituted == 0 && moved == 0) msg += " Записів на цей період не було.";
        TempData["Ok"] = msg;
        return moved == 0 ? RedirectToAction(nameof(Absences)) : RedirectToAction(nameof(Transfers));
    }

    // ---------- Перенесення записів (UC-11) ----------

    /// <summary>Список записів зі статусом «Потребує перенесення»</summary>
    public IActionResult Transfers()
    {
        var list = _db.Appointments
            .Include(a => a.Patient)
            .Include(a => a.Doctor!).ThenInclude(d => d.Specialty)
            .Where(a => a.StatusId == Statuses.NeedsTransfer && a.Doctor!.Department!.HospitalId == HospitalId)
            .OrderBy(a => a.StartTime)
            .ToList();
        return View(list);
    }

    /// <summary>Вибір іншого лікаря тієї ж спеціальності та вільного слота</summary>
    [HttpGet]
    public IActionResult Transfer(int id, DateTime? date)
    {
        var a = _db.Appointments
            .Include(x => x.Patient)
            .Include(x => x.Doctor!).ThenInclude(d => d.Specialty)
            .FirstOrDefault(x => x.Id == id && x.StatusId == Statuses.NeedsTransfer
                                 && x.Doctor!.Department!.HospitalId == HospitalId);
        if (a == null) return RedirectToAction(nameof(Transfers));

        // за замовчуванням – той самий день, якщо він ще не минув
        var day = date?.Date ?? (a.StartTime.Date >= DateTime.Today ? a.StartTime.Date : DateTime.Today);

        var candidates = _db.Doctors
            .Include(d => d.Department!).ThenInclude(dep => dep.Hospital)
            .Where(d => d.SpecialtyId == a.Doctor!.SpecialtyId && d.Id != a.DoctorId && d.IsActive)
            .ToList();

        var vm = new TransferVm { Appointment = a, Date = day };
        foreach (var d in candidates)
        {
            var slots = _schedule.FreeSlots(d, day);
            if (slots.Count > 0) vm.Options.Add((d, slots));
        }
        // спочатку лікарі тієї ж лікарні
        vm.Options = vm.Options.OrderBy(o => o.Doctor.Department!.HospitalId == HospitalId ? 0 : 1).ToList();
        return View(vm);
    }

    [HttpPost]
    public IActionResult Transfer(int id, int doctorId, DateTime start)
    {
        // реєстратор переносить лише записи своєї лікарні
        var a = _db.Appointments.FirstOrDefault(x => x.Id == id && x.StatusId == Statuses.NeedsTransfer
                                                     && x.Doctor!.Department!.HospitalId == HospitalId);
        if (a == null) return RedirectToAction(nameof(Transfers));

        var error = _schedule.Transfer(a, doctorId, start);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Transfer), new { id, date = start.ToString("yyyy-MM-dd") });
        }
        TempData["Ok"] = $"Запис перенесено на {start:dd.MM.yyyy HH:mm}.";
        return RedirectToAction(nameof(Transfers));
    }

    [HttpPost]
    public IActionResult CancelTransfer(int id)
    {
        var a = _db.Appointments.FirstOrDefault(x => x.Id == id && x.StatusId == Statuses.NeedsTransfer
                                                     && x.Doctor!.Department!.HospitalId == HospitalId);
        if (a != null)
        {
            a.StatusId = Statuses.Cancelled;
            a.Note = (a.Note ?? "") + ". Скасовано: немає заміни";
            _db.SaveChanges();
            TempData["Ok"] = "Запис скасовано.";
        }
        return RedirectToAction(nameof(Transfers));
    }
}
