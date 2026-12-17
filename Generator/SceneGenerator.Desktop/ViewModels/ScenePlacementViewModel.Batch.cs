using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using RadarPlacement.Core;
using RadarPlacement.Serialization;
using SceneGenerator.Core.Models;
using SceneGenerator.Serialization.Dto;

namespace SceneGenerator.Desktop.ViewModels;

public partial class ScenePlacementViewModel
{
    private IReadOnlyList<Scene> _scenes = Array.Empty<Scene>();
    public bool IsBatchAvailable => _scenes.Count > 1;
    public bool HasBatchResults => _results.Count > 1;
    public bool HasExportableResults => HasResult || HasBatchResults;

    private bool CanCalculateBatch() => CanEditParameters && IsBatchAvailable;
    private bool CanSaveBatch() => CanEditParameters && _folderPicker is not null && HasBatchResults;

    [RelayCommand]
    private void CancelCalculation()
    {
        CalculateCommand.Cancel();
        CalculateBatchCommand.Cancel();
    }

    [RelayCommand(CanExecute = nameof(CanCalculateBatch))]
    private async Task CalculateBatchAsync(CancellationToken cancellationToken)
    {
        if (!CanCalculateBatch()) return;
        var scenes = _scenes;
        IsCalculating = true;
        Error = string.Empty;
        int completed = 0;
        int failed = 0;
        var errors = new List<string>();
        try
        {
            bool requestOpenSky = CanToggleOpenSky ? OpenSky : _requestedOpenSky;
            var inputs = scenes.Select(scene =>
            {
                var input = _getSource?.Invoke(scene);
                bool openSky = scene.Mode == SceneMode.ThreeD && (requestOpenSky || input?.Unbounded == true);
                return (Scene: scene, Source: input?.Source ?? new SceneSourceDto { Type = "manual" },
                    Json: input?.OriginalJson, OpenSky: openSky);
            }).ToArray();
            var settings = inputs.Select(input => (input.Scene.Mode, input.OpenSky)).Distinct()
                .ToDictionary(key => key, key =>
                {
                    var value = ReadSettings(key.Mode == SceneMode.ThreeD, key.OpenSky);
                    SolverSettingsJson.Validate(value);
                    return value;
                });
            // Новая серия заменяет предыдущую только после проверки всех параметров.
            // При отмене или ошибке в экспорт попадут только завершённые сцены этого запуска.
            cancellationToken.ThrowIfCancellationRequested();
            _results.Clear();
            Placement = null;
            OnPropertyChanged(nameof(HasBatchResults));
            OnPropertyChanged(nameof(HasExportableResults));

            int current = 0;
            foreach (var input in inputs)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int number = ++current;
                string prefix = $"Сцена {number} из {scenes.Count} · ";
                Status = prefix + "Подготовка расчёта…";
                var progress = new Progress<SolverProgress2D>(update =>
                {
                    if (IsCalculating && current == number && !cancellationToken.IsCancellationRequested)
                        Status = prefix + DescribeProgress(update);
                });
                try
                {
                    var result = await _service.CalculateAsync(input.Scene, input.Source,
                        settings[(input.Scene.Mode, input.OpenSky)], progress, cancellationToken, input.Json);
                    cancellationToken.ThrowIfCancellationRequested();
                    _results[input.Scene] = result;
                    if (ReferenceEquals(_scene, input.Scene)) Placement = result;
                    completed++;
                }
                catch (Exception error) when (error is ArgumentException or FormatException or InvalidOperationException)
                {
                    failed++;
                    if (errors.Count < 8) errors.Add($"{input.Scene.Id}: {error.Message}");
                }
            }
            Status = BatchStatus($"Рассчитано сцен: {completed} из {scenes.Count}.", failed, errors);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Status = BatchStatus($"Расчёт отменён. Готовых сцен: {completed} из {scenes.Count}.", failed, errors);
        }
        catch (Exception error) when (error is ArgumentException or FormatException)
        {
            Status = string.Empty;
            Error = error.Message;
        }
        finally
        {
            IsCalculating = false;
            OnPropertyChanged(nameof(HasBatchResults));
            OnPropertyChanged(nameof(HasExportableResults));
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveBatch))]
    private async Task SaveBatchAsync()
    {
        if (!CanSaveBatch()) return;
        var results = _scenes.Select((scene, index) => (Number: index + 1, Scene: scene))
            .Where(item => _results.ContainsKey(item.Scene))
            .Select(item => (item.Number, Result: _results[item.Scene])).ToArray();
        bool includeCoverage = IncludeCoverageGrid;
        IsSaving = true;
        Error = string.Empty;
        try
        {
            string? parent = await _folderPicker!.PickFolderAsync();
            if (parent is null) return;
            string suffix = Guid.NewGuid().ToString("N")[..8];
            string directory = Path.Combine(parent, $"run-{DateTime.Now:yyyyMMdd-HHmmss}-{suffix}");
            Directory.CreateDirectory(directory);
            int saved = 0;
            var errors = new List<string>();
            foreach (var (number, result) in results)
            {
                try
                {
                    await _service.SaveAsync(result, Path.Combine(directory, $"scene-{number:D4}.solved.json"), includeCoverage);
                    saved++;
                }
                catch (Exception error) when (IsSettingsFileError(error))
                {
                    if (errors.Count < 8) errors.Add($"{result.Scene.Id}: {error.Message}");
                }
            }
            if (saved > 0) Exported?.Invoke(directory);
            Status = BatchStatus($"Сохранено результатов: {saved} из {results.Length}. Папка: {Path.GetFileName(directory)}.",
                results.Length - saved, errors);
        }
        catch (Exception error) when (IsSettingsFileError(error))
        {
            Error = error.Message;
        }
        finally
        {
            IsSaving = false;
        }
    }

    private string BatchStatus(string summary, int failed, List<string> errors)
    {
        if (failed == 0) return summary;
        Error = string.Join(Environment.NewLine, errors);
        return $"{summary} Ошибок: {failed}.";
    }
}
