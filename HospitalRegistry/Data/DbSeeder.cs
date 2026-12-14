using HospitalRegistry.Models;
using HospitalRegistry.Services;
using Microsoft.AspNetCore.Identity;

namespace HospitalRegistry.Data;

/// <summary>
/// Заповнює базу тестовими даними під час першого запуску:
/// 3 лікарні, 8 відділень, 15 лікарів, 100 пацієнтів, записи за ±2 тижні, користувачі.
/// </summary>
public static class DbSeeder
{
    public static void Seed(AppDbContext db, ScheduleService schedule, RegistrySettings settings)
    {
        // 1. Довідник статусів (якщо БД створена не скриптом, а програмою)
        if (!db.AppointmentStatuses.Any())
        {
            for (byte id = 1; id <= 5; id++)
                db.AppointmentStatuses.Add(new AppointmentStatus { Id = id, Name = Statuses.Name(id) });
            db.SaveChanges();
        }

        // 2. Довідник спеціальностей
        if (!db.Specialties.Any())
        {
            foreach (var name in new[] { "Терапевт", "Хірург", "Педіатр", "Кардіолог", "Невролог", "Офтальмолог", "Отоларинголог", "Ендокринолог" })
                db.Specialties.Add(new Specialty { Name = name });
            db.SaveChanges();
        }

        var hasher = new PasswordHasher<User>();

        // 3. Перший адміністратор (логін і пароль – у налаштуваннях InitialAdminLogin / InitialAdminPassword)
        if (!db.Users.Any(u => u.Role == Roles.Admin))
        {
            var admin = new User { Login = settings.InitialAdminLogin, Role = Roles.Admin };
            admin.PasswordHash = hasher.HashPassword(admin, settings.InitialAdminPassword);
            db.Users.Add(admin);
            db.SaveChanges();
        }

        // Демонстраційні дані – лише якщо увімкнено SeedDemoData і лікарень ще немає
        if (!settings.SeedDemoData || db.Hospitals.Any()) return;

        var spec = db.Specialties.ToDictionary(s => s.Name, s => s.Id);

        // 4. Лікарні та відділення
        var h1 = new Hospital { Name = "Міська клінічна лікарня №1", Address = "вул. Шовковична, 39", District = "Печерський", Phone = "+380442345601" };
        var h2 = new Hospital { Name = "Міська лікарня №3", Address = "просп. Перемоги, 115", District = "Святошинський", Phone = "+380442345602" };
        var h3 = new Hospital { Name = "Дитяча міська лікарня №2", Address = "вул. Бориспільська, 26", District = "Дарницький", Phone = "+380442345603" };
        db.Hospitals.AddRange(h1, h2, h3);

        var d1 = new Department { Hospital = h1, Name = "Терапевтичне" };
        var d2 = new Department { Hospital = h1, Name = "Хірургічне" };
        var d3 = new Department { Hospital = h1, Name = "Кардіологічне" };
        var d4 = new Department { Hospital = h2, Name = "Терапевтичне" };
        var d5 = new Department { Hospital = h2, Name = "Неврологічне" };
        var d6 = new Department { Hospital = h2, Name = "Консультативна поліклініка" };
        var d7 = new Department { Hospital = h3, Name = "Педіатричне" };
        var d8 = new Department { Hospital = h3, Name = "Дитяча хірургія" };
        db.Departments.AddRange(d1, d2, d3, d4, d5, d6, d7, d8);

        // 5. Лікарі (графік: 8:00–14:00 або 13:00–19:00, слот 20 хв)
        var morning = (Start: new TimeSpan(8, 0, 0), End: new TimeSpan(14, 0, 0));
        var evening = (Start: new TimeSpan(13, 0, 0), End: new TimeSpan(19, 0, 0));
        Doctor Doc(Department dep, string s, string name, string room, (TimeSpan Start, TimeSpan End) shift, int slot = 20) =>
            new() { Department = dep, SpecialtyId = spec[s], FullName = name, Room = room, WorkStart = shift.Start, WorkEnd = shift.End, SlotMinutes = slot };

        var doctors = new List<Doctor>
        {
            Doc(d1, "Терапевт", "Коваленко Олена Петрівна", "101", morning),
            Doc(d1, "Терапевт", "Бондар Ігор Васильович", "102", evening),
            Doc(d1, "Ендокринолог", "Мельник Наталія Олегівна", "105", morning, 30),
            Doc(d2, "Хірург", "Шевченко Андрій Миколайович", "210", morning, 30),
            Doc(d3, "Кардіолог", "Ткаченко Ірина Сергіївна", "305", morning),
            Doc(d3, "Кардіолог", "Кравчук Олег Іванович", "306", evening),
            Doc(d4, "Терапевт", "Лисенко Марія Андріївна", "12", morning),
            Doc(d4, "Терапевт", "Марченко Віктор Петрович", "14", evening),
            Doc(d5, "Невролог", "Савченко Тетяна Юріївна", "21", morning),
            Doc(d6, "Офтальмолог", "Руденко Павло Олександрович", "31", morning),
            Doc(d6, "Отоларинголог", "Поліщук Світлана Василівна", "33", evening),
            Doc(d6, "Кардіолог", "Гончаренко Юрій Дмитрович", "35", morning),
            Doc(d7, "Педіатр", "Захарченко Оксана Миколаївна", "1", morning),
            Doc(d7, "Педіатр", "Литвиненко Дмитро Ігорович", "2", evening),
            Doc(d8, "Хірург", "Романенко Василь Степанович", "10", morning, 30),
        };
        db.Doctors.AddRange(doctors);
        db.SaveChanges();

        // 6. Пацієнти
        string[] names =
        {
            "Іваненко Петро Олексійович", "Петренко Анна Сергіївна", "Сидоренко Максим Ігорович", "Кузьменко Юлія Вікторівна",
            "Олійник Роман Петрович", "Павленко Дарина Олегівна", "Клименко Артем Васильович", "Мороз Катерина Андріївна",
            "Карпенко Сергій Миколайович", "Левченко Ольга Іванівна", "Вовк Денис Юрійович", "Остапенко Ірина Павлівна",
            "Пономаренко Богдан Олегович", "Харченко Людмила Степанівна", "Тимошенко Віталій Андрійович", "Яковенко Софія Дмитрівна",
            "Демченко Олександр Петрович", "Гриценко Валентина Миколаївна", "Науменко Євген Сергійович", "Білоус Аліна Вікторівна",
            "Семенко Микола Іванович", "Кириленко Тетяна Олексіївна", "Приходько Андрій Васильович", "Зінченко Марина Ігорівна",
            "Фесенко Григорій Петрович", "Ющенко Вероніка Олегівна", "Голуб Ярослав Андрійович", "Кравець Надія Степанівна",
            "Литвин Костянтин Юрійович", "Шаповал Христина Миколаївна"
        };
        // ще 70 пацієнтів: комбінації прізвищ та імен зі списку вище
        var allNames = new List<string>(names);
        for (int k = 0; allNames.Count < 100; k++)
        {
            var surname = names[k % names.Length].Split(' ')[0];
            var given = names[(k + k / names.Length * 11 + 5) % names.Length].Split(' ', 2)[1];
            var full = $"{surname} {given}";
            if (!allNames.Contains(full)) allNames.Add(full);
        }

        var rnd = new Random(42); // фіксоване зерно – дані завжди однакові
        var patients = new List<Patient>();
        for (int i = 0; i < allNames.Count; i++)
        {
            patients.Add(new Patient
            {
                FullName = allNames[i],
                BirthDate = new DateTime(1950 + rnd.Next(0, 55), rnd.Next(1, 13), rnd.Next(1, 28)),
                Phone = $"+38067{1000000 + i * 7919:D7}",
                Email = i % 3 == 0 ? null : $"patient{i + 1}@example.com",
                TaxId = null, // заповнюється нижче, бо потрібна дата народження
                CreatedAt = DateTime.Now.AddDays(-60)
            });
        }
        // РНОКПП: перші 5 цифр – дата народження, 9-та – стать (за по батькові), 10-та – контрольна
        foreach (var p in patients)
        {
            bool male = p.FullName.EndsWith("ович") || p.FullName.EndsWith("йович");
            string taxId;
            do taxId = TaxIdValidator.Generate(p.BirthDate, male, rnd);
            while (patients.Any(x => x.TaxId == taxId));
            p.TaxId = taxId;
        }
        db.Patients.AddRange(patients);
        db.SaveChanges();

        // 7. Записи: минулі 2 тижні (виконано / неявка / скасовано) та наступні 2 тижні (заплановано)
        var taken = new HashSet<(int DoctorId, DateTime Start)>();
        var patientBusy = new HashSet<(int PatientId, DateTime Start)>();
        var appointments = new List<Appointment>();
        string[] reasons = { "Плановий огляд", "Біль у спині", "Підвищений тиск", "Консультація", "Повторний прийом", "Довідка", "Головний біль", "Кашель, температура" };

        for (int dayOffset = -14; dayOffset <= 14; dayOffset++)
        {
            var day = DateTime.Today.AddDays(dayOffset);
            if (!schedule.IsWorkday(day)) continue;

            foreach (var doc in doctors)
            {
                var slots = ScheduleService.AllSlots(doc, day);
                // різна завантаженість лікарів: від ~20 % до ~95 %
                double fill = 0.2 + (doc.Id % 5) * 0.18;
                foreach (var slot in slots)
                {
                    if (rnd.NextDouble() > fill) continue;
                    var patient = patients[rnd.Next(patients.Count)];
                    if (!taken.Add((doc.Id, slot)) || !patientBusy.Add((patient.Id, slot))) continue;

                    byte status;
                    if (slot < DateTime.Now)
                    {
                        double r = rnd.NextDouble();
                        status = r < 0.8 ? Statuses.Done : r < 0.9 ? Statuses.NoShow : Statuses.Cancelled;
                    }
                    else status = Statuses.Planned;

                    appointments.Add(new Appointment
                    {
                        PatientId = patient.Id,
                        DoctorId = doc.Id,
                        StartTime = slot,
                        StatusId = status,
                        Reason = reasons[rnd.Next(reasons.Length)],
                        Note = status == Statuses.Cancelled ? "Скасовано пацієнтом" : null,
                        CreatedAt = slot.AddDays(-rnd.Next(1, 10))
                    });
                }
            }
        }
        db.Appointments.AddRange(appointments);
        db.SaveChanges();

        // 8. Один лікар у відпустці з сьогодні на 3 дні (для демонстрації дашборду та перенесень)
        schedule.RegisterAbsence(new DoctorAbsence
        {
            DoctorId = doctors[11].Id, // Гончаренко Ю.Д., кардіолог
            DateFrom = DateTime.Today,
            DateTo = DateTime.Today.AddDays(2),
            Reason = settings.AbsenceReasonsOrDefault.Length > 1 ? settings.AbsenceReasonsOrDefault[1] : "Відпустка"
        }, out _);

        // 9. Користувачі (паролі зберігаються лише як хеш)
        void AddUser(string login, string password, string role, int? patientId = null, int? doctorId = null, int? hospitalId = null)
        {
            var u = new User { Login = login, Role = role, PatientId = patientId, DoctorId = doctorId, HospitalId = hospitalId };
            u.PasswordHash = hasher.HashPassword(u, password);
            db.Users.Add(u);
        }

        AddUser("reg1", "reg123", Roles.Registrar, hospitalId: h1.Id);
        AddUser("reg2", "reg123", Roles.Registrar, hospitalId: h2.Id);
        AddUser("reg3", "reg123", Roles.Registrar, hospitalId: h3.Id);
        for (int i = 0; i < doctors.Count; i++)
            AddUser($"doc{i + 1}", "doc123", Roles.Doctor, doctorId: doctors[i].Id);
        for (int i = 0; i < 5; i++)
            AddUser($"patient{i + 1}", "pat123", Roles.Patient, patientId: patients[i].Id);

        db.SaveChanges();
    }
}
