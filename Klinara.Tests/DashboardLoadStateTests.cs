using Klinara.Web.Services;

namespace Klinara.Tests;

public sealed class DashboardLoadStateTests
{
    [Fact]
    public void NewState_StartsLoading()
    {
        var state = new DashboardLoadState();

        Assert.True(state.IsLoading);
        Assert.False(state.HasLoaded);
        Assert.Null(state.ErrorMessage);
    }

    [Fact]
    public void MarkFailed_ShowsGenericErrorWithoutMarkingDashboardLoaded()
    {
        var state = new DashboardLoadState();

        state.MarkFailed();

        Assert.False(state.IsLoading);
        Assert.False(state.HasLoaded);
        Assert.Equal("No se pudieron cargar los datos del panel. Intenta nuevamente.", state.ErrorMessage);
    }

    [Fact]
    public void StartLoadingAfterFailure_ClearsErrorForRetry()
    {
        var state = new DashboardLoadState();
        state.MarkFailed();

        state.StartLoading();

        Assert.True(state.IsLoading);
        Assert.False(state.HasLoaded);
        Assert.Null(state.ErrorMessage);
    }

    [Fact]
    public void MarkLoaded_ShowsDashboardAndClearsError()
    {
        var state = new DashboardLoadState();
        state.MarkFailed();

        state.MarkLoaded();

        Assert.False(state.IsLoading);
        Assert.True(state.HasLoaded);
        Assert.Null(state.ErrorMessage);
    }
}
