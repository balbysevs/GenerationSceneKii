using System.Collections.Generic;
using System.Threading.Tasks;

namespace SceneGenerator.Desktop.Services;

public interface ISceneFilesPicker
{
    Task<IReadOnlyList<string>> PickSceneFilesAsync();
}
