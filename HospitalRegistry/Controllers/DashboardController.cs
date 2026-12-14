using HospitalRegistry.Data;
using HospitalRegistry.Models;
using HospitalRegistry.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HospitalRegistry.Controllers;

/// <summary>UC-15 Дашборд завантаженості, UC-16 Звіти</summary>
[Authorize(Roles = Roles.Admin)]
public class DashboardController : Controller
{
    private readonly AppDbContext _db;
    private readonly ScheduleService _schedule;
    private readonly RegistrySettings _cfg;

    public DashboardController(AppDbContext db, ScheduleService schedule, IOptions<RegistrySettings> settings)
    {
        _cfg = settings.Value;
        _db = db;
        _schedule = schedule;
    }

    /// <summary>Період за замовчуванням – поточний тиждень (понеділок – п'ятниця)</summary>
    private static (DateTime From, DateTime To) DefaultPeriod()
    {
        var today = DateTime.Today;
        int diff = ((int)today.DayOfWeek + 6) % 7; // скільки днів минуло від понеділка
        var monday = today.AddDays(-diff);
        return (monday, monday.AddDays(4));
    }

    public IActionResult Index(DateTime? from, DateTime? to, int? hospitalId)
    {
        var period = DefaultPeriod();
        var f = from?.Date ?? period.From;
        var t = to?.Date ?? period.To;
        if (t < f) (f, t) = (t, f);

        var doctors = _schedule.DoctorWorkload(f, t, hospitalId);

        // Агрегація: сума записів / сума слотів по лікарні та по відділенню
        var byHospital = doctors.GroupBy(r => r.Hospital)
            .Select(g => new WorkloadRow { Hospital = g.Key, Slots = g.Sum(x => x.Slots), Booked = g.Sum(x => x.Booked) })
            .OrderByDescending(r => r.Percent).ToList();

        var byDepartment = doctors.GroupBy(r => (r.Hospital, r.Department))
            .Select(g => new WorkloadRow { Hospital = g.Key.Hospital, Department = g.Key.Department, Slots = g.Sum(x => x.Slots), Booked = g.Sum(x => x.Booked) })
            .OrderByDescending(r => r.Percent).ToList();

        var today = DateTime.Today;
        var vm = new DashboardVm
        {
            From = f,
            To = t,
            HospitalId = hospitalId,
            Overloaded = _cfg.OverloadedPercent,
            Underloaded = _cfg.UnderloadedPercent,
            Hospitals = _db.Hospitals.OrderBy(h => h.Name).ToList(),
            Doctors = doctors.OrderByDescending(r => r.Percent).ToList(),
            ByHospital = byHospital,
            ByDepartment = byDepartment,
            AbsentToday = _db.DoctorAbsences
                .Include(a => a.Doctor!).ThenInclude(d => d.Department!).ThenInclude(dep => dep.Hospital)
                .Where(a => a.DateFrom <= today && a.DateTo >= today)
                .Where(a => hospitalId == null || a.Doctor!.Department!.HospitalId == hospitalId)
                .ToList()
        };
        return View(vm);
    }

    public IActionResult Reports(DateTime? from, DateTime? to)
    {
        var f = from?.Date ?? DateTime.Today.AddDays(-14);
        var t = to?.Date ?? DateTime.Today.AddDays(14);
        if (t < f) (f, t) = (t, f);
        var tEx = t.AddDays(1);

        var appointments = _db.Appointments
            .Where(a => a.StartTime >= f && a.StartTime < tEx)
            .Select(a => new { a.StartTime, a.StatusId, a.PatientId })
            .ToList();

        // Частка неявок рахується від прийомів, що вже мали відбутися (Виконано + Неявка)
        int done = appointments.Count(a => a.StatusId == Statuses.Done);
        int noShow = appointments.Count(a => a.StatusId == Statuses.NoShow);

        var vm = new ReportsVm
        {
            From = f,
            To = t,
            Total = appointments.Count,
            ByStatus = appointments.GroupBy(a => a.StatusId).OrderBy(g => g.Key)
                .ToDictionary(g => Statuses.Name(g.Key), g => g.Count()),
            NoShowPercent = done + noShow == 0 ? 0 : Math.Round(100.0 * noShow / (done + noShow), 1),
            ByDay = appointments.Where(a => a.StatusId != Statuses.Cancelled)
                .GroupBy(a => a.StartTime.Date).OrderBy(g => g.Key)
                .Select(g => (g.Key, g.Count())).ToList(),
            TopDoctors = _schedule.DoctorWorkload(f, t, null).OrderByDescending(r => r.Percent).Take(10).ToList()
        };

        var patientNames = _db.Patients.ToDictionary(p => p.Id, p => (p.FullName, p.Phone));
        vm.NoShowPatients = appointments
            .GroupBy(a => a.PatientId)
            .Select(g => new { g.Key, Total = g.Count(), NoShows = g.Count(x => x.StatusId == Statuses.NoShow) })
            .Where(x => x.NoShows > 0)
            .OrderByDescending(x => x.NoShows).Take(10)
            .Select(x => (patientNames[x.Key].FullName, patientNames[x.Key].Phone, x.Total, x.NoShows))
            .ToList();

        return View(vm);
    }
}
