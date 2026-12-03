using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NdiChat.Core;
using NdiChat.Core.Models;
using NdiChat.Services;

namespace NdiChat.ViewModels;

public enum AppMode
{
    Sender,
    Receiver
}

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly ChatMetadataSerializer _serializer = new();
    private readonly MessageDeduplicator _deduplicator = new();
    private readonly ChatHistoryStore _history = new(deleteFile: RecycleBin.DeleteFile);
    private readonly GlobalAppSettings _global = GlobalAppSettings.Load();
    private readonly HashSet<string> _pendingOwnMessageIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ChatMessage> _pendingMessages = new(StringComparer.OrdinalIgnoreCase);

    private NdiChatSenderHub? _sender;
    private NdiChatReceiverClient? _receiver;
    private readonly Ndi6DiscoveryService _ndi6;
    private DispatcherTimer? _remoteReceiverTimer;
    private AppMode _selectedMode = AppMode.Sender;
    private string _participantId = "hub";
    private string _ndiSourceName = "hub";
    private string _sessionId = "session_demo_1";
    private string _messageText = string.Empty;
    private bool _isStarted;
    private bool _isConnectionHealthy = true;
    private NdiSource? _selectedSource;
    private AppSettings _settings;
    private string? _pendingSourceName;
    private string? _pendingSourceUrl;
    private bool _applyingSettings;
    private string _selectedPriority = "normal";
    private bool _isDiagnosticsExpanded;

    public ObservableCollection<NdiSource> Sources { get; } = new();
    public ObservableCollection<ChatLineViewModel> ChatLines { get; } = new();
    public ObservableCollection<string> Diagnostics { get; } = new();
    public ObservableCollection<RemoteReceiverViewModel> RemoteReceivers { get; } = new();

    public ICommand StartCommand { get; }
    public ICommand SendCommand { get; }
    public ICommand RefreshSourcesCommand { get; }
    public ICommand RefreshRemoteReceiversCommand { get; }
    public ICommand RemoteConnectCommand { get; }
    public ICommand CopyDiagnosticsCommand { get; }
    public ICommand ClearDiagnosticsCommand { get; }
    public ICommand ClearChatCommand { get; }

    public MainViewModel()
    {
        _ndi6 = new Ndi6DiscoveryService(LogDebug);
        _settings = AppSettings.Load(ProfileNameForMode(_selectedMode));
        StartCommand = new RelayCommand(_ => Start(), _ => CanStart());
        SendCommand = new RelayCommand(_ => Send(), _ => CanSend());
        RefreshSourcesCommand = new RelayCommand(_ => RefreshSources(), _ => IsReceiverMode && IsConfigEditable);
        RefreshRemoteReceiversCommand = new RelayCommand(_ => RefreshRemoteReceivers(), _ => CanRefreshRemoteReceivers());
        RemoteConnectCommand = new RelayCommand(_ => SendRemoteConnect(), _ => CanSendRemoteConnect());
        CopyDiagnosticsCommand = new RelayCommand(_ => CopyDiagnostics(), _ => Diagnostics.Count > 0);
        ClearDiagnosticsCommand = new RelayCommand(_ => ClearDiagnostics(), _ => Diagnostics.Count > 0);
        ClearChatCommand = new RelayCommand(_ => ClearChat(), _ => HasChatLines);
        ChatLines.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasChatLines));
            (ClearChatCommand as RelayCommand)?.RaiseCanExecuteChanged();
        };
        Diagnostics.CollectionChanged += (_, _) => OnPropertyChanged(nameof(DiagnosticsCountText));
        ApplySettings();
        RefreshSources();
        LogNdiRuntimeInfo();
    }

    public IReadOnlyList<string> Priorities { get; } = ["low", "normal", "high", "critical"];

    public string SelectedPriority
    {
        get => _selectedPriority;
        set => SetField(ref _selectedPriority, string.IsNullOrWhiteSpace(value) ? "normal" : value);
    }

    public bool IsSenderModeChecked
    {
        get => _selectedMode == AppMode.Sender;
        set
        {
            if (value && !_isStarted)
            {
                SelectedMode = AppMode.Sender;
            }
        }
    }

    public bool IsReceiverModeChecked
    {
        get => _selectedMode == AppMode.Receiver;
        set
        {
            if (value && !_isStarted)
            {
                SelectedMode = AppMode.Receiver;
            }
        }
    }

    public bool IsDiagnosticsExpanded
    {
        get => _isDiagnosticsExpanded;
        set => SetField(ref _isDiagnosticsExpanded, value);
    }

    public string DiagnosticsCountText => Diagnostics.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public bool HasChatLines => ChatLines.Count > 0;

    public string EmptyChatTitle => IsStarted ? "No messages yet" : "Not connected";

    public string EmptyChatHint => IsStarted
        ? $"Send the first message to session \"{SessionId}\". Use @name for a direct message."
        : IsReceiverMode
            ? "Pick an NDI source above and connect to join the chat."
            : "Set your participant ID and start the hub to open the chat.";

    public string ComposePlaceholder => IsStarted
        ? "Write a message. Use @name to send it to one participant"
        : "Start a session to send messages";

    public string ConnectionTargetLabel => IsReceiverMode
        ? (SelectedSource?.Name ?? "No source")
        : (string.IsNullOrWhiteSpace(NdiSourceName) ? ParticipantId : NdiSourceName);

    public string ConnectionStateText => !IsStarted
        ? "Idle"
        : IsConnectionHealthy
            ? (IsReceiverMode ? "Connected" : "On air")
            : "Source lost";

    public string VersionText => $"v{AppInfo.Version} · NDI SDK {ShortSdkVersion(NdiSdkVersionLabel)}";

    // The runtime reports e.g. "NDI SDK WIN64 16:09:44 Nov 17 2026 6.4.0.2": keep just the version number.
    private static string ShortSdkVersion(string label)
    {
        var match = System.Text.RegularExpressions.Regex.Match(label, @"\d+(\.\d+){2,}\s*$");
        return match.Success
            ? match.Value.Trim()
            : label.Replace("NDI SDK", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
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

    public string AboutText =>
        $"{AppInfo.ProductName} {AppInfo.Version} — CHAT over NDI spec {AppInfo.SpecVersion}\nNDI SDK: {NdiSdkVersionLabel}";

    public bool IsNdi6Supported => Ndi6DiscoveryService.IsSupported;

    public string NdiSdkVersionLabel => NdiInterop.SdkVersion ?? "n/a";

    public string Ndi6StatusText => IsNdi6Supported
        ? "NDI 6.3 advertiser / receiver commands available"
        : "NDI 6 APIs not found (use Processing.NDI.Lib x64 6.x in native/)";

    public bool ShowNdi6Options => IsNdi6Supported;

    public bool ShowRemoteReceiverPanel => !IsReceiverMode && ShowNdi6Options;

    public string NdiDiscoveryServerUrl
    {
        get => _global.NdiDiscoveryServerUrl ?? string.Empty;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (string.Equals(_global.NdiDiscoveryServerUrl, normalized, StringComparison.Ordinal))
            {
                return;
            }

            _global.NdiDiscoveryServerUrl = normalized;
            _global.Save();
            OnPropertyChanged();
        }
    }

    public bool EnableNdi6Discovery
    {
        get => _global.EnableNdi6Discovery;
        set
        {
            if (_global.EnableNdi6Discovery == value)
            {
                return;
            }

            _global.EnableNdi6Discovery = value;
            _global.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowRemoteReceiverPanel));
            RaiseCanExecuteChanged();
        }
    }

    public bool AllowNdi6RemoteConnect
    {
        get => _global.AllowNdi6RemoteConnect;
        set
        {
            if (_global.AllowNdi6RemoteConnect == value)
            {
                return;
            }

            _global.AllowNdi6RemoteConnect = value;
            _global.Save();
            OnPropertyChanged();
        }
    }

    private RemoteReceiverViewModel? _selectedRemoteReceiver;

    public RemoteReceiverViewModel? SelectedRemoteReceiver
    {
        get => _selectedRemoteReceiver;
        set
        {
            if (SetField(ref _selectedRemoteReceiver, value))
            {
                RaiseCanExecuteChanged();
            }
        }
    }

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
            OnPropertyChanged(nameof(IsSenderModeChecked));
            OnPropertyChanged(nameof(IsReceiverModeChecked));
            OnPropertyChanged(nameof(ShowRemoteReceiverPanel));
            OnPropertyChanged(nameof(ConnectionTargetLabel));
            OnPropertyChanged(nameof(EmptyChatHint));
            OnPropertyChanged(nameof(ShowNdiSourceNameField));
            OnPropertyChanged(nameof(SelectedTabIndex));
            OnPropertyChanged(nameof(StatusLine));
            OnPropertyChanged(nameof(StartButtonLabel));
            OnPropertyChanged(nameof(ModeLabel));
            OnPropertyChanged(nameof(IsConfigEditable));
            NotifyTabAvailability();

            // Defaults only; must not be persisted, or they would overwrite the profile
            // that ApplySettings() is about to load.
            _applyingSettings = true;
            try
            {
                if (value == AppMode.Sender)
                {
                    ParticipantId = "hub";
                }
                else if (ParticipantId == "hub")
                {
                    ParticipantId = "client_A";
                }
            }
            finally
            {
                _applyingSettings = false;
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
                OnPropertyChanged(nameof(ConnectionTargetLabel));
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
                OnPropertyChanged(nameof(EmptyChatHint));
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
                OnPropertyChanged(nameof(ConnectionStateText));
                OnPropertyChanged(nameof(ConnectionTargetLabel));
                OnPropertyChanged(nameof(EmptyChatTitle));
                OnPropertyChanged(nameof(EmptyChatHint));
                OnPropertyChanged(nameof(ComposePlaceholder));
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
                OnPropertyChanged(nameof(ConnectionTargetLabel));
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
            _sender = new NdiChatSenderHub(_serializer, LogDebug, _ndi6, BuildNdi6Options());
            if (_sender.Start(ndiName))
            {
                _sender.SessionReceived += OnSessionReceived;
                IsStarted = true;
                Log($"Sender started as NDI source \"{ndiName}\".", debug: false);
                PersistSettings();
                StartRemoteReceiverPolling();
                RefreshRemoteReceivers();
            }
        }
        else
        {
            if (SelectedSource is null)
            {
                Log("Select a source first.", debug: false);
                return false;
            }

            _receiver = new NdiChatReceiverClient(_serializer, LogDebug, _ndi6, BuildNdi6Options());
            _receiver.SessionReceived += OnSessionReceived;
            _receiver.ConnectionLost += OnReceiverConnectionLost;
            _receiver.RemoteSourceChanged += OnRemoteSourceChanged;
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
        StopRemoteReceiverPolling();
        if (_receiver is not null)
        {
            _receiver.ConnectionLost -= OnReceiverConnectionLost;
            _receiver.RemoteSourceChanged -= OnRemoteSourceChanged;
        }

        _sender?.Dispose();
        _sender = null;
        _receiver?.Dispose();
        _receiver = null;
        IsStarted = false;
        IsConnectionHealthy = true;
        RunOnUi(RemoteReceivers.Clear);
    }

    private Ndi6Options BuildNdi6Options() => new()
    {
        DiscoveryServerUrl = string.IsNullOrWhiteSpace(NdiDiscoveryServerUrl) ? null : NdiDiscoveryServerUrl,
        EnableSendAdvertiser = EnableNdi6Discovery,
        EnableRecvAdvertiser = EnableNdi6Discovery,
        EnableRecvListener = EnableNdi6Discovery && !IsReceiverMode,
        AllowRemoteConnect = AllowNdi6RemoteConnect,
        ReceiverInputGroupName = ParticipantId
    };

    private void LogNdiRuntimeInfo()
    {
        if (!NdiInterop.Initialize())
        {
            Log("NDI runtime not loaded (see native/ folder).", debug: false);
            return;
        }

        Log($"NDI SDK {NdiSdkVersionLabel}. {Ndi6StatusText}", debug: false);
    }

    private void RefreshRemoteReceivers()
    {
        if (!IsStarted || IsReceiverMode || !EnableNdi6Discovery || !IsNdi6Supported)
        {
            return;
        }

        var receivers = _ndi6.RefreshRemoteReceivers();
        RunOnUi(() =>
        {
            RemoteReceivers.Clear();
            foreach (var r in receivers)
            {
                RemoteReceivers.Add(new RemoteReceiverViewModel(r.Uuid, r.Name, r.InputGroup, r.SupportsConnectCommand));
            }

            if (RemoteReceivers.Count > 0 && SelectedRemoteReceiver is null)
            {
                SelectedRemoteReceiver = RemoteReceivers[0];
            }

            Log($"NDI 6: {RemoteReceivers.Count} remote receiver(s) on Discovery Server.", debug: true);
            RaiseCanExecuteChanged();
        });
    }

    private void SendRemoteConnect()
    {
        if (SelectedRemoteReceiver is null)
        {
            return;
        }

        var hubSource = string.IsNullOrWhiteSpace(NdiSourceName) ? ParticipantId : NdiSourceName;
        _ndi6.SendRemoteConnectCommand(SelectedRemoteReceiver.Uuid, hubSource);
    }

    private void OnRemoteSourceChanged(string sourceName)
    {
        RunOnUi(() =>
        {
            Log($"Receiver remotely connected to \"{sourceName}\".", debug: false);
            var match = Sources.FirstOrDefault(s =>
                string.Equals(s.Name, sourceName, StringComparison.OrdinalIgnoreCase));
            if (match.Name is not null)
            {
                SelectedSource = match;
            }

            IsConnectionHealthy = true;
            OnPropertyChanged(nameof(StatusLine));
        });
    }

    private void StartRemoteReceiverPolling()
    {
        StopRemoteReceiverPolling();
        _remoteReceiverTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _remoteReceiverTimer.Tick += (_, _) => RefreshRemoteReceivers();
        _remoteReceiverTimer.Start();
    }

    private void StopRemoteReceiverPolling()
    {
        _remoteReceiverTimer?.Stop();
        _remoteReceiverTimer = null;
    }

    private bool CanRefreshRemoteReceivers() =>
        IsStarted && !IsReceiverMode && EnableNdi6Discovery && IsNdi6Supported;

    private bool CanSendRemoteConnect() =>
        CanRefreshRemoteReceivers()
        && SelectedRemoteReceiver is { SupportsConnect: true };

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
            Priority = SelectedPriority,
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
            SelectedPriority = "normal";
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
        var isOwn = string.Equals(message.SenderId, ParticipantId, StringComparison.OrdinalIgnoreCase);
        RunOnUi(() =>
        {
            var previous = ChatLines.Count > 0 ? ChatLines[^1] : null;
            ChatLines.Add(new ChatLineViewModel(message, pending, isOwn, previous));
        });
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
                    var previous = i > 0 ? ChatLines[i - 1] : null;
                    ChatLines[i] = ChatLines[i].AsConfirmed(message, previous);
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
            (RefreshRemoteReceiversCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (RemoteConnectCommand as RelayCommand)?.RaiseCanExecuteChanged();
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
                OnPropertyChanged(nameof(ConnectionStateText));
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

    public void Dispose()
    {
        Stop();
        _ndi6.Dispose();
    }

    private void CopyDiagnostics()
    {
        var text = string.Join(Environment.NewLine, Diagnostics);
        RunOnUi(() => Clipboard.SetText(text));
    }

    /// <summary>
    /// Removes the current session's messages from this window and from the local history file.
    /// Other participants keep their copy; message IDs stay in the deduplicator so cleared
    /// messages are not shown again if the hub repeats them.
    /// </summary>
    private void ClearChat()
    {
        var count = ChatLines.Count;
        RunOnUi(ChatLines.Clear);
        if (_history.Clear(SessionId))
        {
            Log($"Chat cleared for session '{SessionId}' ({count} messages). The history file was moved to the Recycle Bin.", debug: false);
        }
        else
        {
            Log($"Chat cleared on screen, but the history file for session '{SessionId}' could not be deleted.", debug: false);
        }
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
