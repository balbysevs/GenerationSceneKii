using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using RadarPlacement.Serialization;
using SceneGenerator.Core.Models;
using SceneGenerator.Desktop.Services;
using SceneGenerator.Serialization;

namespace SceneGenerator.Desktop.ViewModels;

public partial class MainViewModel
{
    private readonly Dictionary<Scene, ImportedSceneDocument> _sceneDocuments = new();

    private readonly Dictionary<Scene, string> _warnings = new();

    private static string? CheckSolver(ImportedSceneDocument document)
    {
        try
        {
            if (document.Scene.Mode == SceneMode.ThreeD) new SceneJsonReader3D().Parse(document.Json);
            else new SceneJsonReader2D().Parse(document.Json);
            return null;
        }
        catch (Exception error) when (IsSceneFileError(error)) { return error.Message; }
    }

    private bool CanOpenScenes => CanEditSettings && _settingsFilePicker is ISceneFilesPicker;

    [RelayCommand(CanExecute = nameof(CanOpenScenes))]
    /// <summary>Добавляет успешно прочитанные сцены к открытому списку и сообщает об ошибках отдельных файлов.</summary>
    private async Task OpenSceneFilesAsync()
    {
        if (!CanOpenScenes || _settingsFilePicker is not ISceneFilesPicker picker) return;

        IsWorkingWithSettings = true;
        ErrorMessage = string.Empty;
        try
        {
            var paths = await picker.PickSceneFilesAsync();
            if (paths.Count == 0) return;

            StatusText = "Открытие сцен…";
            var loaded = new List<ImportedSceneDocument>();
            var errors = new List<string>();
            var importer = new JsonSceneImporter();
            foreach (string path in paths)
            {
                try
                {
                    string json = await SceneFileSolver.ReadInputAsync(path);
                    StatusText = $"Проверка сцены {loaded.Count + errors.Count + 1} из {paths.Count}…";
                    var document = await Task.Run(() => importer.Parse(json));
                    loaded.Add(document);
                    if (await Task.Run(() => CheckSolver(document)) is { } warning)
                    {
                        _warnings[document.Scene] = warning;
                        errors.Add($"{Path.GetFileName(path)} доступна для просмотра. Расчёт недоступен. {warning}");
                    }
                }
                catch (Exception error) when (IsSceneFileError(error))
                {
                    errors.Add($"{Path.GetFileName(path)}: {error.Message}");
                }
            }

            if (loaded.Count > 0)
            {
                foreach (var document in loaded) _sceneDocuments.Add(document.Scene, document);
                Scenes = Array.AsReadOnly(Scenes.Concat(loaded.Select(document => document.Scene)).ToArray());
                SelectedScene = loaded[0].Scene;
            }

            ErrorMessage = string.Join(Environment.NewLine, errors);
            StatusText = $"Открыто сцен: {loaded.Count} из {paths.Count}.";
        }
        catch (Exception error) when (IsSceneFileError(error))
        {
            ErrorMessage = error.Message;
            StatusText = "Не удалось открыть сцены.";
        }
        finally
        {
            IsWorkingWithSettings = false;
        }
    }

    private static bool IsSceneFileError(Exception error) => error is IOException or UnauthorizedAccessException
        or FormatException or ArgumentException or InvalidOperationException or JsonException or NotSupportedException;
}
