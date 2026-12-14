# Консоль SceneGen

`RadarPlacement.Console` объединяет генератор и решатель в одном терминале.
Оба экрана используют библиотеки SceneGen и RadarPlacement для расчётов и JSON.

## Запуск на Windows

Самый простой вариант — открыть `Console/Start-Console.cmd` двойным щелчком.
Скрипт переходит в папку проекта, собирает консоль и запускает меню. Нужен установленный
.NET 8 SDK или новее. Отдельные NuGet-пакеты для консоли не добавлены.

Из PowerShell в корне проекта:

```powershell
.\Console\Start-Console.cmd
```

Также можно собрать решение и запустить программу напрямую:

```powershell
dotnet build GenerationSceneKii.sln --configuration Release --disable-build-servers -m:1
dotnet run --project Console/src/RadarPlacement.Console --configuration Release --no-build
```

В Visual Studio откройте `GenerationSceneKii.sln` и выберите **RadarPlacement.Console**
запускаемым проектом. Консоль показывает полные пути, рассчитанные от рабочей папки запуска.

Запуск `Start-Console.cmd` использует корень проекта как рабочую папку. В нём находятся `Input` и `Result`.
Сам скрипт хранится с окончаниями строк CRLF; правило закреплено в `.gitattributes`,
поскольку `cmd.exe` некорректно обрабатывал исходную версию с LF.

## Генерация и решение

1. Выберите **1 — Генератор**. Скопируйте настройки в `Input/Generator/settings.json`. Экран указывает путь к [примеру настроек](../Generator/examples/generator-settings.json).
2. Выберите **1 — Сгенерировать**. Новая серия сохраняется в `Result/Generated/run-…`, и открывается решатель с этой серией.
3. Выберите **1 — Рассчитать**, когда готовы запустить расчёт. Консоль выводит координаты радаров, покрытие, время расчёта и, для 3D, высоты и стоимость вышек. Файлы решений сохраняются в `Result/Solved/run-…`.

Свои сцены можно рассчитать через **2 — Решатель для своих сцен** в главном меню.
Положите исходные JSON непосредственно в `Input/Solver/Scenes` и выберите **1 — Рассчитать**.
Для любого способа запуска файл `Input/Solver/solver-settings.json` задаёт параметры решателя.
Если файла нет, используются стандартные параметры. [Пример настроек решателя](../Solver/examples/solver-settings-3d.json).

В папке `Input/Solver/Scenes` консоль ищет файлы `.json` и `.JSON`. Она сообщает
об ошибке конкретного файла и продолжает работу с остальными сценами в серии.
Для отмены операции нажмите **Ctrl+C**. В длинном отчёте **PgUp/PgDn** переключают страницы.

## Пакетный запуск

Та же консоль принимает файлы напрямую через `--batch`. Из корня проекта:

`.\Console\Start-Console.cmd --batch Solver/examples/solver-settings-2d.json Solver/examples/scene-2d.json`

Решения пакетного запуска сохраняются в новой папке `Result/run-…`.
