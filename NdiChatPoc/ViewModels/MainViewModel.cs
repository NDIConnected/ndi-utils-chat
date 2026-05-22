using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using NdiChat.Core;
using NdiChat.Core.Models;
using NdiChatPoc.Services;

namespace NdiChatPoc.ViewModels;

public enum AppMode
{
    Sender,
    Receiver
}

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly ChatMetadataSerializer _serializer = new();
    private readonly MessageDeduplicator _deduplicator = new();
    private readonly ChatHistoryStore _history = new();
    private readonly GlobalAppSettings _global = GlobalAppSettings.Load();
    private readonly HashSet<string> _pendingOwnMessageIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ChatMessage> _pendingMessages = new(StringComparer.OrdinalIgnoreCase);

    private NdiChatSenderHub? _sender;
    private NdiChatReceiverClient? _receiver;
    private AppMode _selectedMode = AppMode.Sender;
    private string _participantId = "hub";
    private string _ndiSourceName = "hub";
    private string _sessionId = "session_poc_1";
    private string _messageText = string.Empty;
    private bool _isStarted;
    private bool _isConnectionHealthy = true;
    private NdiSource? _selectedSource;
    private AppSettings _settings;
    private string? _pendingSourceName;
    private string? _pendingSourceUrl;
    private bool _applyingSettings;

    public ObservableCollection<NdiSource> Sources { get; } = new();
    public ObservableCollection<ChatLineViewModel> ChatLines { get; } = new();
    public ObservableCollection<string> Diagnostics { get; } = new();

    public ICommand StartCommand { get; }
    public ICommand SendCommand { get; }
    public ICommand RefreshSourcesCommand { get; }
    public ICommand CopyDiagnosticsCommand { get; }
    public ICommand ClearDiagnosticsCommand { get; }

    public MainViewModel()
    {
        _settings = AppSettings.Load(ProfileNameForMode(_selectedMode));
        StartCommand = new RelayCommand(_ => Start(), _ => CanStart());
        SendCommand = new RelayCommand(_ => Send(), _ => CanSend());
        RefreshSourcesCommand = new RelayCommand(_ => RefreshSources(), _ => IsReceiverMode && IsConfigEditable);
        CopyDiagnosticsCommand = new RelayCommand(_ => CopyDiagnostics(), _ => Diagnostics.Count > 0);
        ClearDiagnosticsCommand = new RelayCommand(_ => ClearDiagnostics(), _ => Diagnostics.Count > 0);
        ApplySettings();
        RefreshSources();
    }

    public int SelectedTabIndex
    {
        get => _selectedMode == AppMode.Sender ? 0 : 1;
        set
        {
            var targetMode = value == 0 ? AppMode.Sender : AppMode.Receiver;
            if (_isStarted && targetMode != _selectedMode)
            {
                return;
            }

            SelectedMode = targetMode;
        }
    }

    public bool IsSenderTabEnabled => !_isStarted || _selectedMode == AppMode.Sender;
    public bool IsReceiverTabEnabled => !_isStarted || _selectedMode == AppMode.Receiver;
    public bool IsConfigEditable => !_isStarted;
    public bool IsReceiverMode => _selectedMode == AppMode.Receiver;
    public bool ShowNdiSourceNameField => !IsReceiverMode;

    public string StatusLine => $"{ModeLabel}  ·  {(IsStarted ? (IsConnectionHealthy ? "Connected" : "Source lost") : "Idle")}";

    public string StartButtonLabel => IsStarted
        ? (IsReceiverMode ? "Disconnect" : "Stop")
        : (IsReceiverMode ? "Connect" : "Start");

    public string ModeLabel => IsReceiverMode ? "Receiver" : "Sender";

    public Brush ConnectionIndicatorBrush => !IsStarted
        ? Brushes.Gray
        : IsConnectionHealthy ? BrushFromRgb(0x4C, 0xD9, 0x64) : BrushFromRgb(0xFF, 0x6B, 0x6B);

    public bool EnableDebugLogging
    {
        get => _global.EnableDebugLogging;
        set
        {
            if (_global.EnableDebugLogging == value)
            {
                return;
            }

            _global.EnableDebugLogging = value;
            _global.Save();
            OnPropertyChanged();
        }
    }

    public string AboutText => $"{AppInfo.ProductName} {AppInfo.Version} — CHAT over NDI spec {AppInfo.SpecVersion}";

    public AppMode SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (!SetField(ref _selectedMode, value))
            {
                return;
            }

            if (_isStarted)
            {
                Stop();
            }

            _settings = AppSettings.Load(ProfileNameForMode(value));
            OnPropertyChanged(nameof(IsReceiverMode));
            OnPropertyChanged(nameof(ShowNdiSourceNameField));
            OnPropertyChanged(nameof(SelectedTabIndex));
            OnPropertyChanged(nameof(StatusLine));
            OnPropertyChanged(nameof(StartButtonLabel));
            OnPropertyChanged(nameof(ModeLabel));
            OnPropertyChanged(nameof(IsConfigEditable));
            NotifyTabAvailability();
            if (value == AppMode.Sender)
            {
                ParticipantId = "hub";
            }
            else if (ParticipantId == "hub")
            {
                ParticipantId = "client_A";
            }

            ApplySettings();
            ReloadChatHistory();
            if (value == AppMode.Receiver)
            {
                RefreshSources();
            }

            RaiseCanExecuteChanged();
        }
    }

    public string ParticipantId
    {
        get => _participantId;
        set
        {
            if (SetField(ref _participantId, value))
            {
                if (!IsReceiverMode && string.IsNullOrWhiteSpace(NdiSourceName))
                {
                    NdiSourceName = value;
                }

                PersistSettings();
            }
        }
    }

    public string NdiSourceName
    {
        get => _ndiSourceName;
        set
        {
            if (SetField(ref _ndiSourceName, value))
            {
                PersistSettings();
            }
        }
    }

    public string SessionId
    {
        get => _sessionId;
        set
        {
            if (SetField(ref _sessionId, value))
            {
                PersistSettings();
                ReloadChatHistory();
            }
        }
    }

    public string MessageText
    {
        get => _messageText;
        set
        {
            if (SetField(ref _messageText, value))
            {
                RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsStarted
    {
        get => _isStarted;
        private set
        {
            if (SetField(ref _isStarted, value))
            {
                OnPropertyChanged(nameof(StatusLine));
                OnPropertyChanged(nameof(StartButtonLabel));
                OnPropertyChanged(nameof(IsConfigEditable));
                OnPropertyChanged(nameof(ConnectionIndicatorBrush));
                NotifyTabAvailability();
                RaiseCanExecuteChanged();
            }
        }
    }

    public NdiSource? SelectedSource
    {
        get => _selectedSource;
        set
        {
            if (SetField(ref _selectedSource, value))
            {
                RaiseCanExecuteChanged();
                PersistSettings();
            }
        }
    }

    public void ApplyWindowBounds(double left, double top, double width, double height)
    {
        _global.WindowLeft = left;
        _global.WindowTop = top;
        _global.WindowWidth = width;
        _global.WindowHeight = height;
        _global.Save();
    }

    public (double? Left, double? Top, double? Width, double? Height) GetSavedWindowBounds() =>
        (_global.WindowLeft, _global.WindowTop, _global.WindowWidth, _global.WindowHeight);

    private void RefreshSources()
    {
        Sources.Clear();
        if (!NdiInterop.Initialize())
        {
            Log("NDI not available. Place Processing.NDI.Lib.x64.dll in the native/ folder (see README).", debug: false);
            return;
        }

        foreach (var source in NdiInterop.FindSources(TimeSpan.FromSeconds(1)))
        {
            Sources.Add(source);
        }

        if (Sources.Count > 0 && SelectedSource is null)
        {
            SelectedSource = Sources[0];
        }

        Log($"Sources refreshed ({Sources.Count}).");
        SelectSavedSourceIfAvailable();
    }

    private bool Start()
    {
        if (IsStarted)
        {
            Log("Stopping...");
            Stop();
            return true;
        }

        Stop();
        _deduplicator.Clear();
        _pendingOwnMessageIds.Clear();
        _pendingMessages.Clear();
        IsConnectionHealthy = true;

        if (SelectedMode == AppMode.Sender)
        {
            var ndiName = string.IsNullOrWhiteSpace(NdiSourceName) ? ParticipantId : NdiSourceName;
            _sender = new NdiChatSenderHub(_serializer, LogDebug);
            if (_sender.Start(ndiName))
            {
                _sender.SessionReceived += OnSessionReceived;
                IsStarted = true;
                Log($"Sender started as NDI source \"{ndiName}\".", debug: false);
                PersistSettings();
            }
        }
        else
        {
            if (SelectedSource is null)
            {
                Log("Select a source first.", debug: false);
                return false;
            }

            _receiver = new NdiChatReceiverClient(_serializer, LogDebug);
            _receiver.SessionReceived += OnSessionReceived;
            _receiver.ConnectionLost += OnReceiverConnectionLost;
            if (_receiver.Connect(SelectedSource.Value))
            {
                IsStarted = true;
                Log($"Receiver connected to {SelectedSource.Value.Name}.", debug: false);
                PersistSettings();
            }
            else
            {
                _receiver.Dispose();
                _receiver = null;
            }
        }

        return IsStarted;
    }

    private void Stop()
    {
        if (_receiver is not null)
        {
            _receiver.ConnectionLost -= OnReceiverConnectionLost;
        }

        _sender?.Dispose();
        _sender = null;
        _receiver?.Dispose();
        _receiver = null;
        IsStarted = false;
        IsConnectionHealthy = true;
    }

    private void OnReceiverConnectionLost()
    {
        RunOnUi(() =>
        {
            Log("NDI source no longer available. Disconnected.", debug: false);
            IsConnectionHealthy = false;
            Stop();
        });
    }

    private bool Send()
    {
        var (cleanText, toList) = RecipientParser.ExtractTextAndTo(MessageText);
        if (string.IsNullOrWhiteSpace(cleanText))
        {
            return false;
        }

        var message = new ChatMessage
        {
            MessageId = Guid.NewGuid().ToString("N"),
            SenderId = ParticipantId,
            MessageType = "text",
            Text = cleanText,
            Lang = "en",
            Format = "plain",
            Priority = "normal",
            To = toList,
            TimestampUtc = DateTime.UtcNow
        };

        var session = new ChatSessionMetadata
        {
            SessionId = SessionId,
            Scope = ChatScopeHelper.ResolveScope(hasDirectedRecipient: toList != null, isSenderHub: !IsReceiverMode)
        };
        session.Messages.Add(message);

        var sent = false;
        if (SelectedMode == AppMode.Sender && _sender is not null)
        {
            sent = _sender.Send(session);
        }
        else if (SelectedMode == AppMode.Receiver && _receiver is not null)
        {
            sent = _receiver.SendUpstream(session);
        }

        if (sent)
        {
            _deduplicator.TryAccept(message.MessageId);
            if (IsReceiverMode)
            {
                _pendingOwnMessageIds.Add(message.MessageId);
                _pendingMessages[message.MessageId] = message;
            }

            AddChatLine(message, pending: IsReceiverMode);
            MessageText = string.Empty;
        }

        return sent;
    }

    private void OnSessionReceived(ChatSessionMetadata session)
    {
        if (!string.Equals(session.SessionId, SessionId, StringComparison.OrdinalIgnoreCase))
        {
            LogDebug($"Skipped session {session.SessionId} (expected {SessionId}).");
            return;
        }

        LogDebug($"Session {session.SessionId} received with {session.Messages.Count} message(s).");
        foreach (var message in session.Messages)
        {
            if (!ChatMessageFilter.ShouldDisplay(message, ParticipantId))
            {
                LogDebug($"Filtered {message.MessageId} from {message.SenderId}.");
                continue;
            }

            if (_pendingOwnMessageIds.Remove(message.MessageId))
            {
                ConfirmPendingLine(message.MessageId);
                _history.Append(SessionId, message);
                continue;
            }

            if (!_deduplicator.TryAccept(message.MessageId))
            {
                LogDebug($"Duplicate {message.MessageId} ignored.");
                continue;
            }

            AddChatLine(message, pending: false);
        }
    }

    private void AddChatLine(ChatMessage message, bool pending)
    {
        RunOnUi(() => ChatLines.Add(new ChatLineViewModel(message, pending)));
        if (!pending)
        {
            _history.Append(SessionId, message);
        }
    }

    private void ConfirmPendingLine(string messageId)
    {
        if (!_pendingMessages.TryGetValue(messageId, out var message))
        {
            return;
        }

        RunOnUi(() =>
        {
            for (var i = ChatLines.Count - 1; i >= 0; i--)
            {
                if (ChatLines[i].MessageId == messageId && ChatLines[i].IsPending)
                {
                    ChatLines[i] = new ChatLineViewModel(message, pending: false);
                    break;
                }
            }
        });

        _pendingMessages.Remove(messageId);
    }

    private void ReloadChatHistory()
    {
        RunOnUi(ChatLines.Clear);
        _deduplicator.Clear();
        foreach (var message in _history.Load(SessionId))
        {
            if (_deduplicator.TryAccept(message.MessageId))
            {
                AddChatLine(message, pending: false);
            }
        }
    }

    private bool CanSend() => IsStarted && !string.IsNullOrWhiteSpace(MessageText);

    private bool CanStart()
    {
        if (SelectedMode == AppMode.Sender)
        {
            return !string.IsNullOrWhiteSpace(ParticipantId)
                   && !string.IsNullOrWhiteSpace(NdiSourceName);
        }

        return SelectedSource is not null && !string.IsNullOrWhiteSpace(ParticipantId);
    }

    private void RaiseCanExecuteChanged()
    {
        RunOnUi(() =>
        {
            (StartCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (SendCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (RefreshSourcesCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (CopyDiagnosticsCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (ClearDiagnosticsCommand as RelayCommand)?.RaiseCanExecuteChanged();
        });
    }

    private void Log(string message, bool debug = true)
    {
        if (debug && !_global.EnableDebugLogging)
        {
            return;
        }

        var ts = DateTime.Now.ToString("HH:mm:ss");
        RunOnUi(() =>
        {
            Diagnostics.Add($"[{ts}] {message}");
            RaiseCanExecuteChanged();
        });
    }

    private void LogDebug(string message) => Log(message, debug: true);

    private bool IsConnectionHealthy
    {
        get => _isConnectionHealthy;
        set
        {
            if (SetField(ref _isConnectionHealthy, value))
            {
                OnPropertyChanged(nameof(StatusLine));
                OnPropertyChanged(nameof(ConnectionIndicatorBrush));
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.Invoke(action);
        }
    }

    public void Dispose() => Stop();

    private void CopyDiagnostics()
    {
        var text = string.Join(Environment.NewLine, Diagnostics);
        RunOnUi(() => Clipboard.SetText(text));
    }

    private void ClearDiagnostics()
    {
        RunOnUi(Diagnostics.Clear);
        RaiseCanExecuteChanged();
    }

    private void ApplySettings()
    {
        _applyingSettings = true;
        try
        {
            if (!string.IsNullOrWhiteSpace(_settings.ParticipantId))
            {
                _participantId = _settings.ParticipantId;
                OnPropertyChanged(nameof(ParticipantId));
            }

            if (!string.IsNullOrWhiteSpace(_settings.NdiSourceName))
            {
                _ndiSourceName = _settings.NdiSourceName;
            }
            else if (!IsReceiverMode)
            {
                _ndiSourceName = _participantId;
            }

            OnPropertyChanged(nameof(NdiSourceName));

            if (!string.IsNullOrWhiteSpace(_settings.SessionId))
            {
                _sessionId = _settings.SessionId;
                OnPropertyChanged(nameof(SessionId));
            }

            _pendingSourceName = _settings.SelectedSourceName;
            _pendingSourceUrl = _settings.SelectedSourceUrl;
        }
        finally
        {
            _applyingSettings = false;
        }

        ReloadChatHistory();
    }

    private void SelectSavedSourceIfAvailable()
    {
        if (Sources.Count == 0 || (_pendingSourceName is null && _pendingSourceUrl is null))
        {
            return;
        }

        var match = Sources.FirstOrDefault(s =>
            (!string.IsNullOrEmpty(_pendingSourceName) && string.Equals(s.Name, _pendingSourceName, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrEmpty(_pendingSourceUrl) && string.Equals(s.Url, _pendingSourceUrl, StringComparison.OrdinalIgnoreCase)));

        if (match.Name is not null)
        {
            SelectedSource = match;
        }
    }

    private void PersistSettings()
    {
        if (_applyingSettings)
        {
            return;
        }

        _settings.ParticipantId = ParticipantId;
        _settings.NdiSourceName = NdiSourceName;
        _settings.SessionId = SessionId;
        _settings.SelectedSourceName = SelectedSource?.Name;
        _settings.SelectedSourceUrl = SelectedSource?.Url;
        _settings.Save(ProfileNameForMode(SelectedMode));
    }

    private static string ProfileNameForMode(AppMode mode) => mode.ToString().ToLowerInvariant();

    private void NotifyTabAvailability()
    {
        OnPropertyChanged(nameof(IsSenderTabEnabled));
        OnPropertyChanged(nameof(IsReceiverTabEnabled));
    }

    private static SolidColorBrush BrushFromRgb(byte r, byte g, byte b) => new(Color.FromRgb(r, g, b));
}

public sealed class RelayCommand : ICommand
{
    private readonly Predicate<object?>? _canExecute;
    private readonly Action<object?> _execute;

    public RelayCommand(Action<object?> execute, Predicate<object?>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);
    public event EventHandler? CanExecuteChanged;
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
