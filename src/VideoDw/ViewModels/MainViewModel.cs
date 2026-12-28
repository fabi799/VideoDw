using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using VideoDw.Core.Models;
using VideoDw.Core.Services;

namespace VideoDw.ViewModels;

public sealed record QualityOption(
    string Label,
    VideoQuality? VideoQuality = null,
    AudioQuality? AudioQuality = null)
{
    public override string ToString() => Label;
}

public sealed class MainViewModel : ObservableObject
{
    private const int MaxLogLines = 1500;

    private readonly SettingsService _settingsService;
    private readonly BinaryExtractor _binaryExtractor;
    private readonly Queue<string> _logBuffer = new();
    private readonly object _logLock = new();
    private readonly object _queueLock = new();

    private ExtractedBinariesInfo? _binaries;
    private int _runningCount;
    private bool _isInitializing = true;
    private bool _isUpdatingYtDlp;

    private string _urlsInput = string.Empty;
    private DownloadFormat _selectedFormat = DownloadFormat.Mp4;
    private VideoQuality _selectedVideoQuality = VideoQuality.Best;
    private AudioQuality _selectedAudioQuality = AudioQuality.BestVbr;
    private bool _isClipEnabled;
    private string _clipStartHours = string.Empty;
    private string _clipStartMinutes = string.Empty;
    private string _clipStartSeconds = string.Empty;
    private string _clipEndHours = string.Empty;
    private string _clipEndMinutes = string.Empty;
    private string _clipEndSeconds = string.Empty;
    private string _validationError = string.Empty;

    private string _outputDirectory = AppSettings.GetDefaultOutputDirectory();
    private int _maxConcurrency = AppSettings.DefaultConcurrency;

    private string _ytDlpVersion = "...";
    private string _statusBanner = "Preparando binarios embebidos...";
    private string _logText = string.Empty;
    private bool _isLogExpanded;

    public MainViewModel()
    {
        _settingsService = new SettingsService();
        _binaryExtractor = new BinaryExtractor(Assembly.GetExecutingAssembly());

        var settings = _settingsService.Load();
        _outputDirectory = settings.OutputDirectory;
        _maxConcurrency = settings.MaxConcurrency;
        _selectedVideoQuality = settings.VideoQuality;
        _selectedAudioQuality = settings.AudioQuality;

        try
        {
            SettingsService.EnsureOutputDirectoryExists(_outputDirectory);
        }
        catch (Exception ex)
        {
            var fallbackDir = AppSettings.GetDefaultOutputDirectory();
            _outputDirectory = fallbackDir;
            try
            {
                SettingsService.EnsureOutputDirectoryExists(fallbackDir);
                SaveSettings();
            }
            catch
            {
                // Ignore if default directory cannot be created yet; user can select another
            }
            AppendLog($"[init] Carpeta configurada no disponible ({ex.Message}). Se restauró la carpeta predeterminada.");
        }

        AddDownloadsCommand = new RelayCommand(AddDownloads, () => !IsInitializing);
        ChooseFolderCommand = new RelayCommand(ChooseFolder);
        OpenOutputFolderCommand = new RelayCommand(OpenOutputFolder);
        ClearCompletedCommand = new RelayCommand(ClearCompleted, () => Downloads.Any(d => !d.IsActive));
        UpdateYtDlpCommand = new AsyncRelayCommand(UpdateYtDlpAsync, CanUpdateYtDlp);
        ClearLogsCommand = new RelayCommand(ClearLogs);
        CopyLogsCommand = new RelayCommand(CopyLogs);
        OpenLogsCommand = new RelayCommand(() => IsLogExpanded = true);
        ClearClipCommand = new RelayCommand(ClearClip);
    }

    public ObservableCollection<DownloadItemViewModel> Downloads { get; } = [];
    public IReadOnlyList<int> ConcurrencyOptions { get; } = [1, 2, 3, 4];

    public IReadOnlyList<QualityOption> VideoQualityOptions { get; } =
    [
        new(VideoQuality.Best.ToDisplayLabel(), VideoQuality: VideoQuality.Best),
        new(VideoQuality.P2160.ToDisplayLabel(), VideoQuality: VideoQuality.P2160),
        new(VideoQuality.P1440.ToDisplayLabel(), VideoQuality: VideoQuality.P1440),
        new(VideoQuality.P1080.ToDisplayLabel(), VideoQuality: VideoQuality.P1080),
        new(VideoQuality.P720.ToDisplayLabel(), VideoQuality: VideoQuality.P720),
        new(VideoQuality.P480.ToDisplayLabel(), VideoQuality: VideoQuality.P480)
    ];

    public IReadOnlyList<QualityOption> AudioQualityOptions { get; } =
    [
        new(AudioQuality.BestVbr.ToDisplayLabel(), AudioQuality: AudioQuality.BestVbr),
        new(AudioQuality.Kbps320.ToDisplayLabel(), AudioQuality: AudioQuality.Kbps320),
        new(AudioQuality.Kbps192.ToDisplayLabel(), AudioQuality: AudioQuality.Kbps192),
        new(AudioQuality.Kbps128.ToDisplayLabel(), AudioQuality: AudioQuality.Kbps128)
    ];

    public IReadOnlyList<QualityOption> CurrentQualityOptions =>
        SelectedFormat == DownloadFormat.Mp4 ? VideoQualityOptions : AudioQualityOptions;

    public QualityOption SelectedQualityOption
    {
        get => SelectedFormat == DownloadFormat.Mp4
            ? VideoQualityOptions.FirstOrDefault(o => o.VideoQuality == _selectedVideoQuality) ?? VideoQualityOptions[0]
            : AudioQualityOptions.FirstOrDefault(o => o.AudioQuality == _selectedAudioQuality) ?? AudioQualityOptions[0];
        set
        {
            if (value is null)
            {
                return;
            }

            if (SelectedFormat == DownloadFormat.Mp4 && value.VideoQuality.HasValue)
            {
                if (SetProperty(ref _selectedVideoQuality, value.VideoQuality.Value, nameof(SelectedVideoQuality)))
                {
                    OnPropertyChanged(nameof(SelectedQualityOption));
                    SaveSettings();
                }
            }
            else if (SelectedFormat == DownloadFormat.Mp3 && value.AudioQuality.HasValue)
            {
                if (SetProperty(ref _selectedAudioQuality, value.AudioQuality.Value, nameof(SelectedAudioQuality)))
                {
                    OnPropertyChanged(nameof(SelectedQualityOption));
                    SaveSettings();
                }
            }
        }
    }

    public VideoQuality SelectedVideoQuality => _selectedVideoQuality;
    public AudioQuality SelectedAudioQuality => _selectedAudioQuality;

    public string UrlsInput
    {
        get => _urlsInput;
        set
        {
            if (SetProperty(ref _urlsInput, value) && !string.IsNullOrEmpty(ValidationError))
            {
                ValidationError = string.Empty;
            }
        }
    }

    public DownloadFormat SelectedFormat
    {
        get => _selectedFormat;
        set
        {
            if (SetProperty(ref _selectedFormat, value))
            {
                OnPropertyChanged(nameof(CurrentQualityOptions));
                OnPropertyChanged(nameof(SelectedQualityOption));
            }
        }
    }

    public bool IsClipEnabled
    {
        get => _isClipEnabled;
        set
        {
            if (SetProperty(ref _isClipEnabled, value) && !value)
            {
                ValidationError = string.Empty;
            }
        }
    }

    public string ClipStartHours
    {
        get => _clipStartHours;
        set
        {
            if (SetProperty(ref _clipStartHours, value))
            {
                OnClipFieldChanged();
            }
        }
    }

    public string ClipStartMinutes
    {
        get => _clipStartMinutes;
        set
        {
            if (SetProperty(ref _clipStartMinutes, value))
            {
                OnClipFieldChanged();
            }
        }
    }

    public string ClipStartSeconds
    {
        get => _clipStartSeconds;
        set
        {
            if (SetProperty(ref _clipStartSeconds, value))
            {
                OnClipFieldChanged();
            }
        }
    }

    public string ClipEndHours
    {
        get => _clipEndHours;
        set
        {
            if (SetProperty(ref _clipEndHours, value))
            {
                OnClipFieldChanged();
            }
        }
    }

    public string ClipEndMinutes
    {
        get => _clipEndMinutes;
        set
        {
            if (SetProperty(ref _clipEndMinutes, value))
            {
                OnClipFieldChanged();
            }
        }
    }

    public string ClipEndSeconds
    {
        get => _clipEndSeconds;
        set
        {
            if (SetProperty(ref _clipEndSeconds, value))
            {
                OnClipFieldChanged();
            }
        }
    }

    public string ClipPreviewText
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ClipStartHours) &&
                string.IsNullOrWhiteSpace(ClipStartMinutes) &&
                string.IsNullOrWhiteSpace(ClipStartSeconds) &&
                string.IsNullOrWhiteSpace(ClipEndHours) &&
                string.IsNullOrWhiteSpace(ClipEndMinutes) &&
                string.IsNullOrWhiteSpace(ClipEndSeconds))
            {
                return "Deja Inicio o Fin vacío para empezar desde 00:00:00 o llegar hasta el final.";
            }

            if (TimeRangeParser.TryParseParts(
                ClipStartHours, ClipStartMinutes, ClipStartSeconds,
                ClipEndHours, ClipEndMinutes, ClipEndSeconds,
                out var range, out var error) && range is not null)
            {
                return $"Fragmento seleccionado: {range.ToDisplayString()}";
            }

            return error ?? string.Empty;
        }
    }

    public string ValidationError
    {
        get => _validationError;
        set => SetProperty(ref _validationError, value);
    }

    public string OutputDirectory
    {
        get => _outputDirectory;
        set
        {
            if (SetProperty(ref _outputDirectory, value))
            {
                SaveSettings();
            }
        }
    }

    public int MaxConcurrency
    {
        get => _maxConcurrency;
        set
        {
            var clamped = Math.Clamp(value, AppSettings.MinConcurrency, AppSettings.MaxConcurrencyLimit);
            if (SetProperty(ref _maxConcurrency, clamped))
            {
                SaveSettings();
                PumpQueue();
            }
        }
    }

    public bool IsInitializing
    {
        get => _isInitializing;
        private set
        {
            if (SetProperty(ref _isInitializing, value))
            {
                AddDownloadsCommand.RaiseCanExecuteChanged();
                UpdateYtDlpCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsUpdatingYtDlp
    {
        get => _isUpdatingYtDlp;
        private set
        {
            if (SetProperty(ref _isUpdatingYtDlp, value))
            {
                UpdateYtDlpCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string YtDlpVersion
    {
        get => _ytDlpVersion;
        private set => SetProperty(ref _ytDlpVersion, value);
    }

    public string StatusBanner
    {
        get => _statusBanner;
        private set => SetProperty(ref _statusBanner, value);
    }

    public string LogText
    {
        get => _logText;
        private set => SetProperty(ref _logText, value);
    }

    public bool IsLogExpanded
    {
        get => _isLogExpanded;
        set => SetProperty(ref _isLogExpanded, value);
    }

    public int ActiveCount => Downloads.Count(d => d.IsActive);
    public int CompletedCount => Downloads.Count(d => d.Status == DownloadStatus.Completed);
    public bool HasActiveDownloads => ActiveCount > 0;

    public RelayCommand AddDownloadsCommand { get; }
    public RelayCommand ChooseFolderCommand { get; }
    public RelayCommand OpenOutputFolderCommand { get; }
    public RelayCommand ClearCompletedCommand { get; }
    public AsyncRelayCommand UpdateYtDlpCommand { get; }
    public RelayCommand ClearLogsCommand { get; }
    public RelayCommand CopyLogsCommand { get; }
    public RelayCommand OpenLogsCommand { get; }
    public RelayCommand ClearClipCommand { get; }

    public async Task InitializeAsync()
    {
        try
        {
            var progress = new Progress<string>(msg =>
            {
                StatusBanner = msg;
                AppendLog($"[init] {msg}");
            });

            // Clean stale orphaned temp directories and extract binaries off the WPF UI thread
            _binaries = await Task.Run(async () =>
            {
                TempDirectoryManager.CleanupStaleDirectories();
                return await _binaryExtractor.EnsureExtractedAsync(progress);
            });
            AppendLog($"[init] Binarios listos en: {_binaries.BinDirectory}");

            YtDlpVersion = await YtDlpUpdater.GetVersionAsync(_binaries.YtDlpPath);
            AppendLog($"[init] yt-dlp versión {YtDlpVersion}");
            StatusBanner = string.Empty;
        }
        catch (Exception ex)
        {
            var classified = YtDlpErrorClassifier.ClassifyException(ex);
            StatusBanner = classified.Category == YtDlpErrorCategory.AccessDeniedOrAntivirus
                ? classified.ToDisplayMessage()
                : $"Error preparando binarios: {ex.Message}";
            AppendLog($"[error] {ex}");
        }
        finally
        {
            IsInitializing = false;
            PumpQueue();
        }
    }

    private void AddDownloads()
    {
        ValidationError = string.Empty;

        var urls = UrlParser.ParseUrls(UrlsInput);
        if (urls.Count == 0)
        {
            ValidationError = "Pega al menos una URL de YouTube.";
            return;
        }

        var invalid = urls.FirstOrDefault(u => !UrlParser.IsValidHttpUrl(u));
        if (invalid is not null)
        {
            ValidationError = $"URL no válida: {invalid}";
            return;
        }

        var purePlaylists = urls.Where(UrlParser.IsPurePlaylistUrl).ToList();
        var videoUrls = urls.Where(u => !UrlParser.IsPurePlaylistUrl(u)).ToList();
        if (videoUrls.Count == 0)
        {
            ValidationError = "VideoDw solo descarga vídeos individuales, no listas de reproducción completas (/playlist?list=...). Pega el enlace de un vídeo.";
            return;
        }

        TimeRange? range = null;
        if (IsClipEnabled)
        {
            if (!TimeRangeParser.TryParseParts(
                ClipStartHours, ClipStartMinutes, ClipStartSeconds,
                ClipEndHours, ClipEndMinutes, ClipEndSeconds,
                out range, out var rangeError))
            {
                ValidationError = rangeError ?? "Intervalo de recorte no válido.";
                return;
            }
        }

        try
        {
            SettingsService.EnsureOutputDirectoryExists(OutputDirectory);
        }
        catch (Exception ex)
        {
            ValidationError = $"No se pudo crear la carpeta de destino: {ex.Message}";
            return;
        }

        foreach (var url in videoUrls)
        {
            var req = new DownloadRequest(
                url,
                SelectedFormat,
                OutputDirectory,
                range,
                SelectedVideoQuality,
                SelectedAudioQuality);
            var item = new DownloadItemViewModel(req, CancelItem, RetryItem, RemoveItem, () => IsLogExpanded = true);
            Downloads.Insert(0, item);
        }

        if (purePlaylists.Count > 0)
        {
            StatusBanner = purePlaylists.Count == 1
                ? "Se omitió 1 enlace de playlist completa (VideoDw solo descarga vídeos individuales)."
                : $"Se omitieron {purePlaylists.Count} enlaces de playlists completas (VideoDw solo descarga vídeos individuales).";
        }

        UrlsInput = string.Empty;
        RefreshQueueCounters();
        PumpQueue();
    }

    private void PumpQueue()
    {
        if (IsInitializing || IsUpdatingYtDlp || _binaries is null)
        {
            return;
        }

        List<DownloadItemViewModel> toStart = [];
        lock (_queueLock)
        {
            if (IsUpdatingYtDlp)
            {
                return;
            }

            while (_runningCount < MaxConcurrency)
            {
                var next = Downloads.LastOrDefault(d => d.Status == DownloadStatus.Queued);
                if (next is null)
                {
                    break;
                }

                next.Status = DownloadStatus.Downloading;
                next.IsIndeterminate = next.HasClip;
                next.Cancellation = new CancellationTokenSource();
                _runningCount++;
                toStart.Add(next);
            }
        }

        if (toStart.Count > 0)
        {
            RefreshQueueCounters();
            foreach (var item in toStart)
            {
                _ = ExecuteDownloadAsync(item);
            }
        }
    }

    private async Task ExecuteDownloadAsync(DownloadItemViewModel item)
    {
        var binaries = _binaries!;
        var cts = item.Cancellation!;
        var errorLines = new List<string>();
        var errorLinesLock = new object();
        var rejectedByLiveFilter = false;
        string? taskTempDir = null;

        try
        {
            SettingsService.EnsureOutputDirectoryExists(item.Request.OutputDirectory);
            taskTempDir = TempDirectoryManager.CreateTaskTempDirectory(item.Id);
            var args = YtDlpArgumentBuilder.BuildArguments(item.Request, binaries.BinDirectory, taskTempDir);
            AppendLog($"[yt-dlp] Iniciando ({item.FormatBadge}): {item.Url}");

            void HandleLine(string line, bool isError)
            {
                AppendLog(line);
                var isFilterReject = !string.IsNullOrWhiteSpace(line) &&
                                     line.Contains("does not pass filter", StringComparison.OrdinalIgnoreCase);
                if (isFilterReject)
                {
                    rejectedByLiveFilter = true;
                }

                if ((isError || isFilterReject) && !string.IsNullOrWhiteSpace(line))
                {
                    lock (errorLinesLock)
                    {
                        errorLines.Add(line.Trim());
                        if (errorLines.Count > 50)
                        {
                            errorLines.RemoveAt(0);
                        }
                    }
                }

                var update = YtDlpProgressParser.ParseLine(line);
                Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    if (!string.IsNullOrWhiteSpace(update.Title))
                    {
                        item.DisplayTitle = update.Title;
                    }

                    if (!string.IsNullOrWhiteSpace(update.FinalFilePath))
                    {
                        item.OutputFilePath = update.FinalFilePath;
                    }

                    if (update.StatusHint == DownloadStatus.Processing &&
                        item.Status is DownloadStatus.Downloading or DownloadStatus.Processing)
                    {
                        item.Status = DownloadStatus.Processing;
                        item.IsIndeterminate = true;
                        if (string.IsNullOrWhiteSpace(update.Speed) && string.IsNullOrWhiteSpace(update.Eta))
                        {
                            item.SpeedText = string.Empty;
                            item.EtaText = string.Empty;
                        }
                    }

                    if (update.Percentage.HasValue)
                    {
                        item.IsIndeterminate = false;
                        item.Progress = update.Percentage.Value;
                    }

                    if (!string.IsNullOrWhiteSpace(update.Speed))
                    {
                        item.SpeedText = update.Speed;
                    }

                    if (!string.IsNullOrWhiteSpace(update.Eta))
                    {
                        item.EtaText = update.Eta;
                    }
                });
            }

            var result = await ProcessTreeRunner.RunAsync(
                binaries.YtDlpPath,
                args,
                onOutputLine: l => HandleLine(l, isError: false),
                onErrorLine: l => HandleLine(l, isError: true),
                workingDirectory: item.Request.OutputDirectory,
                cancellationToken: cts.Token);

            if (result.Canceled || cts.IsCancellationRequested)
            {
                TryCleanupPartialFiles(item.OutputFilePath);
            }

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                item.IsIndeterminate = false;
                if (result.Canceled || cts.IsCancellationRequested)
                {
                    item.Status = DownloadStatus.Canceled;
                }
                else if (rejectedByLiveFilter || result.ExitCode != 0)
                {
                    List<string> snapshot;
                    lock (errorLinesLock)
                    {
                        snapshot = [.. errorLines];
                    }

                    var classified = YtDlpErrorClassifier.Classify(snapshot, result.ExitCode);
                    item.ErrorMessage = classified.ToDisplayMessage();
                    item.Status = DownloadStatus.Error;
                }
                else
                {
                    item.Progress = 100;
                    item.SpeedText = string.Empty;
                    item.EtaText = string.Empty;
                    item.Status = DownloadStatus.Completed;
                }
            });
        }
        catch (Exception ex)
        {
            AppendLog($"[error] {ex.Message}");
            var classified = YtDlpErrorClassifier.ClassifyException(ex);
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                item.IsIndeterminate = false;
                item.ErrorMessage = classified.Category == YtDlpErrorCategory.AccessDeniedOrAntivirus
                    ? classified.ToDisplayMessage()
                    : ex.Message;
                item.Status = DownloadStatus.Error;
            });
        }
        finally
        {
            TempDirectoryManager.TryDeleteDirectory(taskTempDir);
            cts.Dispose();
            item.Cancellation = null;
            lock (_queueLock)
            {
                _runningCount = Math.Max(0, _runningCount - 1);
            }

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                RefreshQueueCounters();
                PumpQueue();
            });
        }
    }

    private void CancelItem(DownloadItemViewModel item)
    {
        if (item.Status == DownloadStatus.Queued)
        {
            item.Status = DownloadStatus.Canceled;
            RefreshQueueCounters();
            return;
        }

        if (item.Cancellation is { IsCancellationRequested: false })
        {
            AppendLog($"[cola] Cancelando: {item.DisplayTitle}");
            item.Cancellation.Cancel();
        }
    }

    private void RetryItem(DownloadItemViewModel item)
    {
        item.ResetForRetry();
        RefreshQueueCounters();
        PumpQueue();
    }

    private void RemoveItem(DownloadItemViewModel item)
    {
        if (item.IsActive)
        {
            CancelItem(item);
        }

        Downloads.Remove(item);
        RefreshQueueCounters();
    }

    private void ClearCompleted()
    {
        var toRemove = Downloads
            .Where(d => d.Status is DownloadStatus.Completed or DownloadStatus.Canceled)
            .ToList();

        foreach (var item in toRemove)
        {
            Downloads.Remove(item);
        }

        RefreshQueueCounters();
    }

    private void ChooseFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Seleccionar carpeta de destino",
            InitialDirectory = Directory.Exists(OutputDirectory)
                ? OutputDirectory
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            OutputDirectory = dialog.FolderName;
            SettingsService.EnsureOutputDirectoryExists(OutputDirectory);
        }
    }

    private void OpenOutputFolder()
    {
        try
        {
            SettingsService.EnsureOutputDirectoryExists(OutputDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{OutputDirectory}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ValidationError = $"No se pudo abrir la carpeta: {ex.Message}";
        }
    }

    private bool CanUpdateYtDlp() => !IsInitializing && !IsUpdatingYtDlp && !HasActiveDownloads && _runningCount == 0 && _binaries is not null;

    private async Task UpdateYtDlpAsync()
    {
        if (_binaries is null)
        {
            return;
        }

        // Strict mutual exclusion with download queue
        lock (_queueLock)
        {
            if (IsUpdatingYtDlp || _runningCount > 0 || HasActiveDownloads)
            {
                return;
            }
            _isUpdatingYtDlp = true;
        }
        OnPropertyChanged(nameof(IsUpdatingYtDlp));
        UpdateYtDlpCommand.RaiseCanExecuteChanged();

        StatusBanner = $"Comprobando actualizaciones de yt-dlp (actual: {YtDlpVersion})...";
        AppendLog($"[yt-dlp -U] Iniciando actualización (versión actual: {YtDlpVersion})...");

        try
        {
            var result = await YtDlpUpdater.UpdateAsync(_binaries.YtDlpPath, AppendLog);
            YtDlpVersion = result.VersionAfter;

            if (result.Success)
            {
                StatusBanner = result.VersionBefore.Equals(result.VersionAfter, StringComparison.OrdinalIgnoreCase)
                    ? $"yt-dlp ya está actualizado ({result.VersionAfter})."
                    : $"yt-dlp actualizado: {result.VersionBefore} → {result.VersionAfter}.";
            }
            else
            {
                StatusBanner = $"No se pudo actualizar yt-dlp ({result.VersionBefore}). Revisa el registro técnico.";
            }
        }
        catch (Exception ex)
        {
            AppendLog($"[yt-dlp -U] Error: {ex.Message}");
            var classified = YtDlpErrorClassifier.ClassifyException(ex);
            StatusBanner = classified.Category == YtDlpErrorCategory.AccessDeniedOrAntivirus
                ? classified.ToDisplayMessage()
                : $"Error al actualizar yt-dlp: {ex.Message}";
        }
        finally
        {
            lock (_queueLock)
            {
                _isUpdatingYtDlp = false;
            }
            OnPropertyChanged(nameof(IsUpdatingYtDlp));
            UpdateYtDlpCommand.RaiseCanExecuteChanged();
            PumpQueue();
        }
    }

    private static void TryCleanupPartialFiles(string? targetFilePath)
    {
        if (string.IsNullOrWhiteSpace(targetFilePath))
        {
            return;
        }

        foreach (var candidate in new[] { targetFilePath + ".part", targetFilePath + ".ytdl" })
        {
            try
            {
                if (File.Exists(candidate))
                {
                    File.Delete(candidate);
                }
            }
            catch
            {
                // Best-effort cleanup
            }
        }
    }

    public void CancelAllActive()
    {
        foreach (var item in Downloads.Where(d => d.IsActive).ToList())
        {
            CancelItem(item);
        }
    }

    private void SaveSettings()
    {
        _settingsService.Save(new AppSettings
        {
            OutputDirectory = OutputDirectory,
            MaxConcurrency = MaxConcurrency,
            VideoQuality = _selectedVideoQuality,
            AudioQuality = _selectedAudioQuality
        });
    }

    private void RefreshQueueCounters()
    {
        OnPropertyChanged(nameof(ActiveCount));
        OnPropertyChanged(nameof(CompletedCount));
        OnPropertyChanged(nameof(HasActiveDownloads));
        ClearCompletedCommand.RaiseCanExecuteChanged();
        UpdateYtDlpCommand.RaiseCanExecuteChanged();
    }

    private void AppendLog(string line)
    {
        string snapshot;
        lock (_logLock)
        {
            _logBuffer.Enqueue($"[{DateTime.Now:HH:mm:ss}] {line}");
            while (_logBuffer.Count > MaxLogLines)
            {
                _logBuffer.Dequeue();
            }

            var sb = new StringBuilder();
            foreach (var entry in _logBuffer)
            {
                sb.AppendLine(entry);
            }
            snapshot = sb.ToString();
        }

        Application.Current?.Dispatcher.BeginInvoke(() => LogText = snapshot);
    }

    private void ClearLogs()
    {
        lock (_logLock)
        {
            _logBuffer.Clear();
        }
        LogText = string.Empty;
    }

    private void CopyLogs()
    {
        if (!string.IsNullOrEmpty(LogText))
        {
            Clipboard.SetText(LogText);
        }
    }

    private void OnClipFieldChanged()
    {
        if (!string.IsNullOrEmpty(ValidationError))
        {
            ValidationError = string.Empty;
        }
        OnPropertyChanged(nameof(ClipPreviewText));
    }

    private void ClearClip()
    {
        _clipStartHours = string.Empty;
        _clipStartMinutes = string.Empty;
        _clipStartSeconds = string.Empty;
        _clipEndHours = string.Empty;
        _clipEndMinutes = string.Empty;
        _clipEndSeconds = string.Empty;
        OnPropertyChanged(nameof(ClipStartHours));
        OnPropertyChanged(nameof(ClipStartMinutes));
        OnPropertyChanged(nameof(ClipStartSeconds));
        OnPropertyChanged(nameof(ClipEndHours));
        OnPropertyChanged(nameof(ClipEndMinutes));
        OnPropertyChanged(nameof(ClipEndSeconds));
        OnClipFieldChanged();
    }
}
