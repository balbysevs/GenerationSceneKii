// Здесь проверяется диалог вместе с реальными JSON-библиотекой, ядром и файловой системой.
// Ввод/вывод подменены только для воспроизводимости. В конце запускается отдельный процесс приложения.
var checks = new (string Name, Action Run)[]
{
    ("3D: смешанная серия, просмотр и экспорт карт", SpatialWorkflowChecks.Mixed),
    ("3D: бесконечная высота через консоль", SpatialWorkflowChecks.Unbounded),
    ("3D: настоящий процесс с расчётом и файлом", SpatialWorkflowChecks.Process),
    ("3D: параметры, JSON и неудачный пересчёт", SpatialSettingsChecks.EditAndRecover),
    ("3D: атомарное изменение параметров", SpatialSettingsChecks.AtomicEditing),
    ("Справка и ошибки аргументов не запускают расчёт", NavigationChecks.CheckArguments),
    ("Неверный пункт меню и EOF в середине изменения лимитов", NavigationChecks.CheckNavigation),
    ("Пример → расчёт → автоматическое сохранение → координаты", NavigationChecks.CheckDemoWorkflow),
    ("Пути с кавычками и кириллицей, дубли и повреждённые файлы", SceneLoadingChecks.CheckFileLoading),
    ("Папка: частичный успех, регистр расширения и отсутствие рекурсии", SceneLoadingChecks.CheckFolderLoading),
    ("Изменение параметров, границы и десятичная запятая", SettingsMenuChecks.CheckSettingsEditing),
    ("Ошибочные настройки сохраняют прежнее состояние", SettingsMenuChecks.CheckInvalidSettingsLoad),
    ("Подтверждение замены JSON-настроек", SettingsMenuChecks.CheckSettingsOverwrite),
    ("Серия продолжает работу после ошибки одной сцены", ResultChecks.CheckBatchFailure),
    ("Одинаковые имена файлов не перезаписывают результаты", ResultChecks.CheckDuplicateNames),
    ("Неудачный пересчёт сохраняет предыдущий результат и его параметры", ResultChecks.CheckOldResults),
    ("Повторный экспорт добавляет карты без повторного расчёта", ResultChecks.CheckCoverageExport),
    ("Отмена возвращает меню; следующий запуск получает новый токен", RecoveryChecks.CheckCancellationAndRetry),
    ("Отмена серии сохраняет уже готовые файлы", RecoveryChecks.CheckBatchCancellation),
    ("Ошибка сохранения оставляет результат в памяти для повторной записи", RecoveryChecks.CheckSavingRecovery),
    ("Удаление из списка не удаляет исходники и результаты", SceneLoadingChecks.CheckRemoval),
    ("Недоступная папка результатов возвращает меню до расчёта", RecoveryChecks.CheckOutputFailure),
    ("Настоящий процесс: справка, код ошибки и полный диалог через stdin", ProcessChecks.CheckRealProcess),
    ("Сменяемые экраны: сводка, расчёт, старые настройки и удаление сцены", ScreenChecks.Workflow),
    ("Экран ошибки остаётся до подтверждения", ScreenChecks.Error),
    ("Постраничный просмотр, изменение размера и длинный ввод", ScreenChecks.PagingAndInput),
    ("Прогресс заменяется на месте, отмена возвращает рабочее меню", ScreenChecks.ProgressAndCancellation),
    ("DI: transport зависит от контрактов сервисов", DependencyInjectionChecks.Boundaries),
    ("DI: меню использует внедрённые реализации сервисов", DependencyInjectionChecks.InjectedServices)
};
int failed = 0;
foreach (var (name, run) in checks)
{
    try { run(); Console.WriteLine("PASS: " + name); }
    catch (Exception exception) { failed++; Console.Error.WriteLine($"FAIL: {name}\n{exception}"); }
}
Console.WriteLine($"Проверок: {checks.Length}; успешно: {checks.Length - failed}; ошибок: {failed}.");
return failed == 0 ? 0 : 1;
