namespace HospitalRegistry.Services;

/// <summary>
/// Перевірка РНОКПП (реєстраційний номер облікової картки платника податків, 10 цифр).
/// Структура номера:
///   цифри 1–5 – кількість днів від 31.12.1899 до дати народження;
///   цифри 6–8 – порядковий номер;
///   цифра 9   – стать (непарна – чоловіча, парна – жіноча);
///   цифра 10  – контрольна, обчислюється з перших дев'яти.
/// </summary>
public static class TaxIdValidator
{
    private static readonly int[] Weights = { -1, 5, 7, 9, 4, 6, 10, 5, 7 };

    /// <summary>Контрольна цифра для перших 9 цифр</summary>
    public static int ControlDigit(string first9)
    {
        int sum = 0;
        for (int i = 0; i < 9; i++)
            sum += (first9[i] - '0') * Weights[i];
        return sum % 11 % 10;
    }

    /// <summary>Рівно 10 цифр</summary>
    public static bool HasFormat(string? taxId) => taxId != null && taxId.Length == 10 && taxId.All(char.IsDigit);

    /// <summary>10 цифр і правильна контрольна цифра</summary>
    public static bool IsValid(string? taxId)
    {
        if (taxId == null || taxId.Length != 10 || !taxId.All(char.IsDigit)) return false;
        return ControlDigit(taxId) == taxId[9] - '0';
    }

    /// <summary>Чи відповідають перші 5 цифр даті народження</summary>
    public static bool MatchesBirthDate(string taxId, DateTime birthDate)
    {
        int days = (birthDate.Date - new DateTime(1899, 12, 31)).Days;
        return taxId.Substring(0, 5) == days.ToString("D5");
    }

    /// <summary>Генерує коректний номер (для тестових даних)</summary>
    public static string Generate(DateTime birthDate, bool male, Random rnd)
    {
        int days = (birthDate.Date - new DateTime(1899, 12, 31)).Days;
        int serial = rnd.Next(0, 1000);
        int gender = rnd.Next(0, 5) * 2 + (male ? 1 : 0);
        string first9 = $"{days:D5}{serial:D3}{gender}";
        return first9 + ControlDigit(first9);
    }
}

/// <summary>Спільні перевірки даних пацієнта</summary>
public static class PatientChecks
{
    /// <summary>Текст помилки РНОКПП або null, якщо все добре</summary>
    public static string? TaxIdError(string? taxId, DateTime birthDate)
    {
        if (string.IsNullOrEmpty(taxId) || taxId.Length != 10 || !taxId.All(char.IsDigit))
            return "РНОКПП – це 10 цифр.";
        if (!TaxIdValidator.IsValid(taxId))
            return "Невірний РНОКПП: не збігається контрольна цифра (перевірте, чи немає помилки).";
        if (!TaxIdValidator.MatchesBirthDate(taxId, birthDate))
            return "РНОКПП не відповідає даті народження (перші 5 цифр кодують дату народження).";
        return null;
    }
}
