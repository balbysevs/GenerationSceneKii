var checks = new (string Name, Func<Task> Run)[]
{
    ("3D: внедрение ядра и сохранность результата", SpatialServiceChecks.Injection),
    ("3D: повторная запись, карта и отмена", SpatialServiceChecks.Saving),
    ("3D: смешанная серия и отмена", SpatialServiceChecks.MixedCancellation),
    ("Загрузка сцены: ошибки и дубли не меняют список", SessionChecks.CheckScenes),
    ("Настройки: независимая проверка и откат при ошибке", SessionChecks.CheckSettings),
    ("Пересчёт: ошибка сохраняет прежний результат", BatchChecks.CheckOldResult),
    ("Сохранение: сбой, повторная запись без пересчёта", BatchChecks.CheckSaveRecovery),
    ("Серия: продолжение после ошибки отдельной сцены", BatchChecks.CheckBatchFailure),
    ("Отмена серии сохраняет готовое; следующий запуск работает", BatchChecks.CheckCancellation),
    ("Архитектура: сервисы и ядро независимы от адаптеров", ServiceBoundaryChecks.CheckArchitecture),
    ("DI: расчёт использует внедрённое ядро и контракт сохранения", ServiceBoundaryChecks.CheckInjectedCalculation)
};
int failed = 0;
foreach (var (name, run) in checks)
{
    try { await run(); Console.WriteLine("PASS: " + name); }
    catch (Exception error) { failed++; Console.Error.WriteLine($"FAIL: {name}\n{error}"); }
}
Console.WriteLine($"Проверок: {checks.Length}; успешно: {checks.Length - failed}; ошибок: {failed}.");
return failed == 0 ? 0 : 1;
