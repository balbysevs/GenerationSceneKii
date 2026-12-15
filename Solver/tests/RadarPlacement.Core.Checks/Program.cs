// Автономные проверки без NuGet и без тестового фреймворка.
// Этот исполняемый проект нужен только разработчику: пользовательского CLI здесь нет.
// При первом упавшем сценарии печатается ошибка; остальные сценарии всё равно выполняются.
var checks = new (string Name, Action Run)[]
{
    ("Геометрия: конечные координаты и положительные размеры", GeometryChecks.CheckGeometryValidation),
    ("Сцена: границы, пересечения, касания и независимость от входного списка", GeometryChecks.CheckSceneValidation),
    ("Кандидаты: углы, центр, порядок, фактический шаг", GeometryChecks.CheckCandidates),
    ("Контуры крыш, дворы и видимость в 2D и 3D", GeometryChecks.CheckPolygons),
    ("Видимость: радиус, непрозрачность помех и прозрачность КИИ", GeometryChecks.CheckVisibility),
    ("Видимость: касание угла, параллельный луч и начало на границе", GeometryChecks.CheckBoundaryRays),
    ("Поиск: контрпример для жадного алгоритма", SearchChecks.CheckGreedyCounterexample),
    ("Поиск: 200 случайных задач против независимого полного перебора", SearchChecks.CheckRandomSearch),
    ("Поиск: одинаковые, пустые маски и единственный вариант", SearchChecks.CheckDegenerateMasks),
    ("Полный расчёт: 24 сцены против независимого перебора позиций", SolverChecks.CheckSceneOptima),
    ("Полный расчёт: радиусы 3000–7000 м на сцене из диапазонов ТЗ", SolverChecks.CheckRealScale),
    ("Карта: одинаковые площади, сдвинутая сцена, неполные шаги", GridChecks.CheckGridGeometry),
    ("Карта: индивидуальное покрытие и отсутствие двойного учёта", GridChecks.CheckCoverageMap),
    ("Ровно 10 радаров при пяти кандидатах", GridChecks.CheckRepeatedPositions),
    ("Пустая наблюдаемая сетка: нулевой объём выборки и неопределённый процент", GridChecks.CheckEmptyGrid),
    ("Настройки: некорректные значения отклоняются", LimitChecks.CheckSettingsValidation),
    ("Лимиты: позиции, ячейки, память и чрезвычайно мелкая сетка", LimitChecks.CheckLimits),
    ("Отмена: до начала, при видимости и в точном поиске", ExecutionChecks.CheckCancellation),
    ("Прогресс: последовательность стадий и завершение", ExecutionChecks.CheckProgress),
    ("Повторяемость результата и параллельные вызовы одного экземпляра", ExecutionChecks.CheckDeterminism),
    ("Публичные коллекции защищены от изменения", ExecutionChecks.CheckReadOnlyResults),
    ("3D: объём и поиск против независимого полного перебора", SpatialChecks.CheckOptimum),
    ("3D: открытое небо, ограничения и отмена", SpatialChecks.CheckOpenSkyAndLimits)
};

int failures = 0;
foreach (var (name, run) in checks)
{
    try
    {
        run();
        Console.WriteLine($"PASS: {name}");
    }
    catch (Exception exception)
    {
        failures++;
        Console.Error.WriteLine($"FAIL: {name}\n{exception}");
    }
}
Console.WriteLine($"Проверок: {checks.Length}; успешно: {checks.Length - failures}; ошибок: {failures}.");
return failures == 0 ? 0 : 1;
