using AdbApp.Maui;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Input;

namespace AdbApp.Maui.ViewModels;

public class AdbPageViewModel : ViewModelBase
{
    private const string HistoryKey = "ShellCommandHistory";
    private const int HistoryLimit = 30;
    private const int SuggestionLimit = 3;
    private static readonly string[] Presets =
    [
        "logcat -d *:W",
        "getprop",
        "ls -la",
        "pwd",
        "id"
    ];

    private readonly List<string> commandHistory;
    private readonly IAdbService adbService;
    private readonly IClipBoardService clipBoardService;

    private string command;
    private string filter = string.Empty;
    private bool processingAdbOutput;
    private string commandStatus = string.Empty;
    private int outputCount;

    public AdbPageViewModel(IAdbService adbService, IClipBoardService clipBoardService)
    {
        Title = "adb shell";
        command = Preferences.Default.Get(nameof(Command), "logcat - D *:W");

        commandHistory = LoadCommandHistory();
        SelectSuggestionCommand = new Command<string>(suggestion =>
        {
            if (suggestion is not null)
            {
                Command = suggestion;
            }
        });

        this.adbService = adbService;
        this.clipBoardService = clipBoardService;

        Output = new ObservableCollection<string>();
        Output.CollectionChanged += OnOutputCollectionChanged;

        GetAdbCommand = new Command<string>(OnGetAdbCommandAsync, CanRun);
        CancelCommand = new Command(adbService.StopAdbOutputAsync, () => ProcessingAdbOutput);
        ClearCommand = new Command(OnClearCommand);
        CopyCommand = new Command<string>(async text => await OnCopyAsync(text));
    }

    public ObservableCollection<string> Output { get; }

    public IReadOnlyList<string> FilterOutput
    {
        get
        {
            if (string.IsNullOrEmpty(Filter))
            {
                return Output.ToList();
            }

            return Output.Where(line => line.Contains(Filter, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    public string Command
    {
        get => command;
        set
        {
            if (SetProperty(ref command, value))
            {
                Preferences.Default.Set(nameof(Command), command);
                GetAdbCommand.ChangeCanExecute();
                RefreshSuggestions();
            }
        }
    }

    public IReadOnlyList<string> Suggestions
    {
        get
        {
            string prefix = Command?.Trim() ?? string.Empty;
            return commandHistory.Concat(Presets)
                .Distinct(StringComparer.Ordinal)
                .Where(candidate => candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                                    && !string.Equals(candidate, prefix, StringComparison.Ordinal))
                .Take(SuggestionLimit)
                .ToArray();
        }
    }

    public bool HasSuggestions => Suggestions.Count > 0;

    public ICommand SelectSuggestionCommand { get; }

    private static List<string> LoadCommandHistory()
    {
        try
        {
            return JsonSerializer.Deserialize(Preferences.Default.Get(HistoryKey, "[]"), ShellHistoryJsonContext.Default.ListString) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private void RememberCommand(string submittedCommand)
    {
        string entry = submittedCommand.Trim();
        commandHistory.Remove(entry);
        commandHistory.Insert(0, entry);
        if (commandHistory.Count > HistoryLimit)
        {
            commandHistory.RemoveRange(HistoryLimit, commandHistory.Count - HistoryLimit);
        }

        Preferences.Default.Set(HistoryKey, JsonSerializer.Serialize(commandHistory, ShellHistoryJsonContext.Default.ListString));
        RefreshSuggestions();
    }

    private void RefreshSuggestions()
    {
        OnPropertyChanged(nameof(Suggestions));
        OnPropertyChanged(nameof(HasSuggestions));
    }

    public string Filter
    {
        get => filter;
        set
        {
            if (SetProperty(ref filter, value))
            {
                OnPropertyChanged(nameof(FilterOutput));
            }
        }
    }

    public bool ProcessingAdbOutput
    {
        get => processingAdbOutput;
        private set
        {
            if (SetProperty(ref processingAdbOutput, value))
            {
                GetAdbCommand.ChangeCanExecute();
                CancelCommand.ChangeCanExecute();
            }
        }
    }

    public string CommandStatus
    {
        get => commandStatus;
        private set => SetProperty(ref commandStatus, value);
    }

    public int OutputCount
    {
        get => outputCount;
        set => SetProperty(ref outputCount, value);
    }

    public Command<string> GetAdbCommand { get; }
    public ICommand ClearCommand { get; }
    public Command CancelCommand { get; }
    public ICommand CopyCommand { get; }

    private async Task OnCopyAsync(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        await clipBoardService.SetTextAsync(text);
    }

    private bool CanRun(string? commandText) =>
        !ProcessingAdbOutput && !string.IsNullOrWhiteSpace(commandText);

    private async void OnGetAdbCommandAsync(string? param)
    {
        if (!CanRun(param) || param is null)
        {
            return;
        }

        ProcessingAdbOutput = true;
        CommandStatus = "Running";
        try
        {
            RememberCommand(param);
            AddOutputLine(param);
            int? exitCode = await adbService.GetAdbOutputAsync(param, AddOutputLine);
            CommandStatus = exitCode switch
            {
                null => "Stopped",
                0 => "Completed",
                _ => $"Failed (exit code {exitCode})"
            };
        }
        catch (Exception ex)
        {
            AddOutputLine(ex.Message);
            CommandStatus = "Failed";
        }
        finally
        {
            ProcessingAdbOutput = false;
        }
    }

    private void OnClearCommand()
    {
        Output.Clear();
        OnPropertyChanged(nameof(FilterOutput));
    }

    private void AddOutputLine(string line)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            Output.Add(line);
            OnPropertyChanged(nameof(FilterOutput));
        });
    }

    private void OnOutputCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OutputCount = Output.Count;
    }
}

[JsonSerializable(typeof(List<string>))]
internal partial class ShellHistoryJsonContext : JsonSerializerContext
{
}
