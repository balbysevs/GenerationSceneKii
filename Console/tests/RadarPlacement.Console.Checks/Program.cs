var checks = new (string Name, Action Run)[]
{
    ("Единая консоль передаёт сгенерированные сцены и ждёт запуска расчёта", UnifiedConsoleChecks.GeneratedWorkflow),
    ("Поиск сцен в пустой входной папке и возврат в меню", UnifiedConsoleChecks.EmptySceneDirectory),
    ("Поиск своих сцен, расчёт 2D и 3D и пропуск повреждённого файла", UnifiedConsoleChecks.DirectSolver),
    ("Настоящий процесс: справка и коды ошибок аргументов", ProcessChecks.CheckArguments),
    ("Пакетный запуск той же консоли с готовыми файлами", ProcessChecks.CheckBatch),
    ("Постраничный просмотр, изменение размера и длинный ввод", ScreenChecks.PagingAndInput),
    ("Прогресс на экране заменяется на месте", ScreenChecks.Progress)
};

int failed = 0;
foreach (var (name, run) in checks)
{
    try { run(); Console.WriteLine("PASS: " + name); }
    catch (Exception exception) { failed++; Console.Error.WriteLine($"FAIL: {name}\n{exception}"); }
}
Console.WriteLine($"Проверок: {checks.Length}; успешно: {checks.Length - failed}; ошибок: {failed}.");
return failed == 0 ? 0 : 1;
