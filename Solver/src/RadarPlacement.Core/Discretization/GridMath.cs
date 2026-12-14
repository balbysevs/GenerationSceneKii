using RadarPlacement.Core.Configuration;

namespace RadarPlacement.Core.Discretization;

/// <summary>Общие безопасные вычисления размеров дискретной модели.</summary>
internal static class GridMath
{
    /// <summary>Округляет число делений стороны вверх и проверяет, что оно помещается в заданный лимит.</summary>
    internal static int Divisions(double length, double step, int limit)
    {
        // Проверка до приведения к int предотвращает переполнение при очень маленьком шаге.
        double value = Math.Max(1, Math.Ceiling(length / step));
        if (!double.IsFinite(value) || value > limit)
            throw new DiscretizationLimitExceededException(
                $"Число делений одной стороны превышает лимит {limit}. Увеличьте шаг или лимит.");
        return (int)value;
    }

    /// <summary>Проверяет, позволяет ли точность double различить крайние центры и границы сцены.</summary>
    internal static void CheckPrecision(double min, double length, int count)
    {
        double first = min + length * (0.5 / count);
        double last = min + length * ((count - 0.5) / count);
        if (first <= min || last >= min + length ||
            (count > 1 && (first >= min + length * (1.5 / count) ||
                           last <= min + length * ((count - 1.5) / count))))
            throw new ArgumentException("Шаг покрытия слишком мал для точности double при данных координатах.");
    }

    /// <summary>Оценивает размер битовых буферов до их выделения и проверяет лимит памяти.</summary>
    internal static void CheckMemoryLimit(DiscretizationSettings2D settings, int candidateCount, int radarCount, int words)
    {
        // C масок кандидатов, C+1 суффиксных объединений, K+1 рабочих масок поиска,
        // одна маска наблюдаемости и одна итоговая маска. Вычисляем ДО больших выделений памяти.
        long bufferCount = 2L * candidateCount + Math.Min(radarCount, candidateCount) + 4;
        long requiredBytes = bufferCount * words * sizeof(ulong);
        if (requiredBytes > settings.MaxBitsetBytes)
            throw new DiscretizationLimitExceededException(
                $"Битовые буферы требуют {requiredBytes} байт, лимит — {settings.MaxBitsetBytes}. " +
                "Увеличьте шаги дискретизации или MaxBitsetBytes.");
    }
}
