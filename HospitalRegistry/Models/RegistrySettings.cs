namespace HospitalRegistry.Models;

/// <summary>
/// Налаштування системи з розділу "Registry" файлу appsettings.json.
/// Усі параметри, які раніше були зашиті в код, змінюються тут – без перекомпіляції програми.
/// </summary>
public class RegistrySettings
{
    /// <summary>На скільки днів наперед можна записатися</summary>
    public int MaxDaysAhead { get; set; } = 30;

    /// <summary>Не пізніше ніж за скільки годин пацієнт може сам скасувати/перенести запис</summary>
    public int CancelHoursLimit { get; set; } = 2;

    /// <summary>Тривалість прийому за замовчуванням для нового лікаря, хв</summary>
    public int DefaultSlotMinutes { get; set; } = 20;

    /// <summary>Робочі дні тижня (англійські назви: Monday … Sunday)</summary>
    public string[] WorkingDays { get; set; } = Array.Empty<string>();

    /// <summary>Поріг перевантаження лікаря на дашборді, %</summary>
    public double OverloadedPercent { get; set; } = 85;

    /// <summary>Поріг недовантаження лікаря на дашборді, %</summary>
    public double UnderloadedPercent { get; set; } = 40;

    /// <summary>Скільки неявок вважати «часто не приходить»</summary>
    public int NoShowWarning { get; set; } = 3;

    /// <summary>Причини відсутності лікаря</summary>
    public string[] AbsenceReasons { get; set; } = Array.Empty<string>();

    // Масиви за замовчуванням порожні: значення беруться з appsettings.json
    // (інакше .NET додав би значення з файлу до значень за замовчуванням).
    public string[] WorkingDaysOrDefault => WorkingDays.Length > 0
        ? WorkingDays : new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" };
    public string[] AbsenceReasonsOrDefault => AbsenceReasons.Length > 0
        ? AbsenceReasons : new[] { "Лікарняний", "Відпустка", "Відрядження" };

    /// <summary>Тривалість сесії користувача, год</summary>
    public int SessionHours { get; set; } = 8;

    /// <summary>Чи заповнювати порожню БД демонстраційними даними</summary>
    public bool SeedDemoData { get; set; } = true;

    /// <summary>Перший адміністратор, який створюється автоматично в порожній БД</summary>
    public string InitialAdminLogin { get; set; } = "admin";
    public string InitialAdminPassword { get; set; } = "admin123";
}
