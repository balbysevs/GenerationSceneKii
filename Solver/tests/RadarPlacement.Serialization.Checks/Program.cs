// Исполняемый проект автономных проверок. Это не пользовательское консольное приложение.
// Все проверки используют настоящий JSON экспортёра, сохранённый в Fixtures, и его мутации.
var checks = new (string Name, Action Run)[]
{
    ("3D: формат генератора и бесконечная высота", SpatialInputChecks.Scenes),
    ("3D: настройки и стоимость", SpatialInputChecks.Settings),
    ("3D: экспорт координат и всех битов покрытия", SpatialOutputChecks.Result),
    ("3D: файлы, бесконечный объём и отмена", SpatialFileChecks.Files),
    ("Совместимость с настоящим экспортом первой команды", SceneContractChecks.CheckGeneratorFixture),
    ("Сцена без помех и оба направления обхода прямоугольника", SceneContractChecks.CheckRectangleOrder),
    ("Несколько КИИ и ссылки на исходные крыши", SceneContractChecks.CheckMultipleRoofs),
    ("Режим 3D в загрузчике 2D и несовпадение версии с числом КИИ", SceneContractChecks.CheckUnsupportedScenes),
    ("Обязательные поля и типы значений", SceneContractChecks.CheckRequiredFields),
    ("Система координат, плоская земля и область наблюдения", SceneContractChecks.CheckConventions),
    ("Правила установки: ссылка на КИИ, поверхность, разрешённые позиции", SceneContractChecks.CheckPlacementRules),
    ("Геометрия: диагонали, поворот, отверстия и повторные вершины", InvalidSceneChecks.CheckInvalidGeometry),
    ("Дворы в КИИ и помехах: чтение, расчёт 2D и 3D, экспорт", CourtyardChecks.CalculateAndExport),
    ("Объекты: границы, пересечения, идентификаторы и порядок", InvalidSceneChecks.CheckInvalidObjects),
    ("Высоты 2D и неограниченные числа не принимаются молча", InvalidSceneChecks.CheckNumbers),
    ("Повреждённый JSON, повторные ключи и строгий синтаксис", InvalidSceneChecks.CheckSyntax),
    ("Ограничения размера и глубины документа", InvalidSceneChecks.CheckReadLimits),
    ("Настройки: обязательные поля и значения по умолчанию", SettingsChecks.CheckDefaultSettings),
    ("Настройки: границы ТЗ и ошибки с путями", SettingsChecks.CheckSettingsRanges),
    ("Настройки: неизвестные имена, null и некорректные лимиты", SettingsChecks.CheckSettingsStructure),
    ("Настройки: полный цикл записи и чтения, культура ru-RU", SettingsChecks.CheckSettingsRoundTrip),
    ("Результат: сохранность исходной сцены и дополнительных полей", ResultChecks.CheckResultPreservation),
    ("Результат: координаты, ссылки, настройки и показатели", ResultChecks.CheckResultContract),
    ("Результат: все биты общей и индивидуальных карт", CoverageGridChecks.CheckGridExport),
    ("Результат: пустая сетка и null вместо неопределённого процента", CoverageGridChecks.CheckEmptyCoverage),
    ("Результат: дубли позиций и уникальные идентификаторы", ResultChecks.CheckRadarIdentifiers),
    ("Результат: защита от чужой сцены и повторного импорта результата", ResultChecks.CheckResultAssociation),
    ("Файлы: чтение UTF-8 и BOM синхронно и асинхронно", FileChecks.CheckFileReading),
    ("Файлы: повреждённый UTF-8, отсутствие файла, размер", FileChecks.CheckFileErrors),
    ("Файлы: сохранение, явная перезапись, очистка временных файлов", FileChecks.CheckFileSaving),
    ("Отмена чтения, записи и экспорта без изменения готового файла", FileChecks.CheckCancellation)
};

int failed = 0;
foreach (var (name, run) in checks)
{
    try { run(); Console.WriteLine("PASS: " + name); }
    catch (Exception exception) { failed++; Console.Error.WriteLine($"FAIL: {name}\n{exception}"); }
}
Console.WriteLine($"Проверок: {checks.Length}; успешно: {checks.Length - failed}; ошибок: {failed}.");
return failed == 0 ? 0 : 1;
