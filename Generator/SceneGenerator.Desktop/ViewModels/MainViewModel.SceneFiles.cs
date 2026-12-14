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
                    loaded.Add(await Task.Run(() => importer.Parse(json)));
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
