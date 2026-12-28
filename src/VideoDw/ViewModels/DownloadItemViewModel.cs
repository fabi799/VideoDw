using System.Diagnostics;
using System.IO;
using VideoDw.Core.Models;

namespace VideoDw.ViewModels;

public sealed class DownloadItemViewModel : ObservableObject
{
    private string _displayTitle;
    private DownloadStatus _status = DownloadStatus.Queued;
    private double _progress;
    private bool _isIndeterminate;
    private string _speedText = string.Empty;
    private string _etaText = string.Empty;
    private string _errorMessage = string.Empty;
    private string? _outputFilePath;

    public DownloadItemViewModel(
        DownloadRequest request,
        Action<DownloadItemViewModel> onCancel,
        Action<DownloadItemViewModel> onRetry,
        Action<DownloadItemViewModel> onRemove,
        Action onOpenLogs)
    {
        Request = request;
        _displayTitle = request.Url;

        CancelCommand = new RelayCommand(() => onCancel(this), () => CanCancel);
        RetryCommand = new RelayCommand(() => onRetry(this), () => CanRetry);
        RemoveCommand = new RelayCommand(() => onRemove(this));
        OpenFileOrFolderCommand = new RelayCommand(OpenFileOrFolder, () => CanOpen);
        OpenLogsCommand = new RelayCommand(onOpenLogs);
    }

    public Guid Id { get; } = Guid.NewGuid();
    public DownloadRequest Request { get; }
    public string Url => Request.Url;
    public DownloadFormat Format => Request.Format;
    public string FormatBadge => Format == DownloadFormat.Mp3
        ? $"MP3 · {Request.AudioQuality.ToShortBadge()}"
        : $"MP4 · {Request.VideoQuality.ToShortBadge()}";
    public string ClipBadge => Request.TimeRange is { IsEmpty: false } r ? r.ToDisplayString() : string.Empty;
    public bool HasClip => !string.IsNullOrEmpty(ClipBadge);

    public CancellationTokenSource? Cancellation { get; set; }

    public string DisplayTitle
    {
        get => _displayTitle;
        set => SetProperty(ref _displayTitle, value);
    }

    public DownloadStatus Status
    {
        get => _status;
        set
        {
            if (SetProperty(ref _status, value))
            {
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(IsActive));
                OnPropertyChanged(nameof(CanCancel));
                OnPropertyChanged(nameof(CanRetry));
                OnPropertyChanged(nameof(CanOpen));
                OnPropertyChanged(nameof(HasError));
                CancelCommand.RaiseCanExecuteChanged();
                RetryCommand.RaiseCanExecuteChanged();
                OpenFileOrFolderCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string StatusText => Status switch
    {
        DownloadStatus.Queued => "En cola",
        DownloadStatus.Downloading => "Descargando",
        DownloadStatus.Processing => "Procesando",
        DownloadStatus.Completed => "Completado",
        DownloadStatus.Canceled => "Cancelado",
        DownloadStatus.Error => "Error",
        _ => string.Empty
    };

    public bool IsActive => Status is DownloadStatus.Queued or DownloadStatus.Downloading or DownloadStatus.Processing;
    public bool CanCancel => IsActive;
    public bool CanRetry => Status is DownloadStatus.Error or DownloadStatus.Canceled;
    public bool CanOpen => Status == DownloadStatus.Completed;
    public bool HasError => Status == DownloadStatus.Error;

    public double Progress
    {
        get => _progress;
        set
        {
            if (SetProperty(ref _progress, value))
            {
                OnPropertyChanged(nameof(ProgressSummary));
            }
        }
    }

    public bool IsIndeterminate
    {
        get => _isIndeterminate;
        set => SetProperty(ref _isIndeterminate, value);
    }

    public string SpeedText
    {
        get => _speedText;
        set
        {
            if (SetProperty(ref _speedText, value))
            {
                OnPropertyChanged(nameof(ProgressSummary));
            }
        }
    }

    public string EtaText
    {
        get => _etaText;
        set
        {
            if (SetProperty(ref _etaText, value))
            {
                OnPropertyChanged(nameof(ProgressSummary));
            }
        }
    }

    public string ProgressSummary
    {
        get
        {
            if (Status == DownloadStatus.Completed)
            {
                return "100%";
            }

            if (Status == DownloadStatus.Processing)
            {
                var procParts = new List<string> { "Procesando" };
                if (!string.IsNullOrWhiteSpace(EtaText))
                {
                    procParts.Add(EtaText);
                }
                if (!string.IsNullOrWhiteSpace(SpeedText))
                {
                    procParts.Add(SpeedText);
                }
                return procParts.Count > 1 ? string.Join("  ·  ", procParts) : "Procesando archivo...";
            }

            if (Status == DownloadStatus.Queued)
            {
                return "Esperando turno...";
            }

            if (Status == DownloadStatus.Canceled)
            {
                return "Cancelado por el usuario";
            }

            if (Status == DownloadStatus.Error)
            {
                return string.IsNullOrWhiteSpace(ErrorMessage) ? "Error durante la descarga" : ErrorMessage;
            }

            var parts = new List<string>();
            if (!IsIndeterminate)
            {
                parts.Add($"{Progress:0.0}%");
            }
            if (!string.IsNullOrWhiteSpace(SpeedText))
            {
                parts.Add(SpeedText);
            }
            if (!string.IsNullOrWhiteSpace(EtaText))
            {
                parts.Add($"ETA {EtaText}");
            }

            return parts.Count > 0 ? string.Join("  ·  ", parts) : "Iniciando descarga...";
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(ProgressSummary));
            }
        }
    }

    public string? OutputFilePath
    {
        get => _outputFilePath;
        set => SetProperty(ref _outputFilePath, value);
    }

    public RelayCommand CancelCommand { get; }
    public RelayCommand RetryCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand OpenFileOrFolderCommand { get; }
    public RelayCommand OpenLogsCommand { get; }

    public void ResetForRetry()
    {
        ErrorMessage = string.Empty;
        Progress = 0;
        IsIndeterminate = false;
        SpeedText = string.Empty;
        EtaText = string.Empty;
        OutputFilePath = null;
        Status = DownloadStatus.Queued;
        OnPropertyChanged(nameof(ProgressSummary));
    }

    private void OpenFileOrFolder()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(OutputFilePath) && File.Exists(OutputFilePath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{OutputFilePath}\"",
                    UseShellExecute = true
                });
                return;
            }

            if (Directory.Exists(Request.OutputDirectory))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{Request.OutputDirectory}\"",
                    UseShellExecute = true
                });
            }
        }
        catch
        {
            // Ignore shell launch errors
        }
    }
}
