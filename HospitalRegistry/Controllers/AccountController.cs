using System.Security.Claims;
using HospitalRegistry.Data;
using HospitalRegistry.Models;
using HospitalRegistry.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalRegistry.Controllers;

/// <summary>UC-02 Реєстрація, UC-03 Вхід, вихід</summary>
public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly PasswordHasher<User> _hasher = new();

    public AccountController(AppDbContext db) => _db = db;

    [HttpGet]
    public IActionResult Login(string? returnUrl) => View(new LoginVm { ReturnUrl = returnUrl });

    [HttpPost]
    public async Task<IActionResult> Login(LoginVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = _db.Users
            .Include(u => u.Patient)
            .Include(u => u.Doctor)
            .FirstOrDefault(u => u.Login == vm.Login);

        // Перевіряємо пароль через хеш (сам пароль у БД не зберігається)
        if (user == null || _hasher.VerifyHashedPassword(user, user.PasswordHash, vm.Password) == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError("", "Невірний логін або пароль.");
            return View(vm);
        }

        await SignIn(user);

        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
            return Redirect(vm.ReturnUrl);

        // Після входу кожна роль потрапляє на свою стартову сторінку
        return user.Role switch
        {
            Roles.Patient => RedirectToAction("My", "Appointments"),
            Roles.Registrar => RedirectToAction("Index", "Registry"),
            Roles.Doctor => RedirectToAction("Schedule", "Doctor"),
            Roles.Admin => RedirectToAction("Index", "Dashboard"),
            _ => RedirectToAction("Index", "Home")
        };
    }

    [HttpGet]
    public IActionResult Register() => View(new RegisterVm());

    [HttpPost]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (vm.BirthDate.Date > DateTime.Today)
            ModelState.AddModelError(nameof(vm.BirthDate), "Дата народження не може бути в майбутньому.");
        if (_db.Users.Any(u => u.Login == vm.Login))
            ModelState.AddModelError(nameof(vm.Login), "Такий логін уже зайнятий.");
        // Формат «10 цифр» перевіряє атрибут моделі; тут – контрольна цифра, дата народження, унікальність
        var taxError = TaxIdValidator.HasFormat(vm.TaxId) ? PatientChecks.TaxIdError(vm.TaxId, vm.BirthDate) : null;
        if (taxError != null)
            ModelState.AddModelError(nameof(vm.TaxId), taxError);
        else if (TaxIdValidator.HasFormat(vm.TaxId) && _db.Patients.Any(p => p.TaxId == vm.TaxId))
            ModelState.AddModelError(nameof(vm.TaxId), "Пацієнт з таким РНОКПП уже зареєстрований. Зверніться до реєстратури.");
        if (_db.Patients.Any(p => p.Phone == vm.Phone))
            ModelState.AddModelError(nameof(vm.Phone), "Пацієнт з таким телефоном уже є. Зверніться до реєстратури, щоб отримати доступ до своєї картки.");

        if (!ModelState.IsValid) return View(vm);

        var patient = new Patient
        {
            FullName = vm.FullName.Trim(),
            BirthDate = vm.BirthDate,
            Phone = vm.Phone,
            TaxId = vm.TaxId,
            Email = vm.Email,
            CreatedAt = DateTime.Now
        };
        var user = new User { Login = vm.Login.Trim(), Role = Roles.Patient, Patient = patient };
        user.PasswordHash = _hasher.HashPassword(user, vm.Password);

        _db.Users.Add(user);
        _db.SaveChanges();

        await SignIn(user);
        TempData["Ok"] = "Реєстрація успішна. Тепер ви можете записатися до лікаря.";
        return RedirectToAction("Doctors", "Home");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    public IActionResult AccessDenied() => View();

    /// <summary>Записує дані користувача (роль, id пацієнта/лікаря/лікарні) у cookie</summary>
    private async Task SignIn(User user)
    {
        var displayName = user.Patient?.FullName ?? user.Doctor?.FullName ?? user.Login;
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, user.Login),
            new(ClaimTypes.Role, user.Role),
            new("DisplayName", displayName),
            new("UserId", user.Id.ToString())
        };
        if (user.PatientId != null) claims.Add(new("PatientId", user.PatientId.Value.ToString()));
        if (user.DoctorId != null) claims.Add(new("DoctorId", user.DoctorId.Value.ToString()));
        if (user.HospitalId != null) claims.Add(new("HospitalId", user.HospitalId.Value.ToString()));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }
}
