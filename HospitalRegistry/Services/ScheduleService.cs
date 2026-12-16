using HospitalRegistry.Data;
using HospitalRegistry.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HospitalRegistry.Services;

/// <summary>
/// Уся бізнес-логіка розкладу в одному місці:
/// вільні слоти, перевірки запису, скасування, відсутність лікаря,
/// перенесення записів та розрахунок завантаженості.
/// </summary>
public class ScheduleService
{
    private readonly AppDbContext _db;
    private readonly RegistrySettings _cfg;   // налаштування з appsettings.json (розділ "Registry")

    public ScheduleService(AppDbContext db, IOptions<RegistrySettings> settings)
    {
        _db = db;
        _cfg = settings.Value;
    }

    public int MaxDaysAhead => _cfg.MaxDaysAhead;
    public int CancelHoursLimit => _cfg.CancelHoursLimit;

    // ---------- Допоміжні перевірки ----------

    /// <summary>Чи є день робочим (список робочих днів – у налаштуваннях WorkingDays)</summary>
    public bool IsWorkday(DateTime date) => _cfg.WorkingDaysOrDefault.Contains(date.DayOfWeek.ToString());

    /// <summary>Чи відсутній лікар у цей день (лікарняний, відпустка...)</summary>
    public bool IsAbsent(int doctorId, DateTime date)
    {
        var day = date.Date;
        return _db.DoctorAbsences.Any(a => a.DoctorId == doctorId && a.DateFrom <= day && a.DateTo >= day);
    }

    /// <summary>Усі слоти лікаря на дату за його графіком (без урахування записів)</summary>
    public static List<DateTime> AllSlots(Doctor doctor, DateTime date)
    {
        var slots = new List<DateTime>();
        var time = date.Date + doctor.WorkStart;
        var end = date.Date + doctor.WorkEnd;
        while (time.AddMinutes(doctor.SlotMinutes) <= end)
        {
            slots.Add(time);
            time = time.AddMinutes(doctor.SlotMinutes);
        }
        return slots;
    }

    /// <summary>Пояснення, чому на цю дату не можна записатися (або null, якщо можна)</summary>
    public string? DayProblem(Doctor doctor, DateTime date)
    {
        if (!doctor.IsActive) return "Лікар більше не веде прийом.";
        if (date.Date < DateTime.Today) return "Ця дата вже минула.";
        if (date.Date > DateTime.Today.AddDays(MaxDaysAhead)) return $"Запис можливий не більше ніж на {MaxDaysAhead} днів наперед.";
        if (!IsWorkday(date)) return "У цей день прийом не ведеться (вихідний день).";
        if (IsAbsent(doctor.Id, date)) return "Лікар відсутній у цей день (лікарняний / відпустка).";
        return null;
    }

    /// <summary>Вільні слоти лікаря на дату</summary>
    public List<DateTime> FreeSlots(Doctor doctor, DateTime date)
    {
        if (DayProblem(doctor, date) != null) return new List<DateTime>();

        var dayStart = date.Date;
        var dayEnd = dayStart.AddDays(1);
        var busy = _db.Appointments
            .Where(a => a.DoctorId == doctor.Id && a.StartTime >= dayStart && a.StartTime < dayEnd
                        && Statuses.Active.Contains(a.StatusId))
            .Select(a => a.StartTime)
            .ToList();

        return AllSlots(doctor, date)
            .Where(s => s > DateTime.Now && !busy.Contains(s))
            .ToList();
    }

    /// <summary>Найближча дата (від завтра і далі), на яку в лікаря є вільні слоти</summary>
    public DateTime? NearestFreeDate(Doctor doctor, DateTime after)
    {
        for (int i = 1; i <= MaxDaysAhead; i++)
        {
            var d = after.Date.AddDays(i);
            if (d > DateTime.Today.AddDays(MaxDaysAhead)) break;
            if (FreeSlots(doctor, d).Count > 0) return d;
        }
        return null;
    }

    /// <summary>Інші активні лікарі тієї ж спеціальності, у яких є вільні слоти на дату</summary>
    public List<Doctor> Alternatives(Doctor doctor, DateTime date)
    {
        var others = _db.Doctors
            .Include(d => d.Department!).ThenInclude(dep => dep.Hospital)
            .Include(d => d.Specialty)
            .Where(d => d.Id != doctor.Id && d.SpecialtyId == doctor.SpecialtyId && d.IsActive)
            .ToList();
        return others.Where(d => FreeSlots(d, date).Count > 0).Take(5).ToList();
    }

    // ---------- Запис на прийом ----------

    /// <summary>
    /// Перевіряє всі обмеження запису (таблиця 2.3 ТЗ).
    /// Повертає текст помилки або null, якщо все добре.
    /// ignoreAppointmentId – використовується при перенесенні запису.
    /// </summary>
    public string? ValidateBooking(int patientId, Doctor doctor, DateTime start, int? ignoreAppointmentId = null)
    {
        var dayProblem = DayProblem(doctor, start);
        if (dayProblem != null) return dayProblem;

        if (start <= DateTime.Now) return "Не можна записатися на минулий час.";

        if (!AllSlots(doctor, start).Contains(start))
            return "Такого часу немає в графіку лікаря.";

        bool slotBusy = _db.Appointments.Any(a => a.DoctorId == doctor.Id && a.StartTime == start
                                                  && Statuses.Active.Contains(a.StatusId)
                                                  && a.Id != ignoreAppointmentId);
        if (slotBusy) return "Цей час щойно зайняли, оберіть інший.";

        var dayStart = start.Date;
        var dayEnd = dayStart.AddDays(1);
        bool sameDoctorSameDay = _db.Appointments.Any(a => a.PatientId == patientId && a.DoctorId == doctor.Id
                                                           && a.StartTime >= dayStart && a.StartTime < dayEnd
                                                           && a.StatusId == Statuses.Planned
                                                           && a.Id != ignoreAppointmentId);
        if (sameDoctorSameDay) return "У пацієнта вже є запис до цього лікаря на цю дату.";

        bool sameTime = _db.Appointments.Any(a => a.PatientId == patientId && a.StartTime == start
                                                  && a.StatusId == Statuses.Planned
                                                  && a.Id != ignoreAppointmentId);
        if (sameTime) return "На цей час у пацієнта вже є запис до іншого лікаря.";

        return null;
    }

    /// <summary>Створює запис. Повертає текст помилки або null.</summary>
    public string? Book(int patientId, int doctorId, DateTime start, string? reason)
    {
        var doctor = _db.Doctors.Find(doctorId);
        if (doctor == null) return "Лікаря не знайдено.";

        var error = ValidateBooking(patientId, doctor, start);
        if (error != null) return error;

        _db.Appointments.Add(new Appointment
        {
            PatientId = patientId,
            DoctorId = doctorId,
            StartTime = start,
            StatusId = Statuses.Planned,
            Reason = reason,
            CreatedAt = DateTime.Now
        });

        try
        {
            _db.SaveChanges();
        }
        catch (DbUpdateException)
        {
            // Спрацював унікальний індекс: хтось встиг зайняти слот раніше
            _db.ChangeTracker.Clear();
            return "Цей час щойно зайняли, оберіть інший.";
        }
        return null;
    }

    /// <summary>Скасування запису. byPatient = true – діє обмеження 2 години.</summary>
    public string? Cancel(Appointment appointment, bool byPatient)
    {
        if (appointment.StatusId != Statuses.Planned && appointment.StatusId != Statuses.NeedsTransfer)
            return "Скасувати можна лише запланований запис.";

        if (byPatient && appointment.StartTime - DateTime.Now < TimeSpan.FromHours(CancelHoursLimit))
            return $"Онлайн-скасування можливе не пізніше ніж за {CancelHoursLimit} години до прийому. Зателефонуйте до реєстратури.";

        appointment.StatusId = Statuses.Cancelled;
        if (byPatient) appointment.Note = "Скасовано пацієнтом";
        _db.SaveChanges();
        return null;
    }

    /// <summary>
    /// Перенесення запланованого запису на інший час до того самого лікаря (ФВ-05).
    /// byPatient = true – діє обмеження 2 години, як і для скасування.
    /// </summary>
    public string? Reschedule(Appointment appointment, DateTime newStart, bool byPatient)
    {
        if (appointment.StatusId != Statuses.Planned)
            return "Перенести можна лише запланований запис.";

        if (byPatient && appointment.StartTime - DateTime.Now < TimeSpan.FromHours(CancelHoursLimit))
            return $"Онлайн-перенесення можливе не пізніше ніж за {CancelHoursLimit} години до прийому. Зателефонуйте до реєстратури.";

        if (newStart == appointment.StartTime)
            return "Оберіть інший час.";

        var doctor = _db.Doctors.Find(appointment.DoctorId)!;
        var error = ValidateBooking(appointment.PatientId, doctor, newStart, appointment.Id);
        if (error != null) return error;

        var oldStart = appointment.StartTime;
        appointment.StartTime = newStart;
        appointment.Note = $"Перенесено з {oldStart:dd.MM.yyyy HH:mm}" + (byPatient ? " пацієнтом" : " реєстратором");

        try { _db.SaveChanges(); }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            return "Цей час щойно зайняли, оберіть інший.";
        }
        return null;
    }

    // ---------- Відсутність лікаря / звільнення / зміна графіка ----------

    /// <summary>
    /// Реєструє відсутність лікаря. Якщо вказано лікаря, що заміщує, – його записи
    /// в цьому періоді автоматично передаються заміщувачу на той самий час
    /// (якщо цей час є в графіку заміщувача і вільний, а пацієнт ще не має запису
    /// до заміщувача на цей день). Решта записів отримують
    /// статус «Потребує перенесення».
    /// Коди помилок: -1 дати, -2 перетин з іншою відсутністю, -3 невідповідний заміщувач.
    /// </summary>
    public int RegisterAbsence(DoctorAbsence absence, out int substituted)
    {
        substituted = 0;
        if (absence.DateTo < absence.DateFrom) return -1;

        bool overlaps = _db.DoctorAbsences.Any(a => a.DoctorId == absence.DoctorId
                                                    && a.DateFrom <= absence.DateTo && a.DateTo >= absence.DateFrom);
        if (overlaps) return -2;

        var doctor = _db.Doctors.Find(absence.DoctorId)!;
        Doctor? substitute = null;
        if (absence.SubstituteDoctorId != null)
        {
            substitute = _db.Doctors.Find(absence.SubstituteDoctorId);
            bool substituteAbsent = _db.DoctorAbsences.Any(a => a.DoctorId == absence.SubstituteDoctorId
                                                                && a.DateFrom <= absence.DateTo && a.DateTo >= absence.DateFrom);
            if (substitute == null || substitute.Id == doctor.Id || !substitute.IsActive
                || substitute.SpecialtyId != doctor.SpecialtyId || substituteAbsent)
                return -3;
        }

        using var transaction = _db.Database.BeginTransaction();

        _db.DoctorAbsences.Add(absence);

        var from = absence.DateFrom.Date;
        var to = absence.DateTo.Date.AddDays(1);
        var affected = _db.Appointments
            .Where(a => a.DoctorId == absence.DoctorId && a.StatusId == Statuses.Planned
                        && a.StartTime >= from && a.StartTime < to)
            .OrderBy(a => a.StartTime)
            .ToList();

        // Зайняті слоти заміщувача в цьому періоді
        var substituteBusy = substitute == null ? new List<DateTime>() : _db.Appointments
            .Where(a => a.DoctorId == substitute.Id && a.StartTime >= from && a.StartTime < to
                        && Statuses.Active.Contains(a.StatusId))
            .Select(a => a.StartTime).ToList();

        // Дні, на які пацієнт уже має запланований запис до заміщувача
        // (правило: один запис до того самого лікаря на день)
        var patientDays = substitute == null ? new HashSet<(int, DateTime)>() : _db.Appointments
            .Where(a => a.DoctorId == substitute.Id && a.StartTime >= from && a.StartTime < to
                        && a.StatusId == Statuses.Planned)
            .Select(a => new { a.PatientId, a.StartTime }).ToList()
            .Select(a => (a.PatientId, a.StartTime.Date)).ToHashSet();

        foreach (var a in affected)
        {
            bool canSubstitute = substitute != null
                                 && AllSlots(substitute, a.StartTime).Contains(a.StartTime)
                                 && !substituteBusy.Contains(a.StartTime)
                                 && !patientDays.Contains((a.PatientId, a.StartTime.Date));
            if (canSubstitute)
            {
                a.DoctorId = substitute!.Id;
                a.Note = $"Прийом веде {substitute.FullName} замість {doctor.FullName} ({absence.Reason.ToLower()})";
                substituteBusy.Add(a.StartTime);
                patientDays.Add((a.PatientId, a.StartTime.Date));
                substituted++;
            }
            else
            {
                a.StatusId = Statuses.NeedsTransfer;
                a.Note = $"Лікар відсутній ({absence.Reason.ToLower()} {absence.DateFrom:dd.MM}–{absence.DateTo:dd.MM})";
            }
        }

        _db.SaveChanges();
        transaction.Commit();
        return affected.Count - substituted;   // скільки записів ще потребують перенесення
    }

    /// <summary>
    /// Скасування помилкової дії реєстратора: повернути запис у статус «Заплановано».
    /// Для скасованого запису – лише якщо час ще не минув і слот вільний.
    /// </summary>
    public string? RevertToPlanned(Appointment appointment)
    {
        if (appointment.StatusId == Statuses.Planned) return "Запис уже заплановано.";
        if (appointment.StatusId == Statuses.NeedsTransfer) return "Цей запис потрібно перенести на іншого лікаря.";

        if (appointment.StatusId == Statuses.Cancelled)
        {
            var doctor = _db.Doctors.Find(appointment.DoctorId)!;
            var error = ValidateBooking(appointment.PatientId, doctor, appointment.StartTime, appointment.Id);
            if (error != null) return "Не можна відновити запис: " + error;
        }

        appointment.StatusId = Statuses.Planned;
        appointment.Note = "Статус повернуто реєстратором";
        try { _db.SaveChanges(); }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            return "Цей час уже зайнятий іншим записом.";
        }
        return null;
    }

    /// <summary>
    /// Переводить майбутні заплановані записи лікаря у «Потребує перенесення».
    /// onlyOutsideSchedule = true – лише ті, що не вписуються в (новий) графік.
    /// </summary>
    public int MarkFutureForTransfer(Doctor doctor, string note, bool onlyOutsideSchedule)
    {
        var future = _db.Appointments
            .Where(a => a.DoctorId == doctor.Id && a.StatusId == Statuses.Planned && a.StartTime > DateTime.Now)
            .ToList();

        int count = 0;
        foreach (var a in future)
        {
            if (onlyOutsideSchedule && AllSlots(doctor, a.StartTime).Contains(a.StartTime))
                continue; // запис вписується в новий графік – не чіпаємо
            a.StatusId = Statuses.NeedsTransfer;
            a.Note = note;
            count++;
        }
        _db.SaveChanges();
        return count;
    }

    /// <summary>Переносить запис на іншого лікаря (тієї ж спеціальності) та час</summary>
    public string? Transfer(Appointment appointment, int newDoctorId, DateTime newStart)
    {
        var oldDoctor = _db.Doctors.Find(appointment.DoctorId)!;
        var newDoctor = _db.Doctors.Find(newDoctorId);
        if (newDoctor == null) return "Лікаря не знайдено.";
        if (newDoctor.SpecialtyId != oldDoctor.SpecialtyId) return "Новий лікар має бути тієї ж спеціальності.";

        var error = ValidateBooking(appointment.PatientId, newDoctor, newStart, appointment.Id);
        if (error != null) return error;

        appointment.DoctorId = newDoctor.Id;
        appointment.StartTime = newStart;
        appointment.StatusId = Statuses.Planned;
        appointment.Note = $"Перенесено від лікаря {oldDoctor.FullName}";

        try { _db.SaveChanges(); }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            return "Цей час щойно зайняли, оберіть інший.";
        }
        return null;
    }

    // ---------- Завантаженість ----------

    /// <summary>
    /// Завантаженість кожного лікаря за період:
    /// % = зайняті слоти (Заплановано + Виконано + Неявка) / усі слоти робочих днів без днів відсутності × 100
    /// </summary>
    public List<WorkloadRow> DoctorWorkload(DateTime from, DateTime to, int? hospitalId)
    {
        from = from.Date;
        to = to.Date;
        var toExclusive = to.AddDays(1);

        var doctors = _db.Doctors
            .Include(d => d.Specialty)
            .Include(d => d.Department!).ThenInclude(dep => dep.Hospital)
            .Where(d => d.IsActive && (hospitalId == null || d.Department!.HospitalId == hospitalId))
            .ToList();

        // Завантажуємо записи і відсутності за період одним запитом (а не для кожного лікаря окремо)
        var booked = _db.Appointments
            .Where(a => a.StartTime >= from && a.StartTime < toExclusive && Statuses.Active.Contains(a.StatusId))
            .GroupBy(a => a.DoctorId)
            .Select(g => new { DoctorId = g.Key, Count = g.Count() })
            .ToDictionary(x => x.DoctorId, x => x.Count);

        var absences = _db.DoctorAbsences
            .Where(a => a.DateFrom <= to && a.DateTo >= from)
            .ToList();

        var rows = new List<WorkloadRow>();
        foreach (var d in doctors)
        {
            int slots = 0, absentDays = 0;
            for (var day = from; day <= to; day = day.AddDays(1))
            {
                if (!IsWorkday(day)) continue;
                bool absent = absences.Any(a => a.DoctorId == d.Id && a.DateFrom <= day && a.DateTo >= day);
                if (absent) { absentDays++; continue; }
                slots += AllSlots(d, day).Count;
            }

            rows.Add(new WorkloadRow
            {
                DoctorId = d.Id,
                Doctor = d.FullName,
                Specialty = d.Specialty?.Name ?? "",
                Department = d.Department?.Name ?? "",
                Hospital = d.Department?.Hospital?.Name ?? "",
                HospitalId = d.Department?.HospitalId ?? 0,
                Slots = slots,
                Booked = booked.GetValueOrDefault(d.Id),
                AbsentDays = absentDays
            });
        }
        return rows;
    }
}
