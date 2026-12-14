namespace HospitalRegistry.Models;

/// <summary>Коди статусів запису (збігаються з таблицею AppointmentStatuses)</summary>
public static class Statuses
{
    public const byte Planned = 1;        // Заплановано
    public const byte Done = 2;           // Виконано
    public const byte Cancelled = 3;      // Скасовано
    public const byte NoShow = 4;         // Неявка
    public const byte NeedsTransfer = 5;  // Потребує перенесення

    // "Активні" статуси займають слот лікаря і рахуються в завантаженості
    public static readonly byte[] Active = { Planned, Done, NoShow };

    public static string Name(byte id) => id switch
    {
        Planned => "Заплановано",
        Done => "Виконано",
        Cancelled => "Скасовано",
        NoShow => "Неявка",
        NeedsTransfer => "Потребує перенесення",
        _ => "?"
    };

    // CSS-клас кольорової позначки статусу (Bootstrap)
    public static string Badge(byte id) => id switch
    {
        Planned => "bg-primary",
        Done => "bg-success",
        Cancelled => "bg-secondary",
        NoShow => "bg-danger",
        NeedsTransfer => "bg-warning text-dark",
        _ => "bg-light"
    };
}

/// <summary>Ролі користувачів</summary>
public static class Roles
{
    public const string Patient = "Patient";
    public const string Registrar = "Registrar";
    public const string Doctor = "Doctor";
    public const string Admin = "Admin";

    public static string Name(string role) => role switch
    {
        Patient => "Пацієнт",
        Registrar => "Реєстратор",
        Doctor => "Лікар",
        Admin => "Адміністратор",
        _ => role
    };
}

// Причини відсутності лікаря, робочі дні, пороги дашборду та інші параметри –
// у файлі appsettings.json (розділ "Registry", клас RegistrySettings)
