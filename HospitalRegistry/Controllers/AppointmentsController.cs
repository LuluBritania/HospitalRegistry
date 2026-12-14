using HospitalRegistry.Data;
using HospitalRegistry.Models;
using HospitalRegistry.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalRegistry.Controllers;

/// <summary>
/// UC-04 Записатися на прийом (пацієнт), UC-08 Записати пацієнта (реєстратор),
/// UC-05 Скасувати / перенести запис, UC-06 Мої записи.
/// </summary>
[Authorize(Roles = Roles.Patient + "," + Roles.Registrar)]
public class AppointmentsController : Controller
{
    private readonly AppDbContext _db;
    private readonly ScheduleService _schedule;

    public AppointmentsController(AppDbContext db, ScheduleService schedule)
    {
        _db = db;
        _schedule = schedule;
    }

    /// <summary>Для пацієнта – він сам; для реєстратора – пацієнт з параметра</summary>
    private int? ResolvePatientId(int? patientId) =>
        User.IsInRole(Roles.Patient) ? User.PatientId() : patientId;

    /// <summary>
    /// Запис, який поточний користувач має право переносити:
    /// пацієнт – лише свій, реєстратор – лише записи до лікарів своєї лікарні.
    /// </summary>
    private Appointment? FindOwnAppointment(int id)
    {
        var a = _db.Appointments.Include(x => x.Doctor!).ThenInclude(d => d.Department).FirstOrDefault(x => x.Id == id);
        if (a == null) return null;
        if (User.IsInRole(Roles.Patient)) return a.PatientId == User.PatientId() ? a : null;
        return a.Doctor?.Department?.HospitalId == User.HospitalId() ? a : null;
    }

    /// <summary>Сторінка вибору дати та вільного слота (новий запис або перенесення)</summary>
    [HttpGet]
    public IActionResult Book(int doctorId, DateTime? date, int? patientId, int? rescheduleId)
    {
        Appointment? existing = null;
        if (rescheduleId != null)
        {
            existing = FindOwnAppointment(rescheduleId.Value);
            if (existing == null) return NotFound();
            doctorId = existing.DoctorId;      // переносимо до того самого лікаря
            patientId = existing.PatientId;
        }

        var pid = ResolvePatientId(patientId);
        if (pid == null) return RedirectToAction("Patients", "Registry");

        var doctor = _db.Doctors
            .Include(d => d.Specialty)
            .Include(d => d.Department!).ThenInclude(dep => dep.Hospital)
            .FirstOrDefault(d => d.Id == doctorId);
        if (doctor == null) return NotFound();

        // Дата за замовчуванням – сьогодні, або найближчий робочий день
        var day = date?.Date ?? DateTime.Today;
        if (date == null)
            while (!_schedule.IsWorkday(day) && day < DateTime.Today.AddDays(14)) day = day.AddDays(1);

        var vm = new BookVm
        {
            Doctor = doctor,
            Date = day,
            FreeSlots = _schedule.FreeSlots(doctor, day),
            DayMessage = _schedule.DayProblem(doctor, day),
            PatientId = User.IsInRole(Roles.Registrar) ? pid : null,
            PatientName = _db.Patients.Find(pid)?.FullName,
            RescheduleId = existing?.Id,
            OldStart = existing?.StartTime
        };

        // Немає вільних слотів – пропонуємо найближчу дату та інших лікарів (extend)
        if (vm.FreeSlots.Count == 0)
        {
            vm.NearestDate = _schedule.NearestFreeDate(doctor, day);
            if (existing == null) vm.Alternatives = _schedule.Alternatives(doctor, day);
        }
        return View(vm);
    }

    [HttpPost]
    public IActionResult Book(int doctorId, DateTime start, string? reason, int? patientId, int? rescheduleId)
    {
        // ----- Перенесення наявного запису -----
        if (rescheduleId != null)
        {
            var a = FindOwnAppointment(rescheduleId.Value);
            if (a == null) return NotFound();

            var err = _schedule.Reschedule(a, start, byPatient: User.IsInRole(Roles.Patient));
            if (err != null)
            {
                TempData["Error"] = err;
                return RedirectToAction(nameof(Book), new { doctorId = a.DoctorId, date = start.Date.ToString("yyyy-MM-dd"), rescheduleId });
            }
            TempData["Ok"] = $"Запис перенесено на {start:dd.MM.yyyy HH:mm}.";
            return User.IsInRole(Roles.Registrar)
                ? RedirectToAction("Index", "Registry", new { date = start.ToString("yyyy-MM-dd") })
                : RedirectToAction(nameof(My));
        }

        // ----- Новий запис -----
        var pid = ResolvePatientId(patientId);
        if (pid == null) return RedirectToAction("Patients", "Registry");

        var error = _schedule.Book(pid.Value, doctorId, start, reason);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Book), new { doctorId, date = start.Date.ToString("yyyy-MM-dd"), patientId });
        }

        TempData["Ok"] = $"Запис створено: {start:dd.MM.yyyy HH:mm}.";
        return User.IsInRole(Roles.Registrar)
            ? RedirectToAction("PatientCard", "Registry", new { id = pid })
            : RedirectToAction(nameof(My));
    }

    /// <summary>UC-06: мої записи (лише для пацієнта)</summary>
    [Authorize(Roles = Roles.Patient)]
    public IActionResult My()
    {
        var pid = User.PatientId();
        var list = _db.Appointments
            .Include(a => a.Doctor!).ThenInclude(d => d.Specialty)
            .Include(a => a.Doctor!).ThenInclude(d => d.Department!).ThenInclude(dep => dep.Hospital)
            .Where(a => a.PatientId == pid)
            .OrderByDescending(a => a.StartTime)
            .ToList();
        return View(list);
    }

    /// <summary>UC-05: скасування запису пацієнтом (не пізніше ніж за 2 год)</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Patient)]
    public IActionResult Cancel(int id)
    {
        var appointment = _db.Appointments.FirstOrDefault(a => a.Id == id && a.PatientId == User.PatientId());
        if (appointment == null) return NotFound();

        var error = _schedule.Cancel(appointment, byPatient: true);
        if (error != null) TempData["Error"] = error;
        else TempData["Ok"] = "Запис скасовано.";
        return RedirectToAction(nameof(My));
    }
}
