using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Volo.Abp;
using Volo.Abp.AspNetCore.Components.Web.Theming.Layout;
using Volo.Abp.AspNetCore.ExceptionHandling;
using Volo.Abp.BlazoriseUI;
using Volo.Abp.Validation;

namespace Atmaca.GroundStation.Blazor;

/// <summary>
/// Base class of the routed pages. The title and the subtitle are shown in the top bar of
/// <c>AtmacaLayout</c> ("Flights · All analysed flights"); times are shown in the user's time zone.
/// </summary>
public abstract class GroundStationPageBase : GroundStationComponentBase
{
    [Inject]
    protected PageLayout PageLayout { get; set; } = null!;

    [Inject]
    protected NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    protected UserTimeZone UserTimeZone { get; set; } = null!;

    [Inject]
    private IExceptionToErrorInfoConverter ErrorInfoConverter { get; set; } = null!;

    public override async Task SetParametersAsync(ParameterView parameters)
    {
        // The time zone must be known before OnInitializedAsync of the page renders any time.
        // ParameterView is only valid synchronously, so it is applied before the await.
        parameters.SetParameterProperties(this);
        await UserTimeZone.EnsureLoadedAsync();
        await base.SetParametersAsync(ParameterView.Empty);
    }

    protected void SetPageHeader(string title, string? subtitle = null)
    {
        PageLayout.Title = title;
        PageLayout.BreadcrumbItems.Clear();
        if (!string.IsNullOrEmpty(subtitle))
        {
            PageLayout.BreadcrumbItems.Add(new BreadcrumbItem(subtitle));
        }
    }

    /// <summary>UTC from the database → the user's time zone.</summary>
    protected DateTime Local(DateTime utc) => UserTimeZone.ToLocal(utc);

    /// <summary>
    /// Runs a form action. Business rule and validation errors are returned as localized messages to be shown in
    /// the form (NFR-U6); any other error is shown by ABP's error dialog. Returns an empty list on success.
    /// </summary>
    protected async Task<IReadOnlyList<string>> SubmitAsync(Func<Task> action)
    {
        try
        {
            await action();
            return [];
        }
        catch (Exception exception) when (exception is IBusinessException or IHasValidationErrors)
        {
            var info = ErrorInfoConverter.Convert(exception, options => options.SendExceptionsDetailsToClients = false);
            return info.ValidationErrors is { Length: > 0 }
                ? info.ValidationErrors.Select(e => e.Message).ToList()
                : [info.Message ?? L["Form:RulesViolated"]];
        }
        catch (Exception exception)
        {
            await HandleErrorAsync(exception);
            return [L["Form:RulesViolated"]];
        }
    }
}
