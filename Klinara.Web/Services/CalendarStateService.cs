using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Klinara.Web.Services;

public class CalendarStateService : INotifyPropertyChanged, IDisposable
{
    private CalendarView _currentView = CalendarView.Month;
    private DateTime _currentDate = DateTime.UtcNow;
    private StateCalendarFilterDto _activeFilters = new();
    private Guid? _selectedEventId;
    private bool _isLoading;
    private string? _errorMessage;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? StateChanged;

    public CalendarView CurrentView
    {
        get => _currentView;
        set => SetProperty(ref _currentView, value);
    }

    public DateTime CurrentDate
    {
        get => _currentDate;
        set => SetProperty(ref _currentDate, value);
    }

    public StateCalendarFilterDto ActiveFilters
    {
        get => _activeFilters;
        set => SetProperty(ref _activeFilters, value);
    }

    public Guid? SelectedEventId
    {
        get => _selectedEventId;
        set => SetProperty(ref _selectedEventId, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    // Navegación
    public void NavigatePrevious()
    {
        CurrentDate = CurrentView switch
        {
            CalendarView.Month => CurrentDate.AddMonths(-1),
            CalendarView.Week => CurrentDate.AddDays(-7),
            CalendarView.Day => CurrentDate.AddDays(-1),
            CalendarView.Year => CurrentDate.AddYears(-1),
            _ => CurrentDate
        };
    }

    public void NavigateNext()
    {
        CurrentDate = CurrentView switch
        {
            CalendarView.Month => CurrentDate.AddMonths(1),
            CalendarView.Week => CurrentDate.AddDays(7),
            CalendarView.Day => CurrentDate.AddDays(1),
            CalendarView.Year => CurrentDate.AddYears(1),
            _ => CurrentDate
        };
    }

    public void GoToToday()
    {
        CurrentDate = DateTime.UtcNow;
    }

    public void SetView(CalendarView view)
    {
        CurrentView = view;
    }

    public void SetDate(DateTime date)
    {
        CurrentDate = date;
    }

    public void ToggleFilter(string filterType, Guid id)
    {
        var filters = new StateCalendarFilterDto
        {
            DoctorIds = new List<Guid>(ActiveFilters.DoctorIds),
            ClinicIds = new List<Guid>(ActiveFilters.ClinicIds),
            TypeValues = new List<string>(ActiveFilters.TypeValues)
        };

        switch (filterType)
        {
            case "doctor":
                if (filters.DoctorIds.Contains(id))
                    filters.DoctorIds.Remove(id);
                else
                    filters.DoctorIds.Add(id);
                break;
            case "clinic":
                if (filters.ClinicIds.Contains(id))
                    filters.ClinicIds.Remove(id);
                else
                    filters.ClinicIds.Add(id);
                break;
            case "type":
                if (filters.TypeValues.Contains(id.ToString()))
                    filters.TypeValues.Remove(id.ToString());
                else
                    filters.TypeValues.Add(id.ToString());
                break;
        }

        ActiveFilters = filters;
    }

    public void ClearFilters()
    {
        ActiveFilters = new StateCalendarFilterDto();
    }

    public void SelectEvent(Guid? eventId)
    {
        SelectedEventId = eventId;
    }

    public void SetLoading(bool loading)
    {
        IsLoading = loading;
    }

    public void SetError(string? error)
    {
        ErrorMessage = error;
    }

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        StateChanged?.Invoke();
    }

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    public void Dispose()
    {
    }
}

public enum CalendarView
{
    Month,
    Week,
    Day,
    Year
}

public class StateCalendarFilterDto
{
    public List<Guid> DoctorIds { get; set; } = new();
    public List<Guid> ClinicIds { get; set; } = new();
    public List<string> TypeValues { get; set; } = new();
}