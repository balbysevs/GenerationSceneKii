using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SceneGenerator.Desktop.Services;

public sealed class StorageOutputFolderPicker : IOutputFolderPicker, IExportFilePicker
{
    private readonly TopLevel _owner;

    public StorageOutputFolderPicker(TopLevel owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
    }

    public async Task<string?> PickJsonAsync(string name)
    {
        using var file = await _owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Сохранить как", SuggestedFileName = name, DefaultExtension = "json",
            FileTypeChoices = [new FilePickerFileType("Сцена или результат JSON") { Patterns = ["*.json"] }],
            ShowOverwritePrompt = true
        });
        if (file is null) return null;
        return file.TryGetLocalPath() ?? throw new InvalidOperationException("Выберите локальный файл.");
    }

    public async Task<string?> PickFolderAsync()
    {
        if (!_owner.StorageProvider.CanPickFolder)
        {
            throw new InvalidOperationException("Выбор папки недоступен на этом устройстве.");
        }

        var folders = await _owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Выберите папку для JSON-файлов сцен",
            AllowMultiple = false
        });
        if (folders.Count == 0)
        {
            return null;
        }

        using var folder = folders[0];
        return folder.TryGetLocalPath()
            ?? throw new InvalidOperationException("Выберите папку на этом устройстве.");
    }
}
