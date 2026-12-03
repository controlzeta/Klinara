using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Klinara.Web.Data;
using Klinara.Web.Services;
using Klinara.Web.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Klinara.Web.Components.PatientPortal.Pages;

public partial class BookAppointment : ComponentBase
{
    [Parameter] public string ContextClinicSubdomain { get; set; } = string.Empty;
    [SupplyParameterFromQuery(Name = "token")] public string? QueryToken { get; set; }

    [Inject] protected IPatientPortalService PortalService { get; set; } = null!;
    [Inject] protected PatientPortalSessionState SessionState { get; set; } = null!;
    [Inject] protected NavigationManager NavigationManager { get; set; } = null!;

    private List<DoctorAvailabilityDto>? _availableDoctors;
    private DoctorAvailabilityDto? _selectedDoctor;
    private List<TimeSlot> _availableSlots = new();
    private TimeSlot? _selectedSlot;
    private AppointmentType _appointmentType = AppointmentType.FollowUp;
    private string? _notes;
    private bool _loadingSlots = false;
    private bool _isBooking = false;
    private string? _errorMessage;

    protected override async Task OnInitializedAsync()
    {
        if (string.IsNullOrEmpty(SessionState.PortalToken) && !string.IsNullOrEmpty(QueryToken))
            SessionState.PortalToken = QueryToken;

        if (string.IsNullOrEmpty(SessionState.PortalToken))
        {
            NavigationManager.NavigateTo($"/portal/{ContextClinicSubdomain}/verify");
            return;
        }

        SessionState.ClinicSubdomain = ContextClinicSubdomain;

        try
        {
            _availableDoctors = await PortalService.GetAvailableDoctorsAsync(ContextClinicSubdomain);
        }
        catch (Exception ex)
        {
            _errorMessage = $"Error al cargar profesionales: {ex.Message}";
            _availableDoctors = new List<DoctorAvailabilityDto>();
        }
    }

    private async Task OnDoctorSelected(DoctorAvailabilityDto doc)
    {
        _selectedDoctor = doc;
        _selectedSlot = null;
        _availableSlots.Clear();
        _loadingSlots = true;
        _errorMessage = null;

        try
        {
            var start = DateTime.UtcNow.Date.AddDays(1);
            var end = start.AddDays(45);
            _availableSlots = await PortalService.GetAvailableSlotsAsync(ContextClinicSubdomain, doc.DoctorId, start, end);
        }
        catch (Exception ex)
        {
            _errorMessage = $"Error al cargar horarios: {ex.Message}";
        }
        finally
        {
            _loadingSlots = false;
        }
    }

    private void OnSlotSelected(TimeSlot slot) => _selectedSlot = slot;

    private async Task ConfirmBooking()
    {
        if (_selectedSlot == null || _selectedDoctor == null) return;

        var token = SessionState.PortalToken;
        if (string.IsNullOrEmpty(token))
        {
            _errorMessage = "Tu sesión ha expirado. Por favor ingresa tu correo nuevamente.";
            return;
        }

        _isBooking = true;
        _errorMessage = null;

        try
        {
            var dto = new BookAppointmentDto(_selectedDoctor.DoctorId, _selectedSlot.StartAt, _selectedSlot.EndAt, _appointmentType, _notes);
            var result = await PortalService.BookAppointmentAsync(token, dto);

            if (result.Success)
            {
                SessionState.LastAppointmentId = result.AppointmentId;
                SessionState.ConfirmationToken = result.ConfirmationToken;
                SessionState.ManagementToken = result.ManagementToken;
                var targetToken = result.ManagementToken ?? result.ConfirmationToken;
                NavigationManager.NavigateTo($"/portal/{ContextClinicSubdomain}/appointment/{targetToken}");
            }
            else
            {
                _errorMessage = result.Error ?? "No fue posible reservar la cita. Por favor intenta con otro horario.";
            }
        }
        catch (Exception ex)
        {
            _errorMessage = $"Error al reservar: {ex.Message}";
        }
        finally { _isBooking = false; }
    }
}