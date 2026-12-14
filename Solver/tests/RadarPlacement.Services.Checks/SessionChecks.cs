using RadarPlacement.Features;
using static ServiceFixtures;

internal static class SessionChecks
{
    /// <summary>Проверяет загрузку, обработку дубликатов и корректность списка при ошибке или удалении.</summary>
    internal static async Task CheckScenes()
    {
        var session = Session();
        var repository = new Scenes();
        var service = new SceneService(repository, session);
        repository.Fail = true;
        await Throws<IOException>(() => service.AddAsync("scene", default));
        Require(session.Scenes.Count == 0, "Ошибочная сцена попала в список.");
        repository.Fail = false;
        Require(await service.AddAsync("scene", default), "Сцена не добавлена.");
        Require(!await service.AddAsync("SCENE", default) && repository.Reads == 2, "Дубль прочитан повторно.");
        session.CurrentScene = session.Scenes[0];
        service.Remove(session.Scenes);
        Require(session.Scenes.Count == 0 && session.CurrentScene is null, "Удаление оставило сцену в списке или текущем выборе.");
    }

    /// <summary>Проверяет отказ от некорректных настроек и сохранность прежних параметров.</summary>
    internal static async Task CheckSettings()
    {
        var session = Session();
        var original = session.Settings;
        var repository = new SettingsStore { Value = Settings() with { Radars = new() { Radius = 1 } } };
        var service = new SettingsService(repository);
        await Throws<SettingsValidationException>(async () => session.SetSettings(await service.LoadAsync("settings", default)));
        Require(session.Settings == original, "Ошибочные настройки изменили сеанс.");
        await Throws<SettingsValidationException>(() => service.SaveAsync(repository.Value, "settings", false, default));
        Require(repository.Writes == 0, "Ошибочные настройки записаны.");
    }
}
