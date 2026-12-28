namespace Klinara.Web.Services;

public sealed class DashboardLoadState
{
    public const string GenericErrorMessage = "No se pudieron cargar los datos del panel. Intenta nuevamente.";

    public bool IsLoading { get; private set; } = true;
    public bool HasLoaded { get; private set; }
    public string? ErrorMessage { get; private set; }

    public void StartLoading()
    {
        IsLoading = true;
        HasLoaded = false;
        ErrorMessage = null;
    }

    public void MarkLoaded()
    {
        IsLoading = false;
        HasLoaded = true;
        ErrorMessage = null;
    }

    public void MarkFailed()
    {
        IsLoading = false;
        HasLoaded = false;
        ErrorMessage = GenericErrorMessage;
    }
}
