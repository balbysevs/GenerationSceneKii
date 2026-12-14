using System.Runtime.CompilerServices;
using RadarPlacement.Serialization;

namespace RadarPlacement.Features.Repositories;

/// <summary>Связывает снимок с исходным документом для экспорта, пока снимок используется сеансом.</summary>
public sealed class SceneDocumentStore
{
    private readonly ConditionalWeakTable<SceneSnapshot, SceneDocument2D> _documents = new();
    private readonly ConditionalWeakTable<SceneSnapshot, SceneDocument3D> _spatialDocuments = new();

    /// <summary>Регистрирует пространственный документ и возвращает его снимок.</summary>
    internal SceneSnapshot Add(SceneDocument3D document)
    {
        var snapshot = new SceneSnapshot(document.Scene, document.SceneId);
        _spatialDocuments.Add(snapshot, document);
        return snapshot;
    }

    /// <summary>Возвращает исходные поля пространственного документа для экспорта.</summary>
    internal SceneDocument3D GetSpatial(SceneSnapshot snapshot) => _spatialDocuments.TryGetValue(snapshot, out var document)
        ? document : throw new ArgumentException("Исходный документ 3D отсутствует.");

    /// <summary>Создаёт снимок сцены и связывает его с исходным JSON для последующего экспорта.</summary>
    internal SceneSnapshot Add(SceneDocument2D document)
    {
        var snapshot = new SceneSnapshot(document.Scene, document.SceneId);
        _documents.Add(snapshot, document);
        return snapshot;
    }

    /// <summary>Находит исходный документ по экземпляру снимка сцены.</summary>
    internal SceneDocument2D Get(SceneSnapshot snapshot) => _documents.TryGetValue(snapshot, out var document)
        ? document : throw new ArgumentException("Исходный документ сцены отсутствует.");
}
