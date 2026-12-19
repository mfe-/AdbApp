using AdbApp.Maui;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows.Input;

namespace AdbApp.Maui.ViewModels;

public class AdbPageViewModel : ViewModelBase
{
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
            }
        }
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
