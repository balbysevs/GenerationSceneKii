using System.Text.Json;
using RadarPlacement.Core.Models;

namespace RadarPlacement.Serialization;

/// <summary>Проверенная пространственная сцена с исходным JSON для экспорта результата.</summary>
public sealed class SceneDocument3D
{
    /// <summary>Модель, передаваемая вычислительному ядру.</summary>
    public Scene3D Scene { get; }
    /// <summary>Идентификатор сцены.</summary>
    public string SceneId { get; }
    /// <summary>Идентификатор единственного КИИ.</summary>
    public string KiiObjectId { get; }
    /// <summary>Исходные поля, включая дополнительные метаданные.</summary>
    public JsonElement OriginalJson { get; }

    /// <summary>Связывает модель с проверенным документом генератора.</summary>
    internal SceneDocument3D(Scene3D scene, string sceneId, string kiiId, JsonElement root)
    {
        Scene = scene;
        SceneId = sceneId;
        KiiObjectId = kiiId;
        OriginalJson = root;
    }
}
