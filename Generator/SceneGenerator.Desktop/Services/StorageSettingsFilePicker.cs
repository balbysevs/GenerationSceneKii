using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SceneGenerator.Desktop.Services;

public sealed class StorageSettingsFilePicker : ISettingsFilePicker, ISceneFilesPicker
{
    private readonly TopLevel _owner;
    private readonly bool _solverSettings;
    private static readonly FilePickerFileType JsonFiles = new("Файлы JSON")
    {
        Patterns = ["*.json"]
    };

    public StorageSettingsFilePicker(TopLevel owner, bool solverSettings = false)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
        _solverSettings = solverSettings;
    }

    public async Task<string?> PickOpenFileAsync()
    {
        if (!_owner.StorageProvider.CanOpen)
        {
            throw new InvalidOperationException("Выбор файла недоступен на этом устройстве.");
        }

        var files = await _owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = _solverSettings ? "Загрузить настройки решателя" : "Загрузить настройки генерации",
            AllowMultiple = false,
            FileTypeFilter = [JsonFiles]
        });
        if (files.Count == 0) return null;

        using var file = files[0];
        return file.TryGetLocalPath()
            ?? throw new InvalidOperationException("Выберите файл на этом устройстве.");
    }

    public async Task<IReadOnlyList<string>> PickSceneFilesAsync()
    {
        if (!_owner.StorageProvider.CanOpen)
            throw new InvalidOperationException("Выбор файлов недоступен на этом устройстве.");

        var files = await _owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Открыть сцены",
            AllowMultiple = true,
            FileTypeFilter = [JsonFiles]
        });
        var paths = new List<string>(files.Count);
        try
        {
            foreach (var file in files)
                paths.Add(file.TryGetLocalPath() ?? throw new InvalidOperationException("Выберите файлы на этом устройстве."));
        }
        finally
        {
            foreach (var file in files) file.Dispose();
        }
        return paths;
    }

    public async Task<string?> PickSaveFileAsync()
    {
        if (!_owner.StorageProvider.CanSave)
        {
            throw new InvalidOperationException("Сохранение файла недоступно на этом устройстве.");
        }

        using var file = await _owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _solverSettings ? "Сохранить настройки решателя" : "Сохранить настройки генерации",
            SuggestedFileName = _solverSettings ? "solver-settings.json" : "settings.json",
            DefaultExtension = "json",
            FileTypeChoices = [JsonFiles],

            ShowOverwritePrompt = false
        });
        return file is null ? null : file.TryGetLocalPath()
            ?? throw new InvalidOperationException("Выберите файл на этом устройстве.");
    }
}
