using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scadex.Business.Abstract;
using Scadex.Business.Concrete;
using Scadex.Business.Settings;
using Scadex.Business.Utils.Auth;
using Scadex.Business.Utils.CameraProtocolProfile.Abstract;
using Scadex.Business.Utils.CameraProtocolProfile.Concrete;
using Scadex.Business.Utils.CameraProtocolProfile.Resolver;
using Scadex.Business.Utils.MediaGateway.Abstract;
using Scadex.Business.Utils.MediaGateway.Concrete;
using Scadex.Business.Utils.OutputPolarity.Abstract;
using Scadex.Business.Utils.OutputPolarity.Concrete;
using Scadex.Business.Utils.ScadaCommandGateway;
using Scadex.Business.Utils.TokenService;

namespace Scadex.Business;

public static class ServiceRegistration
{
    public static IServiceCollection AddBusinessServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Her Permission için aynı adlı policy ([RequirePermission(...)]); modüller de bu adları kullanır, kendileri tanımlamaz.
        services.AddPermissionPolicies();


        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();

        #region ENTITY SERVICES
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IAutomationService, AutomationService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IRolePermissionService, RolePermissionService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IUserRoleService, UserRoleService>();
        services.AddScoped<IDeviceCommandService, DeviceCommandService>();
        services.AddScoped<IIoChannelService, IoChannelService>();
        services.AddScoped<ICanvasSettingsService, CanvasSettingsService>();
        services.AddScoped<IComponentTemplateService, ComponentTemplateService>();
        #endregion

        services.AddScoped<ICardReadService, CardReadService>();
        services.AddScoped<IDeviceCredentialService, DeviceCredentialService>();   // saha cihazlarinin Basic Auth kimligi (DeviceAuthentication)

        services.AddScoped<IDiagramService, DiagramService>();
        services.AddScoped<IChannelEventService, ChannelEventService>();
        services.AddScoped<IAutomationStatusService, AutomationStatusService>();
        services.AddScoped<ICameraService, CameraService>();
        services.AddScoped<IScadaCommandGateway, ScadaCommandGateway>();
        services.AddScoped<IOutputPolarityResolver, OutputPolarityResolver>();


        #region KAMERA / MEDYA
        services.AddSingleton<ICameraProtocolProfile, HikvisionProtocolProfile>();
        services.AddSingleton<ICameraProtocolProfileResolver, CameraProtocolProfileResolver>();

        // Medya gecidi cekirdektedir: CameraManagement (cam_) ve RemoteDesk (pc_) ortak kullanir. Kare/klip cekimi modüldedir.
        services.AddScoped<IMediaGateway, MediaMtxGateway>();
        #endregion



        #region ------- MediaGateway -------
        var sectionMediaGatewaySettings = configuration.GetSection(MediaGatewaySettings.SectionName);
        var mediaGatewaySettings = sectionMediaGatewaySettings.Get<MediaGatewaySettings>() ?? new MediaGatewaySettings();

        services.AddOptions<MediaGatewaySettings>().Bind(sectionMediaGatewaySettings);

        services.AddHttpClient(IMediaGateway.HttpClientName, client =>
        {
            client.BaseAddress = new Uri(mediaGatewaySettings.ApiBaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromMicroseconds(mediaGatewaySettings.ApiTimeoutMs);
        });
        #endregion



        #region ------- Http Clients -------
        // Scada
        services.AddHttpClient(IScadaCommandGateway.HttpClientName, client =>
        {
            // Timeout yine SONSUZ ve zaman asimini gecit kendi CancellationTokenSource'uyla uyguluyor
            client.Timeout = Timeout.InfiniteTimeSpan;
        });
        #endregion

        return services;
    }
}