using HospitalRegistry.Data;
using HospitalRegistry.Models;
using HospitalRegistry.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalRegistry.Controllers;

/// <summary>Кабінет лікаря: UC-12 розклад на день, позначення прийому виконаним</summary>
[Authorize(Roles = Roles.Doctor)]
public class DoctorController : Controller
{
    private readonly AppDbContext _db;
    public DoctorController(AppDbContext db) => _db = db;

    public IActionResult Schedule(DateTime? date)
    {
        var day = date?.Date ?? DateTime.Today;
        var doctorId = User.DoctorId();
        var doctor = _db.Doctors.Include(d => d.Specialty).Include(d => d.Department!).ThenInclude(dep => dep.Hospital)
            .FirstOrDefault(d => d.Id == doctorId);
        if (doctor == null) return Forbid();

        ViewBag.Doctor = doctor;
        ViewBag.Date = day;
        ViewBag.Absence = _db.DoctorAbsences.Include(a => a.SubstituteDoctor)
            .FirstOrDefault(a => a.DoctorId == doctorId && a.DateFrom <= day && a.DateTo >= day);

        var list = _db.Appointments
            .Include(a => a.Patient)
            .Where(a => a.DoctorId == doctorId && a.StartTime >= day && a.StartTime < day.AddDays(1)
                        && a.StatusId != Statuses.Cancelled)
            .OrderBy(a => a.StartTime)
            .ToList();
        return View(list);
    }

    [HttpPost]
    public IActionResult MarkDone(int id)
    {
        var a = _db.Appointments.FirstOrDefault(x => x.Id == id && x.DoctorId == User.DoctorId());
        if (a == null) return NotFound();

        if (a.StatusId != Statuses.Planned) TempData["Error"] = "Можна позначити лише запланований прийом.";
        else if (a.StartTime > DateTime.Now) TempData["Error"] = "Прийом ще не настав.";
        else
        {
            a.StatusId = Statuses.Done;
            _db.SaveChanges();
            TempData["Ok"] = "Прийом позначено як виконаний.";
        }
        return RedirectToAction(nameof(Schedule), new { date = a.StartTime.ToString("yyyy-MM-dd") });
    }
}
