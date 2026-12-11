using RadarPlacement.Features;

namespace RadarPlacement.ConsoleApp;

internal sealed partial class SceneTransport
{
    private void ListScenes()
    {
        for (int i = 0; i < Session.Scenes.Count; i++)
        {
            var entry = Session.Scenes[i];
            string status = entry.Result is null ? "не рассчитана" :
                entry.UsesSettings(Session.Settings) ? "готова" : "результат с другими настройками";
            if (entry.Result is not null && entry.SavedPath is null) status += "; не сохранена";
            if (entry.LastFailure is not null) status += "; последняя попытка не завершена";
            _ui.Line($"{i + 1}. {ConsoleUi.Safe(Path.GetFileName(entry.SourcePath))} — {ConsoleUi.Safe(entry.Document.SceneId)} [{status}]");
        }
    }

    internal SceneEntry[] SelectScenes(string action)
    {
        if (Session.Scenes.Count == 0)
        {
            _ui.Line("Сначала добавьте сцену: пункт 1, 2 или 8.");
            return [];
        }
        ListScenes();
        string selection = _ui.Read(action + " — номер сцены [Enter или «все» — все; 0 — назад]: ");
        if (selection == "0") return [];
        if (selection.Length == 0 || selection.Equals("все", StringComparison.OrdinalIgnoreCase) || selection == "*")
        {
            Session.CurrentScene = Session.Scenes[0];
            return Session.Scenes.ToArray();
        }
        if (int.TryParse(selection, out int number) && number >= 1 && number <= Session.Scenes.Count)
        {
            Session.CurrentScene = Session.Scenes[number - 1];
            return [Session.Scenes[number - 1]];
        }
        _ui.Line("Такого номера сцены нет.");
        return [];
    }

    internal void RemoveScenes()
    {
        var selected = SelectScenes("Убрать из списка");
        if (selected.Length == 0) return;
        if ((selected.Length > 1 || selected.Any(s => s.Result is not null && s.SavedPath is null)) &&
            !_ui.Confirm($"Убрать {selected.Length} сцен из памяти сеанса? Файлы на диске останутся")) return;
        scenes.Remove(selected);
        _ui.Line($"Из списка убрано: {selected.Length}. Файлы не удалялись.");
    }
}
