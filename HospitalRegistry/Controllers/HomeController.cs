using HospitalRegistry.Data;
using HospitalRegistry.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalRegistry.Controllers;

/// <summary>Головна сторінка та каталог лікарів (доступно всім, у т.ч. гостям)</summary>
public class HomeController : Controller
{
    private readonly AppDbContext _db;
    public HomeController(AppDbContext db) => _db = db;

    public IActionResult Index()
    {
        ViewBag.Hospitals = _db.Hospitals.Count();
        ViewBag.Doctors = _db.Doctors.Count(d => d.IsActive);
        ViewBag.Specialties = _db.Specialties.Count();
        return View();
    }

    /// <summary>UC-01: каталог лікарів з фільтрами (район, лікарня, спеціальність, ПІБ)</summary>
    public IActionResult Doctors(string? district, int? hospitalId, int? specialtyId, string? q)
    {
        var query = _db.Doctors
            .Include(d => d.Specialty)
            .Include(d => d.Department!).ThenInclude(dep => dep.Hospital)
            .Where(d => d.IsActive);

        if (!string.IsNullOrWhiteSpace(district)) query = query.Where(d => d.Department!.Hospital!.District == district);
        if (hospitalId != null) query = query.Where(d => d.Department!.HospitalId == hospitalId);
        if (specialtyId != null) query = query.Where(d => d.SpecialtyId == specialtyId);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(d => d.FullName.Contains(q));

        ViewBag.Districts = _db.Hospitals.Select(h => h.District).Distinct().OrderBy(x => x).ToList();
        ViewBag.HospitalList = _db.Hospitals.OrderBy(h => h.Name).ToList();
        ViewBag.SpecialtyList = _db.Specialties.OrderBy(s => s.Name).ToList();
        ViewBag.District = district;
        ViewBag.HospitalId = hospitalId;
        ViewBag.SpecialtyId = specialtyId;
        ViewBag.Q = q;

        return View(query.OrderBy(d => d.Department!.Hospital!.Name).ThenBy(d => d.FullName).ToList());
    }

    public IActionResult Error() => View();
}
