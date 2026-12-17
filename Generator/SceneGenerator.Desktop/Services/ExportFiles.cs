using System;
using System.IO;
using System.Threading.Tasks;

namespace SceneGenerator.Desktop.Services;

public interface IExportFilePicker
{
    Task<string?> PickJsonAsync(string name);
}

internal static class ExportFiles
{
    // Выбор существующего имени уже подтверждён в системном диалоге.
    // Сохраняем старое содержимое, пока экспорт не завершится успешно.
    internal static async Task SaveAsAsync(string path, Func<string, Task> write)
    {
        string temporary = Path.Combine(Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.json");
        try
        {
            await write(temporary);
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}
